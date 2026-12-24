using System.Runtime.InteropServices;

namespace PlainLeaf;

/// <summary>
/// The version installed from the Microsoft Store runs inside a package: Windows gives it a data folder of its own and
/// starts it at sign-in through a task declared in packaging\AppxManifest.xml, not through the Run key.
/// The few Windows Runtime calls are made by hand: their .NET library alone would make the small exe ten times bigger.
/// </summary>
public static unsafe class Packaged
{
    const string TaskId = "PlainLeafStartup";
    enum TaskState { Disabled, DisabledByUser, Enabled, DisabledByPolicy, EnabledByPolicy }

    /// <summary>The name of the package, or null when the exe runs by itself.</summary>
    public static readonly string? Family = FindFamily();

    static string? FindFamily()
    {
        int length = 0;
        if (GetCurrentPackageFamilyName(ref length, null) != 122) return null; // 122: there is a name, the buffer is too small
        var name = new char[length];
        return GetCurrentPackageFamilyName(ref length, name) == 0 ? new string(name, 0, length - 1) : null;
    }

    /// <summary>The folder Windows removes with the app. The notes are never kept here.</summary>
    public static string DataFolder => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages", Family!, "LocalState");

    /// <summary>True when Windows started the app at sign-in.</summary>
    public static bool StartedAtSignIn
    {
        get
        {
            try
            {
                using var app = Factory("Windows.ApplicationModel.AppInstance", new("9d11e77f-9ea6-47af-a6ec-46784c5ba254"));
                using var args = app.Object(7); // GetActivatedEventArgs
                return args.P != 0 && args.Number(6) == 1020; // Kind == StartupTask
            }
            catch (Exception e) when (Expected(e)) { return false; }
        }
    }

    /// <summary>Turning it on may have no effect: once the user has turned it off in the settings of Windows, only there can it be turned on again.</summary>
    public static bool AutoStart
    {
        get
        {
            try { using var task = Task(); return State(task) is TaskState.Enabled or TaskState.EnabledByPolicy; }
            catch (Exception e) when (Expected(e)) { return false; }
        }
        set
        {
            try
            {
                using var task = Task();
                if (!value) task.Do(7); // Disable
                else if (State(task) == TaskState.Disabled) { using var asked = task.Object(6); Wait(asked); } // RequestEnableAsync
            }
            catch (Exception e) when (Expected(e)) { }
        }
    }

    static bool Expected(Exception e) => e is COMException or InvalidCastException or DllNotFoundException or EntryPointNotFoundException or TimeoutException
        or UnauthorizedAccessException or ArgumentException or System.IO.IOException or NotImplementedException or InvalidOperationException;

    static TaskState State(Com task) => (TaskState)task.Number(8);

    static Com Task()
    {
        using var tasks = Factory("Windows.ApplicationModel.StartupTask", new("ee5b60bd-a148-41a7-b26e-e8b88a1e62f8"));
        nint id = Text(TaskId), found;
        try { Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint, nint*, int>)tasks.Slot(7))(tasks.P, id, &found)); } // GetAsync
        finally { WindowsDeleteString(id); }
        using var search = new Com(found);
        Wait(search);
        return search.Object(8); // GetResults
    }

    /// <summary>Waits for an asynchronous call to end, through IAsyncInfo.Status.</summary>
    static void Wait(Com operation)
    {
        var iid = new Guid("00000036-0000-0000-c000-000000000046");
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(operation.P, in iid, out nint p));
        using var info = new Com(p);
        for (int i = 0; info.Number(7) == 0; i++)
        {
            if (i > 500) throw new TimeoutException();
            Thread.Sleep(10);
        }
    }

    static Com Factory(string type, Guid iid)
    {
        nint name = Text(type);
        try { Marshal.ThrowExceptionForHR(RoGetActivationFactory(name, in iid, out nint p)); return new(p); }
        finally { WindowsDeleteString(name); }
    }

    static nint Text(string s) { Marshal.ThrowExceptionForHR(WindowsCreateString(s, s.Length, out nint h)); return h; }

    /// <summary>A Windows Runtime object; the methods are called by their position, the first six being those every object has.</summary>
    sealed class Com(nint p) : IDisposable
    {
        public nint P => p;
        public nint Slot(int i) => (*(nint**)p)[i];
        public void Do(int slot) => Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, int>)Slot(slot))(p));
        public int Number(int slot) { int n; Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, int*, int>)Slot(slot))(p, &n)); return n; }
        public Com Object(int slot) { nint o; Marshal.ThrowExceptionForHR(((delegate* unmanaged<nint, nint*, int>)Slot(slot))(p, &o)); return new(o); }
        public void Dispose() { if (p != 0) Marshal.Release(p); }
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFamilyName(ref int length, [Out] char[]? name);
    [DllImport("combase")] static extern int RoGetActivationFactory(nint type, in Guid iid, out nint factory);
    [DllImport("combase", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int length, out nint h);
    [DllImport("combase")] static extern int WindowsDeleteString(nint h);
}
