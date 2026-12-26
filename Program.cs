using System.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Logging.Console;
using QRCoder;
using TarkovLiveMap.Services;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var opts = AppOptions.Parse(args);
if (opts.WaitForPid is { } previous) WaitForExit(previous);

using var singleInstance = new Mutex(true, $"Local\\Shturman-{opts.Port}", out var firstInstance);
if (!firstInstance)
{
    var running = $"http://localhost:{opts.Port}";
    Console.WriteLine();
    Console.WriteLine($"  Shturman is already running: {running}");
    Console.WriteLine("  This window closes in a moment.");
    if (opts.OpenBrowser) OpenBrowser(running);
    Thread.Sleep(4000);
    return;
}

var phoneAccess = new PhoneAccess(opts);
var lan = phoneAccess.Enabled;
phoneAccess.ListeningOnLan = lan;

if (!PortFree(opts.Port, lan))
{
    PortBusyMessage(opts.Port);
    return;
}

PrintBanner(opts.Port);
var fileLog = new FileLog(Path.Combine(opts.DataFolder, "logs"));
fileLog.WriteLine($"---- Shturman {UpdateCheck.Current.ToString(3)} started {DateTime.Now:yyyy-MM-dd HH:mm:ss}, {(lan ? "network" : "local only")} ----");

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    ContentRootPath = AppContext.BaseDirectory,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
});
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.FormatterName = ConsoleLog.Id);
builder.Logging.AddConsoleFormatter<ConsoleLog, ConsoleFormatterOptions>();
builder.Logging.SetMinimumLevel(LogLevel.Debug);
builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
builder.Logging.AddFilter("System.Net.Http", LogLevel.Warning);
builder.Logging.AddFilter((category, level) => level >= LogLevel.Warning || UserSettings.DebugEnabled);
builder.Logging.AddProvider(fileLog);

builder.WebHost.ConfigureKestrel(k =>
{
    if (lan) k.ListenAnyIP(opts.Port);
    else k.ListenLocalhost(opts.Port);
});

builder.Services.AddSingleton(opts);
builder.Services.AddSingleton(fileLog);
builder.Services.AddSingleton<EftPaths>();
builder.Services.AddSingleton<TarkovData>();
builder.Services.AddSingleton<KeyPlan>();
builder.Services.AddSingleton<EventHub>();
builder.Services.AddSingleton<HistoryStore>();
builder.Services.AddSingleton(phoneAccess);
builder.Services.AddSingleton<UserSettings>();
builder.Services.AddHostedService<UpdateCheck>();
builder.Services.AddHostedService<LogWatcher>();
builder.Services.AddHostedService<ArenaWatcher>();
builder.Services.AddHostedService<ScreenshotWatcher>();
builder.Services.AddHostedService<DiscordPresence>();
builder.Services.Configure<HostOptions>(o =>
{
    o.ShutdownTimeout = TimeSpan.FromSeconds(3);
    o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
});
builder.Services.AddResponseCompression(o =>
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["image/svg+xml"]));

var app = builder.Build();
app.Services.GetRequiredService<UserSettings>();
app.UseResponseCompression();

app.Use(async (ctx, next) =>
{
    if (PhoneAccess.IsLocal(ctx))
    {
        await next();
        return;
    }
    var phone = ctx.RequestServices.GetRequiredService<PhoneAccess>();
    if (!phone.Enabled)
    {
        await DenyAsync(ctx, StatusCodes.Status403Forbidden, "off");
        return;
    }
    if (ctx.Request.Query.TryGetValue("pair", out var pair))
    {
        if (!phone.IsValid(pair))
        {
            await DenyAsync(ctx, StatusCodes.Status401Unauthorized, "stale");
            return;
        }
        app.Logger.LogInformation("Phone paired: {Address}", ctx.Connection.RemoteIpAddress);
        ctx.Response.Cookies.Append(PhoneAccess.CookieName, pair!, new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromDays(365), IsEssential = true,
        });
        ctx.Response.Redirect("/");
        return;
    }
    if (phone.IsValid(ctx.Request.Cookies[PhoneAccess.CookieName]))
    {
        await next();
        return;
    }
    await DenyAsync(ctx, StatusCodes.Status401Unauthorized, "unpaired");
});

