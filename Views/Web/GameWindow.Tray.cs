using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using TamaPoke.Models;
using TamaPoke.Utils;
using TamaPoke.Utils.Web;
using TrayMenuItem = System.Windows.Forms.ToolStripMenuItem;

namespace TamaPoke.Views.Web
{
    // 트레이 아이콘과 알림, 업데이트, 바탕화면 산책, 종료
    public partial class GameWindow
    {
        private const string LANGUAGE_KEY = "tamapoke.language"; // 웹 화면에서 고른 언어
        private const string WALK_HINT_KEY = "pc.walkHint";      // 산책에서 돌아오는 방법을 알려 준 적이 있는지
        private const int UPDATE_CHECK_HOURS = 6;
        private const int SPRITE_CHECK_HOURS = 1; // 하루 한 번만 묻고, 인터넷이 안 됐으면 이만큼 뒤에 다시 합니다.
        private static readonly TimeSpan ExitUploadLimit = TimeSpan.FromSeconds(5);

        // 사용 설명서 (GitHub에서 보면 표와 이미지가 제대로 보이므로 브라우저로 엽니다)
        private const string MANUAL_URL_KO = "https://github.com/gomdolit-jeong/TamaPoke_PC/blob/main/MANUAL.ko.md";
        private const string MANUAL_URL_EN = "https://github.com/gomdolit-jeong/TamaPoke_PC/blob/main/MANUAL.md";

        private readonly System.Windows.Forms.NotifyIcon _tray = new();
        private readonly List<(TrayMenuItem Item, string Key)> _trayItems = new();
        private TrayMenuItem _walkItem = null!, _settingsItem = null!;
        private Action? _balloonClickAction; // 지금 떠 있는 풍선 알림을 눌렀을 때 할 일
        private DispatcherTimer? _updateCheckTimer, _spriteCheckTimer;
        private Task _spriteCheck = Task.CompletedTask;

        private readonly List<RoamingPet> _pets = new();
        public IReadOnlyList<RoamingPet> Pets => _pets;

        private bool _isExiting;
        private TaskCompletionSource? _uploaded; // 끝내기 전에 웹 화면이 서버에 올리기를 마쳤는지

        // ==========================================
        // 언어와 세이브 파일
        // ==========================================
        private void ConnectStore()
        {
            // 언어는 웹 화면에서 바꿉니다. 처음에는 PC 설정의 언어로 시작하고, 바뀌면 트레이와 업데이트 창도 따라갑니다.
            if (_store.Get(LANGUAGE_KEY) == null) _store.Set(LANGUAGE_KEY, Loc.Instance.Language);
            ApplyLanguage();
            _store.Changed += key => { if (key == LANGUAGE_KEY) ApplyLanguage(); };
            _store.SaveFailed += message => ShowBalloon(Loc.T("common.error"), Loc.F("game.save.failed", message));
            _cloud.SignInExpired += () => Dispatcher.BeginInvoke(() =>
                ShowBalloon(Loc.T("game.signIn.expired.title"), Loc.T("game.signIn.expired.message"), () => _ = SignInAgainAsync()));

            // 윈도우를 끌 때는 서버에 올릴 시간이 없으므로 PC 파일만 남깁니다.
            System.Windows.Application.Current.SessionEnding += (_, _) => _store.Save();
        }

        private void ApplyLanguage()
        {
            string? language = _store.Get(LANGUAGE_KEY);
            if (language == null || language == Loc.Instance.Language || !Loc.Supported.Any(s => s.Code == language)) return;
            Loc.Instance.SetLanguage(language);
            var settings = SettingsManager.Current;
            settings.Language = language;
            SettingsManager.Save(settings);
        }

        // 구글 로그인이 만료되었을 때 알림을 눌러 다시 로그인합니다.
        private async Task SignInAgainAsync()
        {
            try
            {
                if (await _cloud.SignInAsync() is { } uid) Run($"pcSignedIn({JsonSerializer.Serialize(uid)})");
            }
            catch (Exception ex) { Console.WriteLine($"다시 로그인 실패: {ex.Message}"); }
        }

