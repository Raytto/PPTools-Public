using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace PpTools {
internal sealed record FileHit(string Path) {
    public bool Open() {
        Process.Start(new ProcessStartInfo(Path) { UseShellExecute = true });
        FileSearch.Everything_IncRunCountFromFileNameW(Path);
        return true;
    }

    public bool OpenWith() {
        var options = new OpenAsInfo { File = Path, Flags = 4 }; // OAIF_EXEC
        int result = SHOpenWithDialog(IntPtr.Zero, ref options);
        if (result == unchecked((int)0x800704C7)) return false; // User cancelled.
        Marshal.ThrowExceptionForHR(result);
        return true;
    }

    public bool Reveal() {
        Marshal.ThrowExceptionForHR(SHParseDisplayName(Path, IntPtr.Zero, out var item, 0, out _));
        try {
            // With zero children, Explorer selects the absolute item in its parent.
            Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(item, 0, IntPtr.Zero, 0));
        } finally {
            Marshal.FreeCoTaskMem(item);
        }
        return true;
    }

    public bool Properties() {
        if (!SHObjectProperties(IntPtr.Zero, 2, Path, null)) // SHOP_FILEPATH
            throw new IOException("无法打开属性：" + Path);
        return true;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct OpenAsInfo { public string File; public string Class; public uint Flags; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SHOpenWithDialog(IntPtr owner, ref OpenAsInfo options);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint mask, out uint attributes);
    [DllImport("shell32.dll", ExactSpelling = true)]
    static extern int SHOpenFolderAndSelectItems(IntPtr folder, uint count, IntPtr children, uint flags);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SHObjectProperties(IntPtr owner, uint flags, string name, string page);
}
}