app.Use(async (ctx, next) =>
{
    if (HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Path.StartsWithSegments("/api")
        && !ctx.Request.Headers.ContainsKey("X-Shturman"))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        if (!ctx.Context.Request.Path.StartsWithSegments("/vendor"))
            ctx.Context.Response.Headers.CacheControl = "no-cache";
    },
});

app.MapGet("/api/status", (string? lang, EventHub hub) => Results.Json(hub.Snapshot(lang), EventHub.Json));

app.MapGet("/api/squad", (string? lang, EventHub hub) => Results.Json(hub.Squad(lang), EventHub.Json));

app.MapGet("/api/maps", async (string? lang, string? mode, TarkovData data, CancellationToken ct) =>
{
    try
    {
        return Results.Json(await data.GetMapListAsync(mode, lang, ct), EventHub.Json);
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return Results.Problem(ex.Message, statusCode: 502);
    }
});

app.MapGet("/api/map/{key}", async (string key, string? lang, string? mode, TarkovData data, CancellationToken ct) =>
{
    try
    {
        var json = await data.GetMapJsonAsync(key, mode, lang, ct);
        return json == null ? Results.NotFound() : Results.Text(json, "application/json; charset=utf-8");
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return Results.Problem(ex.Message, statusCode: 502);
    }
});

app.MapGet("/api/svg/{key}", async (string key, TarkovData data, CancellationToken ct) =>
{
    try
    {
        var file = await data.GetSvgFileAsync(key, ct);
        return file == null ? Results.NotFound() : Results.Stream(File.OpenRead(file), "image/svg+xml");
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        return Results.Problem(ex.Message, statusCode: 502);
    }
});

app.MapGet("/api/history", (string? lang, HistoryStore history, TarkovData data) => Results.Json(history.Raids().Select(r => new
{
    key = r.Key,
    mapKey = r.MapKey,
    mapName = data.MapName(r.MapKey, lang),
    mode = r.Mode,
    start = r.Start,
    end = r.End,
    duration = r.End.HasValue ? (r.End.Value - r.Start).TotalSeconds : (double?)null,
    queueSeconds = r.QueueSeconds,
    loadSeconds = r.LoadSeconds,
    server = r.Server,
    raidId = r.RaidId,
    groupSize = r.GroupSize,
}), EventHub.Json));

app.MapGet("/api/arena", (HistoryStore history) => Results.Json(history.ArenaMatches().Select(m => new
{
    key = m.Key,
    start = m.Start,
    end = m.End,
    duration = m.End.HasValue ? (m.End.Value - m.Start).TotalSeconds : (double?)null,
    map = m.Map,
    mapName = ArenaNames.Map(m.Map),
    mode = m.Mode,
    modeName = ArenaNames.Mode(m.Mode),
    queue = m.Queue,
    queueSeconds = m.QueueSeconds,
    loadSeconds = m.LoadSeconds,
    deaths = m.Deaths,
    rounds = m.Rounds,
    partySize = m.PartySize,
    server = m.Server,
    matchId = m.MatchId,
    completed = m.Completed,
}), EventHub.Json));

app.MapGet("/api/income", (string? lang, HistoryStore history, TarkovData data) => Results.Json(history.Income().Select(i =>
{
    var items = i.Items.Select(x => new
    {
        name = data.ItemName(x.Id, lang),
        count = x.Count,
        value = data.ItemValue(x.Id) * x.Count,
        icon = data.ItemIcon(x.Id),
    }).OrderByDescending(x => x.value).ToList();
    return new
    {
        key = i.Key,
        time = i.Time,
        kind = i.Kind,
        soldItem = i.SoldItemId != null ? data.ItemName(i.SoldItemId, lang) : null,
        soldCount = i.SoldCount,
        buyer = i.Buyer,
        quest = i.QuestId != null ? data.TaskName(i.QuestId, lang) : null,
        repeatable = i.QuestId == null && i.TraderId != null,
        trader = i.TraderId != null ? data.TraderName(i.TraderId, lang) : null,
        roubles = i.Roubles,
        items,
        value = i.Roubles + items.Sum(x => x.value),
    };
}), EventHub.Json));

