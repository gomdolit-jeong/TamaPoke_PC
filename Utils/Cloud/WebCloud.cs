using System.Net.NetworkInformation;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TamaPoke.Utils.Cloud
{
    // 웹 화면의 로그인과 서버 요청을 PC가 대신 합니다. 구글이 앱 안의 웹 화면 로그인을 막기 때문입니다.
    // Views/Web/cloud.js가 부르고, 함수 이름과 돌려주는 값은 웹판 js/cloud.js와 같습니다. 어느 세이브를 쓸지는 웹 화면(CloudSave)이 정합니다.
    public sealed class WebCloud
    {
        private const int REQUEST_SECONDS = 20, LOAD_SECONDS = 10; // 불러오기는 켤 때마다 기다리므로 더 짧게
        private const int MAX_GENE = 31; // 서버가 받는 가장 큰 유전자 값 (웹판 ArenaRules.MAX_GENE)
        private static readonly TimeSpan SignInLimit = TimeSpan.FromMinutes(5);
        private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private readonly CloudAccount _account;
        private ServerSave? _known;               // 마지막으로 읽거나 저장한 서버 세이브 (버전과 updateTime만 씀)
        private CancellationTokenSource? _signIn; // 브라우저에서 로그인하기를 기다리는 중
        private bool _isExpiredShown;
        private int _saving;

        public WebCloud(CloudAccount account) => _account = account;

        public bool IsSignedIn => _account.IsSignedIn;
        public string? Uid => IsSignedIn ? _account.Data.Uid : null;
        public bool IsSaving => _saving > 0;

        // 저장해 둔 로그인을 더 쓸 수 없습니다. (다시 로그인할 때까지 한 번만)
        public event Action? SignInExpired;

        // 답: {"value": 값} 또는 {"error": "까닭"}
        public async Task<string> AnswerAsync(string name, string argsJson)
        {
            try
            {
                var args = JsonNode.Parse(argsJson)!.AsArray();
                string Text(int i) => args[i]!.GetValue<string>();
                int Number(int i) => args[i]!.GetValue<int>();

                JsonNode? value = name switch
                {
                    "init" => Uid ?? (CloudApi.IsConfigured ? null : throw new InvalidOperationException("not-configured")),
                    "signIn" => await SignInAsync(),
                    "signOut" => SignOut(),
                    "load" => await LoadAsync(),
                    "save" => await SaveAsync(Text(0), Number(1)),
                    "rankLoad" => await RankLoadAsync(Text(0), Text(1), Number(2)),
                    "rankTop" => new JsonObject { ["top"] = await CloudApi.RankListAsync(Text(0), Text(1), Number(2), Limit()) }.ToJsonString(JsonOptions),
                    "rankMine" => await RankMineAsync(Text(0), args[1]!.AsArray().Select(s => s!.GetValue<string>())),
                    "rankSave" => await RankSaveAsync(Text(0), Text(1), JsonNode.Parse(Text(2))!.AsObject(), args[3]!.GetValue<bool>()),
                    _ => throw new ArgumentException($"모르는 함수: {name}"),
                };
                return new JsonObject { ["value"] = value }.ToJsonString(JsonOptions);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"서버 요청 실패 ({name}): {ex.Message}");
                return new JsonObject { ["error"] = ex is OperationCanceledException ? "timeout" : ex.Message }.ToJsonString(JsonOptions);
            }
        }

        // 요청 하나에 주는 시간. 인터넷이 아예 없으면 기다리지 않고 바로 실패합니다.
        private static CancellationToken Limit(int seconds = REQUEST_SECONDS)
        {
            if (!NetworkInterface.GetIsNetworkAvailable()) throw new InvalidOperationException("offline");
            return new CancellationTokenSource(TimeSpan.FromSeconds(seconds)).Token;
        }

        // ==========================================
        // 로그인
        // ==========================================
        // 기본 브라우저에서 구글 로그인을 마칠 때까지 기다립니다. 그사이 로그인 버튼을 또 누르면 앞의 것은 그만두고 null
        public async Task<string?> SignInAsync()
        {
            _signIn?.Cancel();
            using var limit = _signIn = new CancellationTokenSource(SignInLimit);
            try
            {
                var session = await CloudApi.SignInAsync(limit.Token);
                _account.SignIn(session);
                _known = null;
                _isExpiredShown = false;
                return Uid;
            }
            catch (OperationCanceledException) when (_signIn != limit) { return null; }
            finally
            {
                if (_signIn == limit) _signIn = null;
            }
        }

        private JsonNode? SignOut()
        {
            _account.SignOut();
            _known = null;
            return null;
        }

        // 로그인한 상태로 서버에 요청합니다. 서버가 로그인을 거부하면 토큰을 새로 받아서 한 번 더 해 봅니다.
        private async Task<T> WithSessionAsync<T>(Func<FirebaseSession, CancellationToken, Task<T>> request, int seconds = REQUEST_SECONDS)
        {
            var ct = Limit(seconds);
            for (bool isRetry = false; ; isRetry = true)
            {
                FirebaseSession session;
                try { session = await _account.EnsureSessionAsync(ct); }
                catch (CloudAuthException)
                {
                    if (!_isExpiredShown) SignInExpired?.Invoke();
                    _isExpiredShown = true;
                    throw;
                }

                try { return await request(session, ct); }
                catch (CloudAuthException) when (!isRetry) { _account.ForgetSession(); }
            }
        }

        // ==========================================
        // 세이브
        // ==========================================
        // "버전\n세이브". 서버에 세이브가 없으면 빈 글자
        private async Task<string> LoadAsync()
        {
            _known = await WithSessionAsync(CloudApi.LoadAsync, LOAD_SECONDS);
            return _known != null ? $"{_known.Version}\n{_known.Data}" : "";
        }

        // 서버가 expected 버전 그대로일 때만 저장하고 새 버전을 돌려줍니다. 다른 기기가 먼저 저장했으면 저장하지 않고 음수(-서버 버전)
        private async Task<int> SaveAsync(string save, int expected)
        {
            _saving++;
            try
            {
                return await WithSessionAsync(async (session, ct) =>
                {
                    // 마지막으로 본 서버 세이브가 expected면 다시 읽지 않고 바로 저장해 봅니다. (그사이 바뀌었으면 서버가 거절함)
                    bool isFresh = _known?.Version != expected;
                    if (isFresh) _known = await CloudApi.LoadAsync(session, ct);
                    while (true)
                    {
                        int current = _known?.Version ?? 0;
                        if (current != expected) return -current;
                        string? updateTime = await CloudApi.SaveAsync(session, save, expected + 1, _known?.UpdateTime, ct);
                        if (updateTime != null)
                        {
                            _known = new ServerSave("", expected + 1, updateTime, null);
                            return expected + 1;
                        }
                        _known = await CloudApi.LoadAsync(session, ct);
                        if (isFresh && (_known?.Version ?? 0) == expected) throw new InvalidOperationException("save-conflict"); // 계속 엇갈리면 다음 차례에
                        isFresh = true;
                    }
                });
            }
            finally { _saving--; }
        }

        // ==========================================
        // 순위표 (값은 JSON 글자로 돌려줍니다)
        // ==========================================
        private string RequireUid() => Uid ?? throw new InvalidOperationException("signed-out");

        private async Task<string> RankLoadAsync(string name, string season, int limit)
        {
            var ct = Limit();
            var top = CloudApi.RankListAsync(name, season, limit, ct);
            var me = CloudApi.RankGetAsync(name, season, RequireUid(), ct);
            return new JsonObject { ["me"] = await me, ["top"] = await top }.ToJsonString(JsonOptions);
        }

        private async Task<string> RankMineAsync(string name, IEnumerable<string> seasons)
        {
            var ct = Limit();
            string uid = RequireUid();
            var found = await Task.WhenAll(seasons.Select(season => CloudApi.RankGetAsync(name, season, uid, ct)));
            return new JsonArray(found.Where(entry => entry != null).ToArray<JsonNode?>()).ToJsonString(JsonOptions);
        }

        // 성공하면 빈 글자. onlyBetter면 저장된 점수보다 높을 때만 저장합니다.
        private async Task<string> RankSaveAsync(string name, string season, JsonObject entry, bool onlyBetter)
        {
            // 예전 PC판에서 잡은 포켓몬은 유전자가 100이라, 그대로 올리면 서버가 거절해서 대전 창이 열리지 않습니다.
            // 웹판이 남의 기록을 보여 줄 때(ArenaRules.Sanitize)처럼 맞춰서 올리고, 세이브는 그대로 둡니다.
            if (entry["genes"] is JsonArray genes)
                entry["genes"] = new JsonArray(genes.Select(gene => (JsonNode)Math.Clamp(gene!.GetValue<int>(), 0, MAX_GENE)).ToArray());

            string field = CloudApi.RankField(name);
            var old = await CloudApi.RankGetAsync(name, season, RequireUid(), Limit());
            if (onlyBetter && old?[field]?.GetValue<double>() >= entry[field]?.GetValue<double>()) return "";
            // 바뀐 것이 없으면 다시 쓰지 않습니다. 서버는 마지막으로 쓰고 10초가 지나야 대전 결과를 받습니다.
            if (JsonNode.DeepEquals(old, entry)) return "";

            await WithSessionAsync(async (session, ct) =>
            {
                await CloudApi.RankSaveAsync(session, name, season, entry, ct);
                return true;
            });
            return "";
        }
    }
}
