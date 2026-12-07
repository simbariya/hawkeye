using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Hawkeye.App.Services.Windowing
{
    /// <summary>
    /// Whether the mouse is over the meter window (v0.2.63). The header buttons show only then. CSS :hover was not
    /// enough (v0.2.62, owner: "they appear on hover, but dont disappear after"): the meter never takes focus, and when
    /// the mouse moves on to the game the page is not told it left, so :hover stayed on. MainWindow asks Windows where
    /// the cursor is ten times a second instead.
    /// </summary>
    public static class MeterHover
    {
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        /// <summary>The mouse is over the meter, as of MainWindow's last check.</summary>
        public static volatile bool Over;

        /// <summary>Is the cursor inside this window's rectangle right now (screen pixels, any DPI)?</summary>
        public static bool CursorInside(Window window)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero || !window.IsVisible || window.WindowState == WindowState.Minimized) return false;
            if (!GetCursorPos(out var p) || !GetWindowRect(hwnd, out var r)) return false;
            return p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom;
        }
    }
}