app.MapGet("/api/settings", (UserSettings settings, EftPaths paths) => Results.Json(settings.ToJson(paths), EventHub.Json));

app.MapPost("/api/settings", (SettingsChange change, HttpContext ctx, UserSettings settings, EftPaths paths, EventHub hub) =>
{
    if (change.ScreenshotsDir is { } dir)
    {
        if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
        dir = dir.Trim().Trim('"');
        if (dir.Length > 0 && (!Path.IsPathFullyQualified(dir) || !Directory.Exists(dir)))
            return Results.Json(new { error = "notFound" }, EventHub.Json, statusCode: StatusCodes.Status400BadRequest);
        settings.ScreenshotsDir = dir.Length > 0 ? Path.GetFullPath(dir) : null;
        app.Logger.LogInformation("Screenshot folder: {Dir}", paths.ScreenshotsDir);
        hub.BroadcastState();
    }
    if (change.DeleteScreenshotsAfterRaid is { } delete) settings.DeleteScreenshotsAfterRaid = delete;
    if (change.DiscordPresence is { } discord) settings.DiscordPresence = discord;
    if (change.DebugOutput is { } debug) settings.DebugOutput = debug;
    if (change.Language is { Length: <= 8 } language && (language == "auto" || ServerText.UiLanguage(language, null) == language))
        settings.Language = language;
    return Results.Json(settings.ToJson(paths), EventHub.Json);
});

app.MapPost("/api/trail/clear", (EventHub hub) =>
{
    hub.ClearTrail();
    return Results.NoContent();
});

app.MapPost("/api/keys/plan/{layout}", (string layout, string[] stops, KeyPlan keys, EventHub hub) =>
{
    if (!keys.Set(layout, stops)) return Results.BadRequest();
    hub.BroadcastState();
    return Results.NoContent();
});

app.MapPost("/api/keys/done", (KeyDone change, EventHub hub) =>
{
    if (string.IsNullOrEmpty(change.Stop) || change.Stop.Length > 64) return Results.BadRequest();
    hub.Update(s =>
    {
        if (!change.Done) s.KeysDone.Remove(change.Stop);
        else if (s.KeysDone.Count < 200) s.KeysDone.Add(change.Stop);
    });
    return Results.NoContent();
});

app.MapPost("/api/shutdown", (HttpContext ctx, IHostApplicationLifetime lifetime) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    _ = Task.Run(async () =>
    {
        await Task.Delay(300);
        lifetime.StopApplication();
    });
    return Results.NoContent();
});

app.MapGet("/api/phone", (HttpContext ctx, PhoneAccess phone) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    return Results.Json(new
    {
        enabled = phone.Enabled, lan = phone.ListeningOnLan, port = opts.Port, addresses = PhoneAccess.LanAddresses(),
    }, EventHub.Json);
});

app.MapPost("/api/restart", (HttpContext ctx, IHostApplicationLifetime lifetime) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    var exe = Environment.ProcessPath;
    if (exe == null) return Results.Problem("Process path unknown");
    var psi = new ProcessStartInfo(exe) { UseShellExecute = false };
    if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        psi.ArgumentList.Add(typeof(EventHub).Assembly.Location);
    for (var i = 0; i < args.Length; i++)
    {
        if (args[i].Equals("--wait-for", StringComparison.OrdinalIgnoreCase)) i++;
        else if (!args[i].Equals("--no-browser", StringComparison.OrdinalIgnoreCase)) psi.ArgumentList.Add(args[i]);
    }
    psi.ArgumentList.Add("--no-browser");
    psi.ArgumentList.Add("--wait-for");
    psi.ArgumentList.Add(Environment.ProcessId.ToString());
    Process.Start(psi);
    app.Logger.LogInformation("Restarting");
    _ = Task.Run(async () =>
    {
        await Task.Delay(300);
        lifetime.StopApplication();
    });
    return Results.NoContent();
});

