using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TamaPoke.Views.Web
{
    // 게임 화면 창에 쓰는 Win32 함수: 창을 원으로 자르기, 투명도, 둥근 모서리, 앞으로 나오지 않는 창
    internal static class WindowNative
    {
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr hwnd, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateEllipticRgn(int left, int top, int right, int bottom);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private const uint SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
        private const int ANY_PROCESS = -1;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33, CORNER_SQUARE = 1, CORNER_ROUND = 2;
        private const int GWL_EXSTYLE = -20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000, LWA_ALPHA = 2, WM_STYLECHANGING = 0x7C;

        // 이 프로그램이 앞에 있을 때, 먼저 켜 둔 프로그램이 자기 창을 앞으로 가져올 수 있게 합니다.
        public static void AllowOthersToFront() => AllowSetForegroundWindow(ANY_PROCESS);

        // 창을 눌러도 앞으로 나오지 않게 해서, 키보드는 하던 화면에 그대로 둡니다.
        public static void NeverActivate(IntPtr hwnd) => SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_NOACTIVATE);

        public static void Place(IntPtr hwnd, int x, int y, int width, int height) =>
            SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);

        // diameter가 있으면 그 지름의 원으로 자르고, 없으면 네모로 되돌립니다. (네모일 때 모서리는 윈도우 11이 둥글게 그림)
        public static void SetRound(IntPtr hwnd, int? diameter)
        {
            int corner = diameter != null ? CORNER_SQUARE : CORNER_ROUND;
            DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
            SetWindowRgn(hwnd, diameter is { } size ? CreateEllipticRgn(0, 0, size + 1, size + 1) : IntPtr.Zero, true);
        }

        // 창 투명도. WPF는 투명 창(AllowsTransparency)이 아니면 WS_EX_LAYERED를 스스로 지우므로, 스타일이 바뀔 때 먼저 받아서 지킵니다.
        // 불투명할 때는 원래대로 되돌려 그리는 부담을 없앱니다.
        private static bool _isLayered;

        public static void SetOpacity(IntPtr hwnd, double opacity)
        {
            bool wasLayered = _isLayered;
            _isLayered = opacity < 0.995;
            if (!wasLayered && !_isLayered) return;

            var source = HwndSource.FromHwnd(hwnd);
            if (!wasLayered) source.AddHook(KeepLayered);
            int style = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, _isLayered ? style | WS_EX_LAYERED : style & ~WS_EX_LAYERED);
            if (_isLayered) SetLayeredWindowAttributes(hwnd, 0, (byte)Math.Round(opacity * 255), LWA_ALPHA);
            else source.RemoveHook(KeepLayered);
        }

        private static IntPtr KeepLayered(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != WM_STYLECHANGING || (int)wParam != GWL_EXSTYLE) return IntPtr.Zero;
            int style = Marshal.ReadInt32(lParam, 4); // STYLESTRUCT.styleNew
            Marshal.WriteInt32(lParam, 4, _isLayered ? style | WS_EX_LAYERED : style & ~WS_EX_LAYERED);
            handled = true; // WPF가 다시 지우지 않게
            return IntPtr.Zero;
        }
    }
}
