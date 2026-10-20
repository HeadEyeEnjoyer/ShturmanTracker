using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TarkovLiveMap.Services;

public sealed class PhoneAccess
{
    public const string CookieName = "tlm_pair";

    sealed class State
    {
        public bool Enabled { get; set; }
        public string Token { get; set; } = "";
    }

    readonly string _path;
    readonly object _gate = new();
    readonly State _state;

    public PhoneAccess(AppOptions opts)
    {
        _path = Path.Combine(Path.GetDirectoryName(opts.CacheDir)!, "phone.json");
        _state = Load() ?? new State();
        if (string.IsNullOrEmpty(_state.Token)) _state.Token = NewToken();
        if (opts.Lan) _state.Enabled = true;
        Save();
    }

    public bool Enabled
    {
        get { lock (_gate) return _state.Enabled; }
    }

    public bool ListeningOnLan { get; set; }

    public string Token
    {
        get { lock (_gate) return _state.Token; }
    }

    public void SetEnabled(bool enabled)
    {
        lock (_gate) _state.Enabled = enabled;
        Save();
    }

    public void Rotate()
    {
        lock (_gate) _state.Token = NewToken();
        Save();
    }

    public bool IsValid(string? token)
    {
        if (string.IsNullOrEmpty(token)) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(token), Encoding.UTF8.GetBytes(Token));
    }

    public static bool IsLocal(HttpContext ctx)
    {
        var ip = ctx.Connection.RemoteIpAddress;
        if (ip is { IsIPv4MappedToIPv6: true }) ip = ip.MapToIPv4();
        return ip != null && IPAddress.IsLoopback(ip);
    }

    public static IReadOnlyList<string> LanAddresses()
    {
        var found = new List<(string Ip, int Rank)>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            var props = nic.GetIPProperties();
            var virtualNic = $"{nic.Name} {nic.Description}".Contains("virtual", StringComparison.OrdinalIgnoreCase)
                             || nic.Description.Contains("vEthernet", StringComparison.OrdinalIgnoreCase)
                             || nic.Description.Contains("VMware", StringComparison.OrdinalIgnoreCase);
            var hasGateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                                                             && !g.Address.Equals(IPAddress.Any));
            foreach (var addr in props.UnicastAddresses)
            {
                if (addr.Address.AddressFamily != AddressFamily.InterNetwork || !IsPrivate(addr.Address)) continue;
                found.Add((addr.Address.ToString(), (hasGateway ? 0 : 2) + (virtualNic ? 1 : 0)));
            }
        }
        return found.OrderBy(f => f.Rank).Select(f => f.Ip).Distinct().ToList();
    }

    static bool IsPrivate(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }

    static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_');

    State? Load()
    {
        try
        {
            return File.Exists(_path) ? JsonSerializer.Deserialize<State>(File.ReadAllText(_path)) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    void Save()
    {
        try
        {
            string json;
            lock (_gate) json = JsonSerializer.Serialize(_state);
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, json);
        }
        catch (IOException)
        {
        }
    }
}