app.MapPost("/api/logs/open", (HttpContext ctx, FileLog log) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    try
    {
        Process.Start(new ProcessStartInfo("explorer.exe", File.Exists(log.Path) ? $"/select,\"{log.Path}\"" : $"\"{log.Dir}\""));
        return Results.NoContent();
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

app.MapPost("/api/phone/enabled/{on:bool}", (bool on, HttpContext ctx, PhoneAccess phone) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    phone.SetEnabled(on);
    return Results.NoContent();
});

app.MapPost("/api/phone/rotate", (HttpContext ctx, PhoneAccess phone) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    phone.Rotate();
    return Results.NoContent();
});

app.MapGet("/api/phone/qr.png", (string ip, HttpContext ctx, PhoneAccess phone) =>
{
    if (!PhoneAccess.IsLocal(ctx)) return Results.StatusCode(StatusCodes.Status403Forbidden);
    if (!PhoneAccess.LanAddresses().Contains(ip)) return Results.NotFound();
    using var generator = new QRCodeGenerator();
    using var qr = generator.CreateQrCode($"http://{ip}:{opts.Port}/?pair={phone.Token}", QRCodeGenerator.ECCLevel.M);
    return Results.File(new PngByteQRCode(qr).GetGraphic(8), "image/png");
});

app.MapPost("/api/data/refresh", async (TarkovData data, CancellationToken ct) =>
{
    await data.RefreshAsync(ct);
    return Results.NoContent();
});

app.MapGet("/api/events", async (string? lang, HttpContext ctx, EventHub hub, IHostApplicationLifetime lifetime,
    CancellationToken requestAborted) =>
{
    using var stop = CancellationTokenSource.CreateLinkedTokenSource(requestAborted, lifetime.ApplicationStopping);
    var ct = stop.Token;
    ctx.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
    ctx.Response.Headers.ContentType = "text/event-stream";
    ctx.Response.Headers.CacheControl = "no-cache";

    var (id, reader) = hub.Subscribe(lang);
    try
    {
        await ctx.Response.WriteAsync("retry: 1000\n\n", ct);
        await ctx.Response.WriteAsync(EventHub.Format("state", hub.Snapshot(lang)), ct);
        await ctx.Response.Body.FlushAsync(ct);
        while (!ct.IsCancellationRequested)
        {
            using var heartbeat = CancellationTokenSource.CreateLinkedTokenSource(ct);
            heartbeat.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                if (!await reader.WaitToReadAsync(heartbeat.Token)) break;
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                await ctx.Response.WriteAsync(": ping\n\n", ct);
                await ctx.Response.Body.FlushAsync(ct);
                continue;
            }
            while (reader.TryRead(out var message)) await ctx.Response.WriteAsync(message, ct);
            await ctx.Response.Body.FlushAsync(ct);
        }
    }
    catch (OperationCanceledException)
    {
    }
    finally
    {
        hub.Unsubscribe(id);
    }
});

app.Lifetime.ApplicationStarted.Register(() =>
{
    var local = $"http://localhost:{opts.Port}";
    app.Logger.LogInformation("Shturman {Version} listening on {Url}",
        typeof(EventHub).Assembly.GetName().Version?.ToString(3), local);

    var data = app.Services.GetRequiredService<TarkovData>();
    _ = Task.Run(async () =>
    {
        await Task.Delay(1500);
        try
        {
            await data.WarmupAsync();
        }
        catch (Exception ex)
        {
            app.Logger.LogWarning("tarkov.dev data not loaded: {Error}", ex.Message);
        }
    });

    if (!opts.OpenBrowser) return;
    var hub = app.Services.GetRequiredService<EventHub>();
    _ = Task.Run(async () =>
    {
        await Task.Delay(3500);
        if (hub.Subscribers == 0) OpenBrowser(local);
        else app.Logger.LogInformation("A Shturman tab is already open, not opening another one");
    });
});

try
{
    app.Run();
}
catch (IOException ex) when (ex.InnerException is Microsoft.AspNetCore.Connections.AddressInUseException)
{
    PortBusyMessage(opts.Port);
}
GC.KeepAlive(singleInstance);

