using System.IO;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TamaPoke.Views.Web
{
    // 메뉴의 한 줄. Index가 없으면 누르지 않는 글입니다. (서버 저장 상태, 놔줄지 묻는 말)
    public sealed record MenuRow(string Text, string Icon, int? Index, bool IsOn, bool HasLine)
    {
        [JsonIgnore] public ImageSource? Picture { get; set; }

        // 단어 중간에서 줄이 바뀌지 않게, 붙어 있는 글자 사이에 "여기서 나누지 않음"(U+2060)을 넣습니다.
        public string Note => string.Join(' ', Text.Split(' ').Select(word => string.Join('\u2060', word.ToCharArray())));
    }

    // 몬스터볼 옆에 뜨는 작은 메뉴
    public partial class BallMenu : Window
    {
        // 그림은 웹 화면이 그려서 보내 줍니다. PC에만 있는 "업데이트"만 여기서 넣어 둡니다.
        private readonly Dictionary<string, ImageSource> _icons = new() { ["update"] = new BitmapImage(new Uri("pack://application:,,,/TamaPoke;component/Assets/UI/icon_update.png")) };
        private IReadOnlyList<MenuRow> _rows = Array.Empty<MenuRow>();

        public event Action<MenuRow>? Picked;
        public bool IsEmpty => _rows.Count == 0;

        public BallMenu()
        {
            InitializeComponent();
            SourceInitialized += (_, _) => WindowNative.NeverActivate(new WindowInteropHelper(this).Handle);
        }

        // 웹판 메뉴가 바뀔 때마다 옵니다. 띄워 둔 채로 바뀌어도 보던 자리는 그대로입니다.
        public void SetRows(IReadOnlyList<MenuRow> rows)
        {
            _rows = rows;
            ShowRows();
        }

        public void SetIcon(string name, byte[] png)
        {
            _icons[name] = BitmapFrame.Create(new MemoryStream(png), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            ShowRows();
        }

        private void ShowRows()
        {
            foreach (var row in _rows) row.Picture = _icons.GetValueOrDefault(row.Icon);
            Rows.ItemsSource = _rows;
            Rows.Items.Refresh();
        }

        public void Open(Window owner, double left, double top)
        {
            Owner ??= owner;
            Topmost = owner.Topmost;
            Left = left;
            Top = top;
            Scroller.ScrollToTop();
            Show();
        }

        private void Item_Click(object sender, RoutedEventArgs e) => Picked?.Invoke((MenuRow)((FrameworkElement)sender).DataContext);
    }
}
