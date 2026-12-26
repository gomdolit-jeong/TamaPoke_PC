using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using TamaPoke.Utils;
using TamaPoke.Utils.Cloud;
using TamaPoke.Utils.Web;
using Point = System.Windows.Point;

namespace TamaPoke.Views.Web
{
    // 게임 화면 창의 모양 (지금 화면을 보고 pc.js가 알려 줍니다)
    public enum GameShape
    {
        Round, // 키우는 화면: 몬스터볼
        Card,  // 도감, 파티, 설정 등
        Board, // 배틀, 미니게임 (낮은 카드)
        Wide,  // 시작 화면, 서바이벌, 디펜스
        Walk,  // 산책: 창을 숨기고 포켓몬이 바탕화면을 돌아다님
    }

    // 웹판과 같은 게임 화면을 띄우는 창입니다.
    // 웹 화면은 투명한 WPF 창 안에 그릴 수 없어서, 이 창을 원으로 자르고 그 위에 테두리만 그린 투명 창(BallFrame)을 겹칩니다.
    // 이 파일은 창 모양, GameWindow.Page.cs는 웹 화면과 주고받는 일, GameWindow.Tray.cs는 트레이·산책·종료를 맡습니다.
    public partial class GameWindow : Window
    {
        public const double FRAME_SIZE = 360, BALL_SIZE = 292; // 테두리 창 / 웹 화면 원
        public const double BALL_GAP = (FRAME_SIZE - BALL_SIZE) / 2;
        private const double MENU_OVERLAP = 3; // 메뉴 창과 테두리 창의 투명한 가장자리를 겹쳐서 메뉴를 ☰에 붙입니다.

        public BallFrame Frame { get; } = new();
        public BallMenu Menu { get; } = new();
        public GameShape Shape { get; private set; }
        public double BallOpacity { get; private set; } = 1;

        private Point? _ballAt; // 몬스터볼(테두리 창)의 왼쪽 위
        private Rect _openedAt; // 카드가 처음 펼쳐진 자리. 옮기지 않았으면 몬스터볼은 원래 자리로 돌아갑니다.

        private static readonly TimeSpan BackLimit = TimeSpan.FromSeconds(1); // 넓은 창의 ✕에 웹 화면이 대답하기를 기다리는 시간
        private bool _isGoingBack;

        private IntPtr Handle => new WindowInteropHelper(this).Handle;
        private DpiScale Dpi => VisualTreeHelper.GetDpi(this);

        public GameWindow(WebSaveStore store, WebCloud cloud)
        {
            _store = store;
            _cloud = cloud;
            InitializeComponent();

            Frame.LocationChanged += (_, _) => { if (Shape == GameShape.Round) Place(Frame.Left + BALL_GAP, Frame.Top + BALL_GAP, BALL_SIZE, BALL_SIZE); };
            Frame.PreviewKeyDown += (_, e) => { if (ShortcutOf(e) is { } name) { e.Handled = true; OnShortcut(name); } };
            Frame.PreviewMouseLeftButtonDown += (_, _) => { if (!Frame.MenuButton.IsMouseOver) Menu.Hide(); };
            Frame.MouseRightButtonUp += (_, _) => ToggleMenu();
            Frame.MenuPressed += ToggleMenu;
            Frame.SoundPressed += () => Run("pcSound()");
            Frame.OpacityPicked += SetBallOpacity;
            Frame.PinPressed += () =>
            {
                Topmost = Frame.Topmost = !Topmost;
                Frame.ShowPinned(Topmost);
            };
            Frame.MinimizePressed += () => WindowState = WindowState.Minimized;
            Frame.ClosePressed += ConfirmAndExit;
            Menu.Picked += PickMenu;
            Menu.IsVisibleChanged += (_, _) => { if (!Menu.IsVisible) Run("pcFolded()"); };
            System.Windows.Application.Current.Deactivated += (_, _) => Menu.Hide(); // 다른 프로그램을 누르면 접습니다.
            Closing += GameWindow_Closing;

            ConnectStore();
            SetupTray();
        }

