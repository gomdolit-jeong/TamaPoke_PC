using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using TamaPoke.Utils;
using TamaPoke.Utils.Cloud;
using TamaPoke.Utils.Web;

namespace TamaPoke.Views.Web
{
    // 웹 화면을 열고, 세이브·로그인·그림을 주고받습니다.
    public partial class GameWindow
    {
        // .example은 인터넷에 없는 주소로 정해져 있습니다. 게임 화면은 Web 폴더를, PC_HOST는 이 프로그램의 함수를 붙여 씁니다.
        private const string GAME_HOST = "tamapoke.example", PC_HOST = "pc.tamapoke.example";

        // 산책 중에는 창을 숨기므로, 숨겨도 웹 화면의 시간이 느려지지 않게 합니다. 소리는 화면을 누르기 전에도 나게 합니다.
        private const string BROWSER_ARGUMENTS = "--disable-background-timer-throttling --autoplay-policy=no-user-gesture-required";
        private const int MAX_PAGE_RESTARTS = 5; // 10분 안에 이보다 많이 멈추면 포기합니다.
        private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(60);

        private readonly WebSaveStore _store;
        private readonly WebCloud _cloud;
        private readonly WebImages _images = new();
        private NewSprites.State _added = new(); // 지금 웹 화면이 알고 있는 새 포켓몬
        private CoreWebView2Environment? _environment;
        private WebView2? _view;
        private int _storeSeq;     // 웹 화면이 보낸 세이브 쓰기 가운데 마지막으로 받은 번호
        private int _pageRestarts;
        private DateTime _lastRestartUtc;

        // 게임 화면을 띄울 수 없습니다. (WebView2가 고장 난 경우 등)
        public event Action<Exception>? PageFailed;
        public bool IsPageOpen { get; private set; }
        public CoreWebView2? Page => _view?.CoreWebView2;

        // 확인용: 웹 화면 프로그램(브라우저)에 더 넘길 옵션
        public string TestArguments { get; init; } = "";

        private void Run(string script) => _ = RunAsync(script);

        private async Task<string> RunAsync(string script)
        {
            try { return Page != null ? await Page.ExecuteScriptAsync(script) : "null"; }
            catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException) { return "null"; } // 화면이 꺼지는 중
        }

        private async Task StartPageAsync()
        {
            try
            {
                var options = new CoreWebView2EnvironmentOptions($"{BROWSER_ARGUMENTS} {TestArguments}".Trim());
                _environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppPaths.BaseDir, "WebData"), options);
                await OpenPageAsync();

