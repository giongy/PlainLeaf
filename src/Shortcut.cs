using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace PlainLeaf;

/// <summary>The icon of the program on the desktop.</summary>
public static class Shortcut
{
    /// <summary>
    /// What the shortcut opens. The exe installed by the Store sits in a folder closed to the user, which changes name at every
    /// update: there it is the entry of the Start menu, by the Id written in packaging\AppxManifest.xml.
    /// </summary>
    static string Target => Packaged.Family != null ? $@"shell:AppsFolder\{Packaged.Family}!PlainLeaf" : Settings.Exe!;

    static string Desktop => Settings.TestHome ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    /// <summary>Puts the shortcut on the desktop, in place of the one already there. Returns false when Windows does not allow it.</summary>
    public static bool OnDesktop()
    {
        try { Create(Path.Combine(Desktop, "PlainLeaf.lnk"), Target); return true; }
        catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }

    public static void Create(string file, string target)
    {
        Marshal.ThrowExceptionForHR(SHParseDisplayName(target, 0, out nint item, 0, out _));
        var link = new ShellLink();
        try
        {
            ((IShellLink)link).SetIDList(item);
            ((IPersistFile)link).Save(file, true);
        }
        finally
        {
            Marshal.FreeCoTaskMem(item);
            Marshal.FinalReleaseComObject(link);
        }
    }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink;

    /// <summary>Only the first methods, in their order: the others are not used.</summary>
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLink
    {
        void GetPath(nint file, int length, nint data, uint flags);
        void GetIDList(out nint item);
        void SetIDList(nint item);
    }

    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string name, nint context, out nint item, uint ask, out uint attributes);
}