        // ==========================================
        // 트레이
        // ==========================================
        private void SetupTray()
        {
            string iconPath = Path.Combine(AppPaths.ResourceFolder, "monsterball.ico");
            if (File.Exists(iconPath)) _tray.Icon = new System.Drawing.Icon(iconPath);
            _tray.DoubleClick += (_, _) => BringBack();
            _tray.BalloonTipClicked += (_, _) =>
            {
                var action = _balloonClickAction;
                _balloonClickAction = null;
                action?.Invoke();
            };
            _tray.BalloonTipClosed += (_, _) => _balloonClickAction = null;

            var menu = new System.Windows.Forms.ContextMenuStrip();
            TrayMenuItem Add(string key, Action click, string shortcut = "")
            {
                var item = new TrayMenuItem { ShortcutKeyDisplayString = shortcut };
                item.Click += (_, _) => click();
                menu.Items.Add(item);
                _trayItems.Add((item, key));
                return item;
            }
            // 켜고 끄는 PC 전용 설정 (settings.json)
            void AddOption(string key, Func<GameSettings, bool> get, Action<GameSettings, bool> set)
            {
                TrayMenuItem item = null!;
                item = Add(key, () =>
                {
                    var settings = SettingsManager.Current;
                    set(settings, !get(settings));
                    SettingsManager.Save(settings);
                    item.Checked = get(settings);
                    ApplyWalkSettings();
                });
                item.Checked = get(SettingsManager.Current);
            }

            Add("tray.open", BringBack);
            _walkItem = Add("tray.walk", ToggleWalk, "Ctrl+W");
            AddOption("settings.taskbar", s => s.IsTaskbarMode, (s, on) => s.IsTaskbarMode = on);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            _settingsItem = Add("tray.settings", OpenSettings, "Ctrl+O");
            Add("tray.manual", () => OpenInBrowser(Loc.Instance.IsEnglish ? MANUAL_URL_EN : MANUAL_URL_KO));
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            Add("tray.update", OpenUpdateWindow, "Ctrl+U");
            AddOption("tray.updateNotice", s => s.UseTrayNotifications, (s, on) => s.UseTrayNotifications = on);
            menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            Add("tray.exit", ConfirmAndExit);

            _tray.ContextMenuStrip = menu;
            ApplyTrayTexts();
            Loc.LanguageChanged += ApplyTrayTexts;
        }

        private void ApplyTrayTexts()
        {
            _tray.Text = Loc.T("app.name");
            foreach (var (item, key) in _trayItems) item.Text = Loc.T(key);
        }

        private void ShowBalloon(string title, string message, Action? onClick = null)
        {
            if (!_tray.Visible) return;
            _tray.ShowBalloonTip(onClick != null ? 10000 : 3000, title, message, System.Windows.Forms.ToolTipIcon.Info);
            _balloonClickAction = onClick;
        }

        // 산책 중이면 산책을 끝내고, 아니면 창만 앞으로
        public void BringBack()
        {
            if (Shape == GameShape.Walk)
            {
                ToggleWalk();
                return;
            }
            WindowState = WindowState.Normal;
            Activate();
        }

        // 단축키와 메뉴 (이름은 ShortcutOf와 pc.js가 정함). "fold"는 메뉴를 접기만 합니다.
        private void OnShortcut(string name)
        {
            if (name == "menu")
            {
                ToggleMenu();
                return;
            }
            Menu.Hide();
            if (name == "walk") ToggleWalk();
            else if (name == "settings") OpenSettings();
            else if (name == "update") OpenUpdateWindow();
        }

        // 배틀 중처럼 설정을 열 수 없을 때는 창만 앞으로 옵니다.
        private void OpenSettings()
        {
            BringBack();
            Run("pcSettings()");
        }

        // ==========================================
        // 업데이트
        // ==========================================
        private void OpenUpdateWindow() => ShowUpdateWindow(new UpdateProgressWindow());

        private void ShowUpdateWindow(UpdateProgressWindow window)
        {
            if (IsVisible) window.Owner = this;
            if (TestArea != null) window.Close(); // 확인할 때는 띄우지 않습니다.
            else window.ShowDialog();
            _images.Refresh(); // 새로 받은 포켓몬 이미지를 쓰게
            _ = CheckNewSpritesAsync();
        }

        // 화면이 뜬 뒤에 할 일: 세이브와 리소스 안내, 새 버전 확인
        private void StartBackgroundWork()
        {
            if (_updateCheckTimer != null) return; // 멈춘 화면을 다시 연 경우
            _store.StartAutoSave(); // 화면이 떴으므로 이제부터 세이브를 파일에 남깁니다.
            if (_store.IsMovedFromPcSave) ShowBalloon(Loc.T("game.moved.title"), Loc.T("game.moved.message"));
            Dispatcher.BeginInvoke(ShowStartupWarnings, DispatcherPriority.ApplicationIdle);

            _ = CheckForUpdatesAsync();
            _updateCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(UPDATE_CHECK_HOURS) };
            _updateCheckTimer.Tick += async (_, _) => await CheckForUpdatesAsync();
            _updateCheckTimer.Start();

