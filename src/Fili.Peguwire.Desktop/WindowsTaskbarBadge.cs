using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia.Controls;
using Fili.Peguwire.Common;
using Microsoft.Extensions.Logging;

namespace Fili.Peguwire.Desktop;

/// <summary>
/// The app icon's badge on Windows: the taskbar button's overlay icon (<c>ITaskbarList3.SetOverlayIcon</c>).
/// Windows shows it unless the person turned taskbar badges off. Called on the UI thread, which is STA.
/// A failure (no taskbar, Explorer restarting) is logged once and the badge stays off; it never stops the app.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsTaskbarBadge(ILogger<WindowsTaskbarBadge> log) : IAppBadge, IDisposable
{
    static readonly Guid TaskbarListClsid = new("56FDF344-FD6D-11d0-958A-006097C9A090");
    static readonly Guid TaskbarList3Iid = new("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf");

    // ITaskbarList3's vtable: IUnknown (3), ITaskbarList (HrInit first, 5), ITaskbarList2 (1), then
    // SetProgressValue … ThumbBarSetImageList (9): SetOverlayIcon is the 19th entry.
    const int HrInitSlot = 3;
    const int SetOverlayIconSlot = 18;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int HrInitFn(IntPtr self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
    delegate int SetOverlayIconFn(IntPtr self, IntPtr hwnd, IntPtr hIcon, string? description);

    IntPtr _taskbar;
    IntPtr _icon;
    bool _failed;

    public void Show(Window window, byte[]? picture, string description)
    {
        if (_failed || window.TryGetPlatformHandle()?.Handle is not { } hwnd || hwnd == IntPtr.Zero)
            return;
        try
        {
            if (_taskbar == IntPtr.Zero)
                _taskbar = Create();
            var icon = picture is null ? IntPtr.Zero : IconFromPng(picture);
            var hr = Slot<SetOverlayIconFn>(SetOverlayIconSlot)(_taskbar, hwnd, icon, picture is null ? null : description);
            // The taskbar keeps its own copy: the one shown before can go.
            if (_icon != IntPtr.Zero)
                DestroyIcon(_icon);
            _icon = icon;
            Marshal.ThrowExceptionForHR(hr);
        }
        catch (Exception e) when (e is COMException or Win32Exception or InvalidOperationException)
        {
            _failed = true;
            log.LogWarning("Taskbar badge unavailable: {Error}", e.Message);
        }
    }

    static IntPtr Create()
    {
        var clsid = TaskbarListClsid;
        var iid = TaskbarList3Iid;
        Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, IntPtr.Zero, ClsctxInprocServer, ref iid, out var taskbar));
        var hr = Marshal.GetDelegateForFunctionPointer<HrInitFn>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(taskbar), HrInitSlot * IntPtr.Size))(taskbar);
        if (hr < 0)
        {
            Marshal.Release(taskbar);
            Marshal.ThrowExceptionForHR(hr);
        }
        return taskbar;
    }

    T Slot<T>(int slot) where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(_taskbar), slot * IntPtr.Size));

    /// <summary>An icon from PNG bytes, which Windows reads as an icon resource since Vista, at the PNG's own size.</summary>
    static IntPtr IconFromPng(byte[] png)
    {
        var icon = CreateIconFromResourceEx(png, (uint)png.Length, true, 0x00030000, 0, 0, 0);
        return icon != IntPtr.Zero ? icon : throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Dispose()
    {
        if (_icon != IntPtr.Zero)
            DestroyIcon(_icon);
        if (_taskbar != IntPtr.Zero)
            Marshal.Release(_taskbar);
        (_icon, _taskbar) = (IntPtr.Zero, IntPtr.Zero);
    }

    const uint ClsctxInprocServer = 1;

    // DllImport, not LibraryImport: that one needs unsafe code in the whole project.
    [DllImport("ole32.dll")]
    static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr instance);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr CreateIconFromResourceEx(byte[] bits, uint size, bool icon, uint version, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);
}
