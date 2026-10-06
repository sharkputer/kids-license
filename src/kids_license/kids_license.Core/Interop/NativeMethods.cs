using System.Runtime.InteropServices;

namespace kids_license.Core.Interop;

/// <summary>SingleInstanceGuard가 쓰는 Win32 P/Invoke 선언만 모아둔 곳.</summary>
internal static class NativeMethods
{
    public const uint WM_CLOSE = 0x0010;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    [DllImport("user32.dll")]
    public static extern int PostMessage(IntPtr hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
}
