using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using TamaPoke.Models;

namespace TamaPoke.Utils.Cloud
{
    public enum CloudStatus { NotConfigured, SignedOut, SigningIn, Syncing, Saved, Offline, Conflict, NeedsSignIn }

    // 구글 계정 클라우드 세이브 (웹판과 같은 saves/{uid}). 인터넷 없이 키우다가 연결되면 맞춥니다.
    // 판단 규칙은 웹판 CloudSave와 같습니다.
    // - 서버가 마지막으로 맞춘 그대로면: 이 PC 세이브를 올립니다.
    // - 서버가 바뀌었고 이 PC는 그대로면: 서버 세이브를 받습니다. (세이브를 바꾸고 다시 시작)
    // - 둘 다 바뀌었으면: 어느 쪽을 쓸지 묻습니다.
    public sealed class CloudSync
    {
        private const double UPLOAD_INTERVAL_MINUTES = 5;
        private static readonly string StatePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cloud.json");

        // cloud.json에 남기는 값
        private sealed class State
        {
            public string? Uid { get; set; }
            public string? Email { get; set; }
            public string? RefreshToken { get; set; } // DPAPI(현재 Windows 사용자)로 암호화한 Base64
            public int Version { get; set; }           // 마지막으로 맞춘 서버 버전 (0이면 이 PC에서 아직 맞춘 적 없음)
            public string? UpdateTime { get; set; }    // 그때 서버 문서의 updateTime (쓰기 조건)
            public string? ServerJson { get; set; }    // 그때 서버 세이브 (웹 전용 값을 지키는 바탕)
            public string? Baseline { get; set; }      // 그때 이 PC 세이브를 웹 형식으로 바꾼 것 (바뀌었는지 비교)
            public bool NeedsBaseline { get; set; }    // 서버 세이브로 바꾸고 다시 시작한 직후
            public DateTime? LastSyncUtc { get; set; }
        }

        public static CloudSync? Instance { get; private set; }

        private readonly Func<string> _currentPcJson;   // 지금 PC 세이브 JSON (UI 스레드에서 부름)
        private readonly Action _restart;                // 프로그램을 다시 시작 (세이브 파일은 바꾼 뒤)
        private readonly System.Windows.Threading.DispatcherTimer _timer;
        private State _state;
        private FirebaseSession? _session;
        private string? _startupPcJson; // 시작할 때 읽은 save.json (불러오기 처리 전)
        private bool _isBusy;
        private bool _isConflictPostponed;

        public CloudStatus Status { get; private set; }
        public string? LastError { get; private set; }
        public string? Email => _state.Email;
        public bool IsSignedIn => _state.Uid != null && _state.RefreshToken != null;
        public DateTime? LastSyncLocal => _state.LastSyncUtc?.ToLocalTime();
        public event Action? Changed;

        public CloudSync(string? startupPcJson, Func<string> currentPcJson, Action restart)
        {
            _startupPcJson = startupPcJson;
            _currentPcJson = currentPcJson;
            _restart = restart;
            _state = LoadState();
            Status = !CloudApi.IsConfigured ? CloudStatus.NotConfigured : IsSignedIn ? CloudStatus.Offline : CloudStatus.SignedOut;
            Instance = this;

            _timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(UPLOAD_INTERVAL_MINUTES) };
            _timer.Tick += async (s, e) => await SyncAsync(interactive: false);
            _timer.Start();

            // 인터넷이 다시 연결되면 바로 맞춥니다.
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += (s, e) =>
            {
                if (!e.IsAvailable) return;
                System.Windows.Application.Current?.Dispatcher.BeginInvoke(async () =>
                {
                    await Task.Delay(3000);
                    await SyncAsync(interactive: false);
                });
            };
        }