static void WaitForExit(int pid)
{
    try
    {
        using var previous = Process.GetProcessById(pid);
        previous.WaitForExit(20000);
    }
    catch (Exception e) when (e is ArgumentException or InvalidOperationException)
    {
    }
}

static bool PortFree(int port, bool lan)
{
    try
    {
        var probe = new System.Net.Sockets.TcpListener(lan ? System.Net.IPAddress.IPv6Any : System.Net.IPAddress.Loopback, port);
        if (lan) probe.Server.DualMode = true;
        probe.Start();
        probe.Stop();
        return true;
    }
    catch (System.Net.Sockets.SocketException)
    {
        return false;
    }
}

static void PrintBanner(int port)
{
    string[] logo =
    [
        "███████╗██╗  ██╗████████╗██╗   ██╗██████╗ ███╗   ███╗ █████╗ ███╗   ██╗",
        "██╔════╝██║  ██║╚══██╔══╝██║   ██║██╔══██╗████╗ ████║██╔══██╗████╗  ██║",
        "███████╗███████║   ██║   ██║   ██║██████╔╝██╔████╔██║███████║██╔██╗ ██║",
        "╚════██║██╔══██║   ██║   ██║   ██║██╔══██╗██║╚██╔╝██║██╔══██║██║╚██╗██║",
        "███████║██║  ██║   ██║   ╚██████╔╝██║  ██║██║ ╚═╝ ██║██║  ██║██║ ╚████║",
        "╚══════╝╚═╝  ╚═╝   ╚═╝    ╚═════╝ ╚═╝  ╚═╝╚═╝     ╚═╝╚═╝  ╚═╝╚═╝  ╚═══╝",
    ];
    try { Console.Title = "Shturman"; } catch (Exception) { }
    var version = typeof(EventHub).Assembly.GetName().Version?.ToString(3) ?? "";
    Console.WriteLine();
    Console.ForegroundColor = ConsoleColor.Yellow;
    foreach (var line in logo) Console.WriteLine("  " + line);
    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.WriteLine();
    Console.WriteLine($"  Tracker {version}  ·  http://localhost:{port}");
    Console.ResetColor();
    Console.WriteLine();
}

static void PortBusyMessage(int port)
{
    Console.WriteLine();
    Console.WriteLine($"  Port {port} is used by another program.");
    Console.WriteLine("  Start Shturman with another port, e.g.:  Shturman.exe --port 5200");
    Console.WriteLine("  Press any key to close.");
    try { Console.ReadKey(true); } catch (InvalidOperationException) { }
}

static void OpenBrowser(string url)
{
    try
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
    catch
    {
    }
}

static Task DenyAsync(HttpContext ctx, int status, string reason)
{
    ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Phone")
        .LogInformation("Blocked {Address} ({Reason}): {Path}", ctx.Connection.RemoteIpAddress, reason, ctx.Request.Path);
    var lang = ServerText.PickLanguage(ctx.Request.Headers.AcceptLanguage);
    var (title, text) = ServerText.DenyText(reason, lang);
    ctx.Response.StatusCode = status;
    ctx.Response.ContentType = "text/html; charset=utf-8";
    return ctx.Response.WriteAsync($$"""
        <!doctype html><html lang="{{lang}}"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1"><title>Shturman</title>
        <style>body{margin:0;min-height:100vh;display:grid;place-items:center;background:#0b0d10;color:#e8eaee;
        font:16px/1.5 system-ui,sans-serif;text-align:center;padding:24px;box-sizing:border-box}
        h1{font-size:20px;margin:0 0 8px}p{color:#8b94a3;margin:0;max-width:320px}</style></head>
        <body><div><h1>{{System.Net.WebUtility.HtmlEncode(title)}}</h1><p>{{System.Net.WebUtility.HtmlEncode(text)}}</p></div></body></html>
        """);
}

record KeyDone(string? Stop, bool Done);

record SettingsChange(bool? DeleteScreenshotsAfterRaid, bool? DiscordPresence, bool? DebugOutput, string? Language, string? ScreenshotsDir);
