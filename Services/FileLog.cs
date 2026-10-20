namespace TarkovLiveMap.Services;

sealed class FileLog : ILoggerProvider
{
    const long MaxBytes = 2 * 1024 * 1024;

    readonly object _gate = new();
    readonly string _profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    StreamWriter? _writer;

    public FileLog(string dir)
    {
        Dir = dir;
        Path = System.IO.Path.Combine(dir, "shturman.log");
        try
        {
            Directory.CreateDirectory(dir);
            if (File.Exists(Path) && new FileInfo(Path).Length > MaxBytes)
                File.Move(Path, System.IO.Path.Combine(dir, "shturman.old.log"), overwrite: true);
            _writer = new StreamWriter(new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        }
        catch (Exception)
        {
            _writer = null;
        }
    }

    public string Dir { get; }
    public string Path { get; }

    public void WriteLine(string text)
    {
        lock (_gate)
        {
            try { _writer?.WriteLine(Clean(text)); }
            catch (Exception) { }
        }
    }

    string Clean(string text) =>
        _profile.Length > 3 ? text.Replace(_profile, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase) : text;

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    sealed class Logger(FileLog owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            if (string.IsNullOrEmpty(message) && exception == null) return;
            var level = logLevel switch
            {
                LogLevel.Warning => "WARN  ",
                LogLevel.Error or LogLevel.Critical => "ERROR ",
                LogLevel.Debug or LogLevel.Trace => "debug ",
                _ => "",
            };
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {level}{message}";
            if (exception != null) line += $"{Environment.NewLine}        {exception}";
            owner.WriteLine(line);
        }
    }
}
