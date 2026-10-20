using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace TarkovLiveMap.Services;

sealed class ConsoleLog : ConsoleFormatter
{
    public const string Id = "shturman";

    public ConsoleLog() : base(Id)
    {
    }

    public override void Write<TState>(in LogEntry<TState> entry, IExternalScopeProvider? scopeProvider, TextWriter writer)
    {
        var message = entry.Formatter(entry.State, entry.Exception);
        if (string.IsNullOrEmpty(message) && entry.Exception == null) return;
        var level = entry.LogLevel switch
        {
            LogLevel.Warning => "WARN  ",
            LogLevel.Error or LogLevel.Critical => "ERROR ",
            LogLevel.Debug or LogLevel.Trace => "debug ",
            _ => "",
        };
        writer.Write($"{DateTime.Now:HH:mm:ss}  {level}{message}");
        if (entry.Exception != null) writer.Write($"{Environment.NewLine}        {entry.Exception.GetType().Name}: {entry.Exception.Message}");
        writer.WriteLine();
    }
}