        // 창을 만들자마자 몬스터볼을 보여 주고, 웹 화면은 준비되는 대로 그 안에 나타납니다.
        public void Open()
        {
            new WindowInteropHelper(this).EnsureHandle();
            _tray.Visible = TestArea == null;
            SetShape(GameShape.Round);
            _ = StartPageAsync();
        }

        public void SetShape(GameShape shape)
        {
            Menu.Hide();
            if (_ballAt == null)
            {
                Rect screen = CurrentWorkArea();
                _ballAt = new Point(screen.Left + (screen.Width - FRAME_SIZE) / 2, screen.Top + (screen.Height - FRAME_SIZE) / 2);
            }
            else if (Shape == GameShape.Round) _ballAt = new Point(Frame.Left, Frame.Top);
            else if (Shape != GameShape.Walk && (Math.Abs(Left - _openedAt.Left) > 2 || Math.Abs(Top - _openedAt.Top) > 2))
                _ballAt = new Point(Left + (ActualWidth - FRAME_SIZE) / 2, Top + (ActualHeight - FRAME_SIZE) / 2); // 카드를 옮겼으면 옮긴 자리로

            Shape = shape;
            if (shape == GameShape.Walk)
            {
                Frame.Hide();
                Hide();
            }
            else if (shape == GameShape.Round) ShowBall(_ballAt.Value, CurrentWorkArea());
            else ShowCard(shape, _ballAt.Value, CurrentWorkArea());
        }

        private void ShowBall(Point at, Rect screen)
        {
            // 모니터를 뺐을 때처럼 화면 밖에 있으면 가운데가 보이는 자리까지 데려옵니다.
            at.X = Math.Clamp(at.X, screen.Left - FRAME_SIZE / 2, screen.Right - FRAME_SIZE / 2);
            at.Y = Math.Clamp(at.Y, screen.Top - FRAME_SIZE / 2, screen.Bottom - FRAME_SIZE / 2);

            TopBar.Visibility = Visibility.Collapsed;
            WindowNative.SetRound(Handle, (int)Math.Round(BALL_SIZE * Dpi.DpiScaleX));
            Place(at.X + BALL_GAP, at.Y + BALL_GAP, BALL_SIZE, BALL_SIZE);
            Show();
            Frame.Owner ??= this;
            Frame.Left = at.X;
            Frame.Top = at.Y;
            Frame.Show();
        }

        // 몬스터볼 자리를 가운데로 펼치되, 화면 밖으로 나가지 않게 합니다.
        private void ShowCard(GameShape shape, Point ball, Rect screen)
        {
            var (width, height) = shape switch
            {
                GameShape.Card => (400.0, 620.0),
                GameShape.Board => (400.0, 474.0),
                _ => (980.0, 780.0),
            };
            width = Math.Min(width, screen.Width);
            height = Math.Min(height, screen.Height);
            double left = Math.Clamp(ball.X + (FRAME_SIZE - width) / 2, screen.Left, screen.Right - width);
            double top = Math.Clamp(ball.Y + (FRAME_SIZE - height) / 2, screen.Top, screen.Bottom - height);

            Frame.Hide();
            TopBar.Visibility = shape == GameShape.Wide ? Visibility.Visible : Visibility.Collapsed;
            WindowNative.SetRound(Handle, null);
            Place(left, top, width, height);
            Show();
            _openedAt = new Rect(left, top, width, height);
        }

