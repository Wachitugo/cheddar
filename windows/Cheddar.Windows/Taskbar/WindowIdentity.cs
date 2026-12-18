using System.Runtime.InteropServices;
using System.Text;

namespace Cheddar.Windows.Taskbar;

/// <summary>
/// Gives Cheddar's windows their own taskbar identity (AppUserModelID). Without it, Windows 11 matches them with the
/// Start menu shortcut and draws a saved copy of that icon: it stays the old one after an update, and never shows the
/// battery. With it, the button shows the window's icon.
/// It's set on the windows and not on the process, so notifications keep Cheddar's name.
/// </summary>
internal static unsafe class WindowIdentity
{
    private const string Id = "io.github.wachitugo.cheddar.window";

    // System.AppUserModel.* properties.
    private static readonly Guid AppUserModel = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3");
    private const uint RelaunchCommand = 2;
    private const uint RelaunchDisplayNameResource = 4;
    private const uint AppId = 5;

    private static readonly Guid IidPropertyStore = new("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99");

    // vtable slots: IUnknown 0–2, IPropertyStore.SetValue 6, Commit 7.
    private const int SlotRelease = 2;
    private const int SlotSetValue = 6;
    private const int SlotCommit = 7;

    public static void Apply(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || Environment.ProcessPath is not { } exe || IsPinnedWithoutId()) return;
        var iid = IidPropertyStore;
        var hr = SHGetPropertyStoreForWindow(hwnd, ref iid, out var store);
        if (hr < 0 || store == IntPtr.Zero)
        {
            Shell.Debug($"window identity {hwnd}: hr=0x{hr:X8}");
            return;
        }
        try
        {
            // What the taskbar saves if the button is pinned. Without RelaunchIconResource: the button would show that
            // icon instead of the window's. The id goes last: it's the one that applies them.
            Set(store, RelaunchCommand, $"\"{exe}\"");
            Set(store, RelaunchDisplayNameResource, "Cheddar");
            hr = Set(store, AppId, Id);
            ((delegate* unmanaged[Stdcall]<IntPtr, int>)Slot(store, SlotCommit))(store);
            Shell.Debug($"window identity {hwnd}: hr=0x{hr:X8}");
        }
        finally
        {
            ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(store, SlotRelease))(store);
        }
    }

    /// <summary>
    /// Cheddar was pinned from its shortcut: that button has no id, and a window with one would open a second button.
    /// </summary>
    private static bool IsPinnedWithoutId()
    {
        try
        {
            var pinned = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (!Directory.Exists(pinned)) return false;
            var id = Encoding.Unicode.GetBytes(Id);
            return Directory.EnumerateFiles(pinned, "Cheddar*.lnk").Any(f => File.ReadAllBytes(f).AsSpan().IndexOf(id) < 0);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static int Set(IntPtr store, uint property, string text)
    {
        var key = new PropertyKey { Format = AppUserModel, Id = property };
        var value = new PropVariant { Type = VT_LPWSTR, Pointer = Marshal.StringToCoTaskMemUni(text) };
        try
        {
            return ((delegate* unmanaged[Stdcall]<IntPtr, PropertyKey*, PropVariant*, int>)Slot(store, SlotSetValue))(store, &key, &value);
        }
        finally
        {
            Marshal.FreeCoTaskMem(value.Pointer);
        }
    }

    private static IntPtr Slot(IntPtr obj, int index) => (*(IntPtr**)obj)[index];

    private const ushort VT_LPWSTR = 31;

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        public Guid Format;
        public uint Id;
    }

    /// <summary>PROPVARIANT: the value is at offset 8 and takes two pointers.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PropVariant
    {
        public ushort Type;
        private readonly ushort _reserved1, _reserved2, _reserved3;
        public IntPtr Pointer;
        private readonly IntPtr _rest;
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out IntPtr store);
}