                var view = _view;
                await Task.Delay(OpenLimit);
                if (!IsPageOpen && _view == view) throw new TimeoutException();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"게임 화면 열기 실패: {ex}");
                if (!_isExiting) PageFailed?.Invoke(ex);
            }
        }

        private async Task OpenPageAsync()
        {
            _storeSeq = 0;
            // 첫 화면이 준비될 때까지는 "불러오는 중" 글자가 보이도록 숨겨 둡니다.
            _view = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.FromArgb(0x1F, 0x24, 0x38), Visibility = Visibility.Hidden };
            PageHost.Children.Add(_view);
            await _view.EnsureCoreWebView2Async(_environment);

            var page = _view.CoreWebView2;
            page.Settings.AreDefaultContextMenusEnabled = false;
            page.Settings.AreDevToolsEnabled = false;
            page.Settings.AreBrowserAcceleratorKeysEnabled = false;
            page.Settings.IsStatusBarEnabled = false;
            page.Settings.IsZoomControlEnabled = false;
            page.Settings.IsPinchZoomEnabled = false;
            page.Settings.IsSwipeNavigationEnabled = false;
            page.SetVirtualHostNameToFolderMapping(GAME_HOST, WebFiles.Folder, CoreWebView2HostResourceAccessKind.Allow);

            page.AddWebResourceRequestedFilter($"https://{PC_HOST}/*", CoreWebView2WebResourceContext.All);
            foreach (string address in WebImages.Addresses) page.AddWebResourceRequestedFilter(address + "*", CoreWebView2WebResourceContext.All);
            page.WebResourceRequested += Page_ResourceRequested;
            page.WebMessageReceived += Page_MessageReceived;
            page.NavigationStarting += Page_NavigationStarting;
            page.NewWindowRequested += (_, e) => { e.Handled = true; OpenInBrowser(e.Uri); };
            page.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
            page.ProcessFailed += Page_ProcessFailed;

            await page.AddScriptToExecuteOnDocumentCreatedAsync(
                WebFiles.ReadEmbeddedText("pc.js").Replace("PC_CSS", JsonSerializer.Serialize(WebFiles.ReadEmbeddedText("pc.css"))));
            page.Navigate($"https://{GAME_HOST}/index.html");
        }

        // 웹 서버가 없어서 첫 화면 말고는 주소와 파일이 맞지 않습니다. 다시 불러올 때는 index.html로 열고 원래 주소를 알려 줍니다. (pc.js가 되돌림)
        private void Page_NavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return;
            if (uri.Host == GAME_HOST && Path.HasExtension(uri.AbsolutePath)) return;

            e.Cancel = true;
            if (uri.Host == GAME_HOST) Dispatcher.BeginInvoke(() => Page?.Navigate($"https://{GAME_HOST}/index.html?r={Uri.EscapeDataString(uri.PathAndQuery)}"));
            else OpenInBrowser(e.Uri);
        }

        private static void OpenInBrowser(string address)
        {
            if (!address.StartsWith("https://", StringComparison.Ordinal) && !address.StartsWith("http://", StringComparison.Ordinal)) return;
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Exception ex) { Console.WriteLine($"브라우저 열기 실패: {ex.Message}"); }
        }

        // 웹 화면을 그리던 프로그램이 꺼졌으면 다시 엽니다. 세이브는 PC 파일에 있어서 그대로 이어집니다.
        private void Page_ProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
        {
            var kind = e.ProcessFailedKind;
            if (_isExiting || kind is not (CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited)) return;

            Dispatcher.BeginInvoke(() =>
            {
                StopWalk();
                if (!CanRestartPage(kind.ToString())) return;
                if (kind == CoreWebView2ProcessFailedKind.RenderProcessExited)
                {
                    Page?.Navigate($"https://{GAME_HOST}/index.html");
                    return;
                }
                if (_view != null)
                {
                    PageHost.Children.Remove(_view);
                    _view.Dispose();
                    _view = null;
                }
                IsPageOpen = false;
                SetShape(GameShape.Round);
                _ = StartPageAsync();
            });
        }

        // 계속 멈추기만 하면 끝없이 다시 열지 않고 알립니다.
        private bool CanRestartPage(string reason)
        {
            if (DateTime.UtcNow - _lastRestartUtc > TimeSpan.FromMinutes(10)) _pageRestarts = 0;
            _lastRestartUtc = DateTime.UtcNow;
            if (++_pageRestarts <= MAX_PAGE_RESTARTS) return true;
            PageFailed?.Invoke(new InvalidOperationException(reason));
            return false;
        }

        // ==========================================
        // 웹 화면이 보내는 요청: 세이브 읽기, 로그인과 서버, 포켓몬 그림과 글꼴
        // ==========================================
        private async void Page_ResourceRequested(object? sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            using var deferral = e.GetDeferral();
            int status = 200;
            string type = "application/json";
            byte[] body;
            try
            {
                var uri = new Uri(e.Request.Uri);
                if (uri.Host == PC_HOST && uri.AbsolutePath == "/icons.ttf") (type, body) = ("font/ttf", WebFiles.ReadEmbedded("icons.ttf"));
                else if (uri.Host == PC_HOST && uri.AbsolutePath.StartsWith("/data/", StringComparison.Ordinal)) body = ReadList(Path.GetFileName(uri.AbsolutePath));
                else if (uri.Host == PC_HOST)
                {
                    string text = "";
                    if (e.Request.Content is { } content)
                    {
                        using var reader = new StreamReader(content, Encoding.UTF8);
                        text = reader.ReadToEnd();
                    }
                    string answer = uri.AbsolutePath == "/store" ? await ReadStoreAsync(uri.Query) : await _cloud.AnswerAsync(uri.AbsolutePath["/cloud/".Length..], text);
                    body = Encoding.UTF8.GetBytes(answer);
                }
                else (status, type, body) = await _images.GetAsync(uri, e.Request.Headers.Contains("User-Agent") ? e.Request.Headers.GetHeader("User-Agent") : "");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"웹 화면 요청 처리 실패 ({e.Request.Uri}): {ex.Message}");
                (status, type, body) = (500, "text/plain", Array.Empty<byte>());
            }
            if (_environment != null)
                e.Response = _environment.CreateWebResourceResponse(new MemoryStream(body), status, status == 200 ? "OK" : "Error", $"Content-Type: {type}\r\nAccess-Control-Allow-Origin: *\r\nCache-Control: no-store");
        }

        // 포켓몬 목록과 모습 목록. 새로 받아 둔 포켓몬까지 더해서 알려 줍니다.
        // 웹 화면은 포켓몬 목록을 먼저 읽으므로, 그 사이에 새 그림을 받아도 두 목록이 어긋나지 않게 그때의 것으로 답합니다.
        private byte[] ReadList(string name)
        {
            if (name == "pokemon.json") _images.Added = _added = NewSprites.ReadAdded();
            return NewSprites.ReadList(name, _added);
        }

        // 다시 불러오기 직전에 보낸 쓰기를 놓치지 않도록, 웹 화면이 보낸 마지막 번호까지 받은 뒤에 읽어 줍니다.
        private async Task<string> ReadStoreAsync(string query)
        {
            int.TryParse(query.Split("seq=").Last(), out int seq);
            for (int i = 0; i < 200 && _storeSeq < seq; i++) await Task.Delay(10);
            _storeSeq = seq;
            return _store.ToJson();
        }

        // ==========================================
        // 웹 화면(pc.js)이 보내는 알림: "종류:내용"
        // ==========================================
        private void Page_MessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (!e.Source.StartsWith($"https://{GAME_HOST}/", StringComparison.Ordinal)) return;
            string message = e.TryGetWebMessageAsString();
            int colon = message.IndexOf(':');
            string kind = message[..colon], text = message[(colon + 1)..];

            if (kind == "store")
            {
                var change = JsonNode.Parse(text)!;
                _store.Set(change[1]!.GetValue<string>(), change[2]?.GetValue<string>());
                _storeSeq = change[0]!.GetValue<int>();
                return;
            }
            // 웹 화면의 이벤트를 처리하는 도중에 다른 창을 띄우면 웹 화면이 멈추므로, 처리가 끝난 뒤에 합니다.
            Dispatcher.BeginInvoke(() => OnPageMessage(kind, text));
        }

        private void OnPageMessage(string kind, string text)
        {
            if (_isExiting && kind != "left") return;
            switch (kind)
            {
                case "shape":
                    if (Enum.TryParse(text, true, out GameShape shape)) ShowShape(shape);
                    break;
                case "move":
                    var by = text.Split(',').Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    MoveBy(by[0], by[1]);
                    break;
                case "mute":
                    Frame.ShowMuted(text == "on");
                    break;
                case "key":
                    OnShortcut(text);
                    break;
                case "menu":
                    Menu.SetRows(JsonSerializer.Deserialize<List<MenuRow>>(text, JsonSerializerOptions.Web)!);
                    break;
                case "icon":
                    var icon = JsonNode.Parse(text)!;
                    Menu.SetIcon(icon[0]!.GetValue<string>(), Convert.FromBase64String(icon[1]!.GetValue<string>()));
                    break;
                case "found":
                    OnWalkItemFound(text);
                    break;
                case "notify":
                    var note = JsonNode.Parse(text)!;
                    string title = note[0]!.GetValue<string>(), message = note[1]!.GetValue<string>();
                    if (message.Length == 0) (title, message) = (Loc.T("app.name"), title); // 제목뿐인 알림
                    // 화면을 보고 있을 때는 바로 보이므로 알리지 않습니다. (웹판과 같음)
                    if (!IsVisible || WindowState == WindowState.Minimized) ShowBalloon(title, message);
                    break;
                case "export":
                    ExportSave(text);
                    break;
                case "left":
                    _uploaded?.TrySetResult();
                    break;
                case "reload": // 새로 받은 포켓몬이 나오도록 다시 엽니다. 메뉴를 펴 두었으면 접은 뒤에 pc.js가 다시 보냅니다.
                    if (!Menu.IsVisible) Page?.Navigate($"https://{GAME_HOST}/index.html?quiet=1");
                    break;
                case "store-failed": // 세이브를 읽지 못해서 게임을 시작하지 않았습니다.
                    if (CanRestartPage(kind)) Page?.Navigate($"https://{GAME_HOST}/index.html");
                    break;
            }
        }

        private void ShowShape(GameShape shape)
        {
            // 포켓몬 이미지를 아직 받지 않았으면 바탕화면에 띄울 그림이 없으므로, 웹판의 산책 들판을 창 안에 보여 줍니다.
            bool isDesktopWalk = shape == GameShape.Walk && StartWalk();
            if (!isDesktopWalk) StopWalk();
            if (shape == GameShape.Walk && !isDesktopWalk) shape = GameShape.Wide;
            if (shape != Shape) SetShape(shape); // 화면만 다시 열었으면 창은 그대로 둡니다. (최소화해 두었을 수 있음)

            if (!IsPageOpen)
            {
                IsPageOpen = true;
                _view!.Visibility = Visibility.Visible;
                if (IsActive || Frame.IsActive) _view.Focus(); // 여는 동안 다른 프로그램으로 갔으면 초점을 빼앗지 않습니다.
                StartBackgroundWork();
            }
            if (Shape == GameShape.Walk) return;
            _view!.UpdateWindowPos(); // 숨어 있는 동안 창 크기가 바뀌면 웹 화면은 예전 크기로 남아 있어서, 직접 맞춥니다.
            Run("pcReady()");
        }

        private void ExportSave(string json)
        {
            var file = JsonNode.Parse(json)!;
            var dialog = new Microsoft.Win32.SaveFileDialog { FileName = file[0]!.GetValue<string>(), Filter = "JSON|*.json", DefaultExt = ".json" };
            if (dialog.ShowDialog(this) != true) return;
            try { File.WriteAllText(dialog.FileName, file[1]!.GetValue<string>()); }
            catch (Exception ex) { System.Windows.MessageBox.Show(this, ex.Message, Loc.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}