        // 오른쪽 클릭이나 ☰로 메뉴를 폈다 접습니다. 몬스터볼을 가리지 않게 ☰ 옆(왼쪽)에 띄우고, 자리가 없으면 오른쪽에 띄웁니다.
        private void ToggleMenu()
        {
            if (Menu.IsVisible || Menu.IsEmpty || Shape != GameShape.Round)
            {
                Menu.Hide();
                return;
            }
            Rect screen = CurrentWorkArea();
            double left = Frame.Left + MENU_OVERLAP - Menu.Width;
            if (left < screen.Left) left = Frame.Left + FRAME_SIZE - MENU_OVERLAP;
            Menu.Open(Frame, Math.Clamp(left, screen.Left, screen.Right - Menu.Width),
                Math.Clamp(Frame.Top + (FRAME_SIZE - Menu.Height) / 2, screen.Top, screen.Bottom - Menu.Height));
        }

        // 고른 줄의 버튼을 웹 화면에서 대신 누릅니다. 새로 열린 화면이 바로 키보드를 받게 합니다.
        private void PickMenu(MenuRow row)
        {
            if (Frame.IsActive) Activate();
            _view?.Focus();
            Run($"pcPress({row.Index}, {JsonSerializer.Serialize(row.Text)})");
        }

        // 웹 화면 안을 끌면 끈 만큼 창을 옮깁니다. 몬스터볼일 때는 테두리가 움직이고 이 창이 따라갑니다.
        public void MoveBy(double dx, double dy)
        {
            Window target = Shape == GameShape.Round ? Frame : this;
            target.Left += dx;
            target.Top += dy;
        }

        public void SetBallOpacity(double opacity)
        {
            BallOpacity = opacity;
            Frame.Opacity = opacity;
            Frame.ShowOpacity(opacity);
            WindowNative.SetOpacity(Handle, opacity);
        }

        // 확인용: 화면 밖의 이 영역에 창을 띄웁니다.
        public Rect? TestArea { get; init; }

        // 지금 창이 있는 모니터의 작업 영역 (WPF 단위)
        private Rect CurrentWorkArea()
        {
            if (TestArea is { } area) return area;
            var screen = (_ballAt == null ? System.Windows.Forms.Screen.PrimaryScreen : null) ?? System.Windows.Forms.Screen.FromHandle(Handle);
            var pixels = screen.WorkingArea;
            return new Rect(pixels.X / Dpi.DpiScaleX, pixels.Y / Dpi.DpiScaleY, pixels.Width / Dpi.DpiScaleX, pixels.Height / Dpi.DpiScaleY);
        }

        private void Place(double x, double y, double width, double height) =>
            WindowNative.Place(Handle, (int)Math.Round(x * Dpi.DpiScaleX), (int)Math.Round(y * Dpi.DpiScaleY),
                (int)Math.Round(width * Dpi.DpiScaleX), (int)Math.Round(height * Dpi.DpiScaleY));

        // 단축키: Ctrl+O 설정, Ctrl+U 업데이트, Ctrl+W 산책, Esc 메뉴 접기. 웹 화면을 누른 뒤에는 pc.js가 받고, 테두리를 누른 뒤에는 여기서 받습니다.
        private static string? ShortcutOf(System.Windows.Input.KeyEventArgs e) => (Keyboard.Modifiers, e.Key) switch
        {
            (ModifierKeys.Control, Key.O) => "settings",
            (ModifierKeys.Control, Key.U) => "update",
            (ModifierKeys.Control, Key.W) => "walk",
            (ModifierKeys.None, Key.Escape) => "fold",
            _ => null,
        };

        private void TopBar_MouseDown(object sender, MouseButtonEventArgs e) => DragMove();
        private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        // 서바이벌, 디펜스처럼 넓은 창으로 하는 게임에서는 프로그램을 끄지 않고 몬스터볼로 돌아옵니다.
        // 웹 화면이 멈춰서 대답이 없으면 프로그램을 끝낼지 묻습니다.
        private async void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isGoingBack) return;
            _isGoingBack = true;
            var back = RunAsync("pcBack()");
            bool isBack = await Task.WhenAny(back, Task.Delay(BackLimit)) == back && await back == "true";
            _isGoingBack = false;
            if (!isBack) ConfirmAndExit();
        }
    }
}
