// Barkeep: Sends a file to the Windows Recycle Bin instead of deleting it for good.
// Uses one standard Windows function (SHFileOperation). Used by LayoutLibrary.Delete.

using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Barkeep.Library;

/// <summary>Sends files to the Windows Recycle Bin instead of deleting them for good.</summary>
public static class RecycleBin
{
    public static void Send(string path)
    {
        if (!File.Exists(path))
            return;

        var op = new ShFileOpStruct
        {
            wFunc = FoDelete,
            // The list of files is ended by two null characters.
            pFrom = Path.GetFullPath(path) + "\0\0",
            fFlags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi,
        };

        var result = SHFileOperation(ref op);
        if (result != 0 || op.fAnyOperationsAborted)
            throw new IOException($"Windows couldn't move the file to the Recycle Bin (code {result}).");
    }

    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct lpFileOp);
}
