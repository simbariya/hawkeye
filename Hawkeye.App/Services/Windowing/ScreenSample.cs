using System.Runtime.InteropServices;

namespace Hawkeye.App.Services.Windowing
{
    /// <summary>
    /// A small piece of the screen, boiled down to a grid of brightness values (v0.2.57), to tell whether the game still
    /// shows the same thing there (the Black Cloud Merchant's "Product list will refresh in" strip: the game sends nothing
    /// when the shop closes). Reads what Windows shows on screen (like a screenshot); never touches the game. Nothing is
    /// kept but the grid, in memory.
    /// </summary>
    public static class ScreenSample
    {
        public const int Columns = 48, Rows = 8;

        /// <summary>The brightness grid of a screen rectangle in device pixels; null if it cannot be read.</summary>
        public static byte[]? Grab(int x, int y, int width, int height)
        {
            if (width < Columns || height < Rows) return null;
            IntPtr screen = GetDC(IntPtr.Zero), dc = IntPtr.Zero, bmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                dc = CreateCompatibleDC(screen);
                bmp = CreateCompatibleBitmap(screen, width, height);
                old = SelectObject(dc, bmp);
                if (!BitBlt(dc, 0, 0, width, height, screen, x, y, SRCCOPY)) return null;
                var info = new BITMAPINFOHEADER
                {
                    biSize = 40, biWidth = width, biHeight = -height,   // the header alone; masks is spare room
                    biPlanes = 1, biBitCount = 32, biCompression = 0, masks = new uint[3],
                };
                var pixels = new byte[width * height * 4];
                SelectObject(dc, old);
                old = IntPtr.Zero;
                if (GetDIBits(dc, bmp, 0, (uint)height, pixels, ref info, 0) == 0) return null;
                return Grid(pixels, width, height);
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (old != IntPtr.Zero) SelectObject(dc, old);
                if (bmp != IntPtr.Zero) DeleteObject(bmp);
                if (dc != IntPtr.Zero) DeleteDC(dc);
                ReleaseDC(IntPtr.Zero, screen);
            }
        }

        /// <summary>Average brightness of each grid cell (BGRA pixels, top row first).</summary>
        public static byte[] Grid(byte[] bgra, int width, int height)
        {
            var sum = new long[Columns * Rows];
            var count = new int[Columns * Rows];
            for (int py = 0; py < height; py++)
            {
                int gy = py * Rows / height;
                for (int px = 0; px < width; px++)
                {
                    int i = (py * width + px) * 4;
                    int lum = (bgra[i] * 29 + bgra[i + 1] * 150 + bgra[i + 2] * 77) >> 8;
                    int g = gy * Columns + px * Columns / width;
                    sum[g] += lum;
                    count[g]++;
                }
            }
            var grid = new byte[Columns * Rows];
            for (int g = 0; g < grid.Length; g++) grid[g] = (byte)(count[g] > 0 ? sum[g] / count[g] : 0);
            return grid;
        }

        /// <summary>Mean difference between two grids, 0 to 255.</summary>
        public static double Difference(byte[] a, byte[] b)
        {
            long d = 0;
            for (int i = 0; i < a.Length && i < b.Length; i++) d += Math.Abs(a[i] - b[i]);
            return (double)d / Math.Max(1, Math.Min(a.Length, b.Length));
        }

        /// <summary>How much the grid varies (standard deviation): text on a bar varies, a black or blank capture does not.</summary>
        public static double Contrast(byte[] grid)
        {
            double mean = grid.Average(v => (double)v);
            return Math.Sqrt(grid.Average(v => (v - mean) * (v - mean)));
        }

        private const uint SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth, biHeight;
            public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage;
            public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant;
            // GetDIBits writes a colour table after the header only for <= 8 bits per pixel; 32-bit needs none.
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 3)] public uint[]? masks;
        }

        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr ho);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, [Out] byte[] bits, ref BITMAPINFOHEADER bmi, uint usage);
    }
}
