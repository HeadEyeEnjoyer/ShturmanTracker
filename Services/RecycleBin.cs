using System.Runtime.InteropServices;

namespace TarkovLiveMap.Services;

static class RecycleBin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ShFileOp
    {
        public IntPtr Hwnd;
        public uint Func;
        public string From;
        public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)] public bool AnyOperationsAborted;
        public IntPtr NameMappings;
        public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHFileOperation(ref ShFileOp op);

    const uint FoDelete = 3;
    const ushort FofSilent = 0x0004, FofNoConfirmation = 0x0010, FofAllowUndo = 0x0040, FofNoErrorUi = 0x0400;

    public static int Move(IReadOnlyList<string> files)
    {
        if (files.Count == 0 || !OperatingSystem.IsWindows()) return 0;
        var op = new ShFileOp
        {
            Func = FoDelete,
            From = string.Join('\0', files.Select(Path.GetFullPath)) + "\0\0",
            Flags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi,
        };
        SHFileOperation(ref op);
        return files.Count(f => !File.Exists(f));
    }
}