        // ===== 로그인 / 로그아웃 =====
        public async Task SignInAsync()
        {
            if (!CloudApi.IsConfigured || _isBusy) return;
            _isBusy = true;
            SetStatus(CloudStatus.SigningIn);
            try
            {
                // 브라우저에서 로그인하지 않고 닫으면 응답이 오지 않으므로 시간을 제한합니다.
                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
                var session = await CloudApi.SignInAsync(cts.Token);

                // 다른 계정으로 바꿔 로그인하면 이전 계정과 맞춘 기록은 버립니다.
                if (session.Uid != _state.Uid) _state = new State();
                _state.Uid = session.Uid;
                _state.Email = session.Email;
                _state.RefreshToken = Protect(session.RefreshToken);
                _session = session;
                SaveState();
            }
            catch (Exception ex)
            {
                Fail(ex, IsSignedIn ? CloudStatus.Offline : CloudStatus.SignedOut);
                return;
            }
            finally
            {
                _isBusy = false;
            }
            _isConflictPostponed = false;
            await SyncAsync(interactive: true);
        }

        public void SignOut()
        {
            _session = null;
            _state = new State();
            SaveState();
            _isConflictPostponed = false;
            LastError = null;
            SetStatus(CloudStatus.SignedOut);
        }

        // ===== 동기화 =====
        // interactive: 사용자가 누른 경우 (미뤄 둔 충돌도 다시 묻습니다)
        public async Task SyncAsync(bool interactive)
        {
            if (!IsSignedIn || _isBusy) return;
            if (_isConflictPostponed && !interactive) return;
            _isBusy = true;
            _isConflictPostponed = false;
            SetStatus(CloudStatus.Syncing);
            try
            {
                // 저장하는 사이에 다른 기기가 먼저 저장했으면 한 번 더 맞춥니다.
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (await SyncOnceAsync()) return;
                }
                SetStatus(CloudStatus.Offline);
            }
            catch (Exception ex)
            {
                Fail(ex, CloudStatus.Offline);
            }
            finally
            {
                _isBusy = false;
            }
        }

        // 끝났으면 true, 쓰는 사이에 서버가 바뀌어서 다시 해야 하면 false
        private async Task<bool> SyncOnceAsync()
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            var session = await EnsureSessionAsync(cts.Token);
            var remote = await CloudApi.LoadAsync(session, cts.Token);

            string pcNow = _currentPcJson();
            // 시작 직후에는 불러오기 처리(날짜, 연속 출석 등) 전의 파일로 "이 PC에서 바뀌었는지"를 봅니다.
            string pcForCheck = _startupPcJson ?? pcNow;
            _startupPcJson = null;

            if (_state.NeedsBaseline && _state.ServerJson != null)
            {
                // 서버 세이브로 바꾸고 다시 시작한 직후: 지금 상태가 서버와 맞춘 상태입니다.
                _state.Baseline = WebSaveConverter.ToWeb(pcNow, _state.ServerJson);
                _state.NeedsBaseline = false;
                pcForCheck = pcNow;
                SaveState();
            }

            string localWeb = WebSaveConverter.ToWeb(pcForCheck, _state.ServerJson ?? remote?.Data);
            bool localChanged = _state.Baseline == null || localWeb != _state.Baseline;

            // 서버에 세이브가 없으면 이 PC 세이브를 올립니다.
            if (remote == null) return await UploadAsync(session, pcNow, null, cts.Token);

            // 이 PC에서 이 계정과 처음 맞춥니다.
            if (_state.Version == 0 || _state.Baseline == null)
            {
                if (localWeb == remote.Data)
                {
                    // 이미 같은 세이브: 다시 시작하지 않고 맞춘 것으로 기록만 합니다.
                    _state.Version = remote.Version;
                    _state.UpdateTime = remote.UpdateTime;
                    _state.ServerJson = remote.Data;
                    _state.Baseline = localWeb;
                    MarkSynced();
                    return true;
                }
                if (WebSaveConverter.HasNoProgress(localWeb)) return ApplyRemote(remote, pcNow);
                return await ResolveConflictAsync(session, remote, pcNow, cts.Token);
            }

            // 서버가 그대로면 이 PC가 같거나 더 최신입니다.
            if (remote.Version == _state.Version)
            {
                if (WebSaveConverter.ToWeb(pcNow, remote.Data) == _state.Baseline)
                {
                    MarkSynced();
                    return true;
                }
                return await UploadAsync(session, pcNow, remote, cts.Token);
            }

            // 다른 기기가 저장했고 이 PC에서 달라진 게 없으면 서버 세이브를 받습니다.
            if (!localChanged) return ApplyRemote(remote, pcNow);

            return await ResolveConflictAsync(session, remote, pcNow, cts.Token);
        }

        private async Task<bool> UploadAsync(FirebaseSession session, string pcJson, ServerSave? remote, CancellationToken ct)
        {
            // 서버 세이브를 바탕으로 깔아 웹에만 있는 값(생존 모드, 대전 기록 등)을 지킵니다.
            string webJson = WebSaveConverter.ToWeb(pcJson, remote?.Data ?? _state.ServerJson);
            int nextVersion = (remote?.Version ?? 0) + 1;
            string? updateTime = await CloudApi.SaveAsync(session, webJson, nextVersion, remote?.UpdateTime, ct);
            if (updateTime == null) return false;

            _state.Version = nextVersion;
            _state.UpdateTime = updateTime;
            _state.ServerJson = webJson;
            _state.Baseline = webJson;
            MarkSynced();
            return true;
        }

        private bool ApplyRemote(ServerSave remote, string pcNow)
        {
            string pcJson = WebSaveConverter.ToPc(remote.Data, pcNow);
            System.Windows.MessageBox.Show(Loc.T("cloud.apply.message"), Loc.T("cloud.title"), MessageBoxButton.OK, MessageBoxImage.Information);

            // 세이브 파일을 바꾼 뒤에만 "서버와 맞췄다"고 기록합니다. (실패했는데 기록하면 나중에 이 PC 세이브로 서버를 덮어씀)
            try
            {
                PokemonState.ReplaceSaveFile(pcJson);
            }
            catch (Exception ex)
            {
                PokemonState.IsSavingSuspended = false;
                System.Windows.MessageBox.Show(Loc.F("cloud.apply.error", ex.Message), Loc.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                Fail(ex, CloudStatus.Offline);
                _isConflictPostponed = true;
                return true;
            }

            _state.Version = remote.Version;
            _state.UpdateTime = remote.UpdateTime;
            _state.ServerJson = remote.Data;
            _state.Baseline = null;
            _state.NeedsBaseline = true;
            _state.LastSyncUtc = DateTime.UtcNow;
            SaveState();
            _restart();
            return true;
        }

        private async Task<bool> ResolveConflictAsync(FirebaseSession session, ServerSave remote, string pcNow, CancellationToken ct)
        {
            SetStatus(CloudStatus.Conflict);
            string message = Loc.F("cloud.conflict.message",
                Describe(WebSaveConverter.ToWeb(pcNow, remote.Data)),
                Describe(remote.Data),
                remote.SavedAtUtc?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "-");
            var choice = System.Windows.MessageBox.Show(message, Loc.T("cloud.title"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);

            if (choice == MessageBoxResult.Yes)
            {
                // 이 PC 세이브로 서버를 덮어씁니다. 고르는 사이에 서버가 또 바뀌었으면 다시 맞춥니다.
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                return await UploadAsync(await EnsureSessionAsync(cts.Token), _currentPcJson(), remote, cts.Token);
            }
            if (choice == MessageBoxResult.No) return ApplyRemote(remote, _currentPcJson());

            // 나중에: 자동으로는 다시 묻지 않고, 설정 창의 "지금 동기화"로 다시 고릅니다.
            _isConflictPostponed = true;
            SetStatus(CloudStatus.Conflict);
            return true;
        }

        // 종료할 때: 서버가 마지막으로 맞춘 그대로일 때만 조용히 올립니다. (묻는 창은 띄우지 않음)
        public async Task UploadOnExitAsync(string pcJson, TimeSpan timeout)
        {
            if (!IsSignedIn || _isBusy || _isConflictPostponed || _state.Version == 0 || _state.NeedsBaseline) return;
            _isBusy = true;
            try
            {
                using var cts = new CancellationTokenSource(timeout);
                var session = await EnsureSessionAsync(cts.Token);
                var remote = await CloudApi.LoadAsync(session, cts.Token);
                if (remote == null || remote.Version != _state.Version) return;
                if (WebSaveConverter.ToWeb(pcJson, remote.Data) == _state.Baseline) return;
                await UploadAsync(session, pcJson, remote, cts.Token);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"종료 중 클라우드 저장 실패: {ex.Message}");
            }
            finally
            {
                _isBusy = false;
            }
        }

        // ===== 내부 =====
        private async Task<FirebaseSession> EnsureSessionAsync(CancellationToken ct)
        {
            if (_session != null && _session.ExpiresUtc > DateTime.UtcNow) return _session;
            string refresh = Unprotect(_state.RefreshToken) ?? throw new CloudAuthException("no-token");
            var session = await CloudApi.RefreshAsync(refresh, _state.Email ?? "", ct);
            if (session.Uid != _state.Uid) throw new CloudAuthException("uid-mismatch");
            _session = session;
            if (session.RefreshToken != refresh)
            {
                _state.RefreshToken = Protect(session.RefreshToken);
                SaveState();
            }
            return session;
        }

        private void MarkSynced()
        {
            _state.LastSyncUtc = DateTime.UtcNow;
            SaveState();
            LastError = null;
            SetStatus(CloudStatus.Saved);
        }

        private void Fail(Exception ex, CloudStatus fallback)
        {
            Console.WriteLine($"클라우드 세이브: {ex.Message}");
            if (ex is CloudAuthException)
            {
                // 저장해 둔 로그인이 무효입니다. 맞춘 기록은 두고 다시 로그인만 하게 합니다.
                LastError = Loc.T("cloud.error.auth");
                if (IsSignedIn)
                {
                    _session = null;
                    SetStatus(CloudStatus.NeedsSignIn);
                    return;
                }
            }
            else if (ex is OperationCanceledException) LastError = Loc.T("cloud.error.cancelled");
            else if (ex is HttpRequestException) LastError = Loc.T("cloud.error.network");
            else LastError = ex.Message;
            SetStatus(fallback);
        }

        private void SetStatus(CloudStatus status)
        {
            Status = status;
            Changed?.Invoke();
        }

        // "피카츄 Lv.12, 파티 3마리" (알이면 "알")
        private static string Describe(string webJson)
        {
            var (species, level, party) = WebSaveConverter.Summarize(webJson);
            string name = species > 0 ? $"{PokemonDex.GetName(species)} Lv.{level}" : Loc.T("cloud.egg");
            return Loc.F("cloud.summary", name, party);
        }

        private static State LoadState()
        {
            try
            {
                if (File.Exists(StatePath)) return JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath)) ?? new State();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"cloud.json 읽기 실패: {ex.Message}");
            }
            return new State();
        }

        private void SaveState()
        {
            try
            {
                string temp = StatePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(_state));
                File.Move(temp, StatePath, true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"cloud.json 저장 실패: {ex.Message}");
            }
        }

        // 로그인 토큰은 이 Windows 사용자만 풀 수 있게 암호화합니다. (폴더째 다른 PC로 옮기면 다시 로그인)
        private static string Protect(string text) =>
            Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser));

        private static string? Unprotect(string? protectedText)
        {
            if (string.IsNullOrEmpty(protectedText)) return null;
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protectedText), null, DataProtectionScope.CurrentUser)); }
            catch (Exception ex) when (ex is CryptographicException or FormatException) { return null; }
        }
    }
}
