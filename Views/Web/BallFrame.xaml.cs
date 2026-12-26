using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TamaPoke.Utils;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace TamaPoke.Views.Web
{
    // 게임 화면 창 위에 겹치는 몬스터볼 테두리와 버튼
    public partial class BallFrame : Window
    {
        // 투명도 원호 (IdleView와 같은 값): 위로 올리면 진하게, 아래로 내리면 흐리게
        private const double CENTER = 160, RADIUS = 150, TOP_DEGREES = -72, BOTTOM_DEGREES = -12, MIN_OPACITY = 0.15;

        public event Action? MenuPressed, SoundPressed, PinPressed, MinimizePressed, ClosePressed;
        public event Action<double>? OpacityPicked;

        public BallFrame()
        {
            InitializeComponent();
            OpacityTrack.Data = OpacityHitArea.Data = ArcGeometry(TOP_DEGREES, BOTTOM_DEGREES);
            ShowOpacity(1);
            ShowMuted(false);
        }

        public void ShowMuted(bool isMuted)
        {
            MuteIcon.Source = new BitmapImage(new Uri($"pack://application:,,,/TamaPoke;component/Assets/UI/icon_sound_{(isMuted ? "off" : "on")}.png"));
            MuteButton.Background = BrushCache.Get(isMuted ? "#FFEBEE" : "#E8F5E9");
            MuteButton.BorderBrush = BrushCache.Get(isMuted ? "#E53935" : "#4CAF50");
        }

        public void ShowPinned(bool isPinned) => PinButton.Background = BrushCache.Get(isPinned ? "#FF2196F3" : "#80000000");

        public void ShowOpacity(double opacity)
        {
            double ratio = Math.Clamp((opacity - MIN_OPACITY) / (1 - MIN_OPACITY), 0, 1);
            double degrees = BOTTOM_DEGREES + (TOP_DEGREES - BOTTOM_DEGREES) * ratio;
            Point thumb = ArcPoint(degrees);
            Canvas.SetLeft(OpacityThumb, thumb.X - OpacityThumb.Width / 2);
            Canvas.SetTop(OpacityThumb, thumb.Y - OpacityThumb.Height / 2);
            OpacityFill.Data = ArcGeometry(degrees, BOTTOM_DEGREES);
        }

        private static Point ArcPoint(double degrees)
        {
            double radians = degrees * Math.PI / 180;
            return new Point(CENTER + RADIUS * Math.Cos(radians), CENTER + RADIUS * Math.Sin(radians));
        }

        private static Geometry ArcGeometry(double from, double to)
        {
            var figure = new PathFigure { StartPoint = ArcPoint(from) };
            figure.Segments.Add(new ArcSegment(ArcPoint(to), new Size(RADIUS, RADIUS), 0, false, SweepDirection.Clockwise, true));
            return new PathGeometry(new[] { figure });
        }

        private void PickOpacity(Point point)
        {
            double degrees = Math.Clamp(Math.Atan2(point.Y - CENTER, point.X - CENTER) * 180 / Math.PI, TOP_DEGREES, BOTTOM_DEGREES);
            double opacity = MIN_OPACITY + (1 - MIN_OPACITY) * (BOTTOM_DEGREES - degrees) / (BOTTOM_DEGREES - TOP_DEGREES);
            ShowOpacity(opacity);
            OpacityPicked?.Invoke(opacity);
        }

        private void OpacityArc_MouseDown(object sender, MouseButtonEventArgs e)
        {
            ((UIElement)sender).CaptureMouse();
            PickOpacity(e.GetPosition(OpacityArc));
            e.Handled = true;
        }

        private void OpacityArc_MouseMove(object sender, MouseEventArgs e)
        {
            if (((UIElement)sender).IsMouseCaptured) PickOpacity(e.GetPosition(OpacityArc));
        }

        private void OpacityArc_MouseUp(object sender, MouseButtonEventArgs e) => ((UIElement)sender).ReleaseMouseCapture();

        private void Band_MouseDown(object sender, MouseButtonEventArgs e) => DragMove();
        private void MenuButton_Click(object sender, RoutedEventArgs e) => MenuPressed?.Invoke();
        private void MuteButton_Click(object sender, RoutedEventArgs e) => SoundPressed?.Invoke();
        private void PinButton_Click(object sender, RoutedEventArgs e) => PinPressed?.Invoke();
        private void MinimizeButton_Click(object sender, RoutedEventArgs e) => MinimizePressed?.Invoke();
        private void CloseButton_Click(object sender, RoutedEventArgs e) => ClosePressed?.Invoke();
    }
}