            _ = CheckNewSpritesAsync();
            _spriteCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(SPRITE_CHECK_HOURS) };
            _spriteCheckTimer.Tick += async (_, _) => await CheckNewSpritesAsync();
            _spriteCheckTimer.Start();
        }

        // 몬스터볼을 이만큼 만지지 않으면 새 포켓몬을 넣으려고 화면을 다시 엽니다. (확인할 때는 줄임)
        public TimeSpan QuietTime { get; init; } = TimeSpan.FromMinutes(5);

        // 웹판에 새로 들어온 포켓몬을 받습니다. (NewSprites) 알림 설정과 상관없이 하고, 따로 알리지 않습니다.
        // 웹 화면은 포켓몬 목록을 열 때 한 번만 읽으므로, 새로 넣을 것이 있으면 조용할 때 다시 열게 합니다. (pc.js)
        private async Task CheckNewSpritesAsync()
        {
            if (!_spriteCheck.IsCompleted) return;
            await (_spriteCheck = NewSprites.CheckAsync());
            if (NewSprites.ReadAdded().Files.Keys.Except(_added.Files.Keys).Any()) Run($"pcNews({(int)QuietTime.TotalMilliseconds})");
        }

        // 새 프로그램 버전(새 버전마다 한 번)을 먼저 보고, 없으면 새 포켓몬 이미지(최대 한 달에 한 번)를 봅니다.
        private async Task CheckForUpdatesAsync()
        {
            if (!SettingsManager.Current.UseTrayNotifications || TestArea != null) return;

            var newVersion = await AppVersionUpdater.CheckForNewVersionToNotifyAsync();
            if (newVersion != null)
            {
                ShowBalloon(Loc.F("notify.app.title", newVersion.Version), Loc.T("notify.app.message"), () => ShowUpdateWindow(new UpdateProgressWindow(false, false, false, true)));
                return;
            }

            if (ResourceCheck.GetSpriteState(out _, out _) != ResourceCheck.SpriteState.Ok) return; // 이미지가 없으면 시작 안내에서 이미 묻습니다.
            if (await SpriteUpdateChecker.CheckForUpdateAsync())
                ShowBalloon(Loc.T("notify.sprite.title"), Loc.T("notify.sprite.message"), () => ShowUpdateWindow(new UpdateProgressWindow(false, false, true)));
        }

        // 세이브 복구/손상과, 없거나 깨진 Data 파일, 포켓몬 이미지를 알립니다.
        private void ShowStartupWarnings()
        {
            if (TestArea != null || _isExiting) return;
            if (_store.Warning is { } warning) System.Windows.MessageBox.Show(this, warning, Loc.T("common.notice"), MessageBoxButton.OK, MessageBoxImage.Warning);

            var broken = ResourceCheck.FindBrokenDataFiles();
            var sprites = ResourceCheck.GetSpriteState(out int present, out int expected);
            if (broken.Count == 0 && sprites == ResourceCheck.SpriteState.Ok) return;

            var lines = new List<string>(broken);
            if (sprites == ResourceCheck.SpriteState.None) lines.Add(Loc.T("resource.sprites.none"));
            else if (sprites == ResourceCheck.SpriteState.Partial) lines.Add(Loc.F("resource.sprites.partial", present, expected));
            string message = Loc.F(broken.Count > 0 ? "resource.missing" : "game.sprites.missing", string.Join("\n", lines.Select(l => "• " + l)));
            if (System.Windows.MessageBox.Show(this, message, Loc.T("common.notice"), MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes) return;

            bool skillBroken = broken.Contains("pokemon_movedb.json") || broken.Contains("pokemon_skills.json");
            ShowUpdateWindow(new UpdateProgressWindow(broken.Contains("pokemon_data.json"), skillBroken, sprites != ResourceCheck.SpriteState.Ok));
        }

        // ==========================================
        // 바탕화면 산책: 산책 시간, 경험치, 아이템 규칙은 숨겨 둔 웹 화면이 맡고, 여기서는 포켓몬 창만 띄웁니다.
        // ==========================================
        private async void ToggleWalk()
        {
            // 배틀이나 미니게임, 진화 중이거나 알 혼자면 나갈 수 없습니다.
            if (await RunAsync("pcWalk()") != "true") ShowBalloon(Loc.T("tray.walk"), Loc.T("walk.cannot"));
        }

        // 바탕화면에 띄울 그림이 없으면 false
        private bool StartWalk()
        {
            if (_pets.Count > 0) return true;
            string? save = _store.Get(WebSaveStore.SaveKey(_cloud.Uid));
            if (save == null || ResourceCheck.GetSpriteState(out _, out _) == ResourceCheck.SpriteState.None) return false;

            var party = WalkParty.Read(save, out var settings);
            for (int i = 0; i < party.Count; i++)
            {
                var pet = new RoamingPet(party[i].Member, i, _pets, settings) { MegaForms = party[i].MegaForms };
                pet.ToggleWalkRequested += ToggleWalk;
                pet.Closed += p => _pets.Remove(p);
                if (TestArea != null) pet.Window.Opacity = 0;
                _pets.Add(pet);
                pet.Show();
            }
            _walkItem.Checked = true;
            _settingsItem.Enabled = false; // 설정은 돌아온 뒤에 바꿉니다.

            if (_store.Get(WALK_HINT_KEY) == null)
            {
                _store.Set(WALK_HINT_KEY, "1");
                ShowBalloon(Loc.T("tray.walk"), Loc.T("game.walk.hint"));
            }
            return true;
        }

        private void StopWalk()
        {
            foreach (var pet in _pets.ToArray()) pet.Close();
            _pets.Clear();
            _walkItem.Checked = false;
            _settingsItem.Enabled = true;
        }

        // 산책 중에 트레이에서 "작업표시줄 위에서만 놀기"를 바꾸면 바로 반영합니다.
        private void ApplyWalkSettings()
        {
            if (_pets.Count == 0 || _store.Get(WebSaveStore.SaveKey(_cloud.Uid)) is not { } save) return;
            WalkParty.Read(save, out var settings);
            foreach (var pet in _pets) pet.ApplySettings(settings);
        }

        // 아이템을 주웠다는 글이 웹 화면에 뜨면, 포켓몬 하나가 풀숲을 뒤적여서 찾아낸 것처럼 보여 줍니다.
        private void OnWalkItemFound(string text)
        {
            if (_pets.Count == 0 || WalkParty.FindItem(text) is not { } item) return;
            // 이미 뒤적이기 대기 중인 포켓몬은 피해서, 연출이 겹쳐 하나가 묻히지 않게 합니다.
            var candidates = _pets.Where(p => p.PendingFoundItem == null).ToList();
            if (candidates.Count == 0) candidates = _pets;
            candidates[Random.Shared.Next(candidates.Count)].PendingFoundItem = item;
        }

        // ==========================================
        // 종료
        // ==========================================
        public async void ConfirmAndExit()
        {
            if (_isExiting) return;
            var result = System.Windows.MessageBox.Show(Loc.T("exit.confirm.message"), Loc.T("exit.confirm.title"), MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes) await ExitAsync();
        }

        // 서버에 올리고 끝냅니다. 인터넷이 느리면 5초까지만 기다리고, 못 올린 세이브는 다음에 켤 때 올라갑니다.
        public async Task ExitAsync()
        {
            if (_isExiting) return;
            _isExiting = true;
            if (_cloud.IsSignedIn && IsPageOpen)
            {
                _uploaded = new TaskCompletionSource();
                Run("pcLeave()");
                Frame.Hide();
                Hide();
                StopWalk();
                await Task.WhenAny(WaitForUploadAsync(), Task.Delay(ExitUploadLimit));
            }
            System.Windows.Application.Current.Shutdown();
        }

        private async Task WaitForUploadAsync()
        {
            await _uploaded!.Task;
            while (_cloud.IsSaving) await Task.Delay(50); // 5분마다 올리는 것이 마침 진행 중이었으면 그것도 기다립니다.
        }

        // 게임 화면을 띄우지 못해서 예전 화면으로 바꿀 때: 묻지 않고 닫습니다.
        public void Abandon()
        {
            _isExiting = true;
            Close();
        }

        // Alt+F4나 작업 표시줄의 창 닫기도 종료할지 묻습니다. (업데이트 뒤 다시 시작할 때는 취소가 무시되고 바로 닫힘)
        private void GameWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isExiting) return;
            e.Cancel = true;
            Dispatcher.BeginInvoke(ConfirmAndExit);
        }

        protected override void OnClosed(EventArgs e)
        {
            _isExiting = true;
            _store.Save();
            StopWalk();
            _tray.Dispose();
            _view?.Dispose();
            Menu.Close();
            base.OnClosed(e);
        }
    }
}
