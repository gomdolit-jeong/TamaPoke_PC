using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TamaPoke.Utils.Cloud
{
    // cloud.json: 이 PC의 구글 로그인과, 서버와 마지막으로 맞춘 기록. 웹 화면(WebCloud)과 예전 WPF 화면(CloudSync)이 함께 씁니다.
    public sealed class CloudAccount
    {
        private static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cloud.json");

        // cloud.json에 남기는 값. 맞춘 기록(Version 이하)은 예전 WPF 화면이 씁니다. (웹 화면의 기록은 web-save.json에 있음)
        public sealed class State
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

        private readonly SemaphoreSlim _refreshing = new(1, 1);
        private FirebaseSession? _session;

        public State Data { get; private set; } = Load();
        public bool IsSignedIn => Data.Uid != null && Data.RefreshToken != null;

        public void SignIn(FirebaseSession session)
        {
            // 다른 계정으로 바꿔 로그인하면 이전 계정과 맞춘 기록은 버립니다.
            if (session.Uid != Data.Uid) Data = new State();
            Data.Uid = session.Uid;
            Data.Email = session.Email;
            Data.RefreshToken = Protect(session.RefreshToken);
            _session = session;
            Save();
        }

        public void SignOut()
        {
            _session = null;
            Data = new State();
            Save();
        }

        // 서버가 로그인을 거부했을 때. 로그인 기록은 두고 다음에 토큰을 새로 받게 합니다.
        public void ForgetSession() => _session = null;

        // 저장해 둔 로그인으로 서버에 접속할 준비를 합니다. 로그인이 무효면 CloudAuthException
        public async Task<FirebaseSession> EnsureSessionAsync(CancellationToken ct)
        {
            await _refreshing.WaitAsync(ct);
            try
            {
                if (_session != null && _session.ExpiresUtc > DateTime.UtcNow) return _session;
                string refresh = Unprotect(Data.RefreshToken) ?? throw new CloudAuthException("no-token");
                var session = await CloudApi.RefreshAsync(refresh, Data.Email ?? "", ct);
                if (session.Uid != Data.Uid) throw new CloudAuthException("uid-mismatch");
                _session = session;
                if (session.RefreshToken != refresh)
                {
                    Data.RefreshToken = Protect(session.RefreshToken);
                    Save();
                }
                return session;
            }
            finally
            {
                _refreshing.Release();
            }
        }

        private static State Load()
        {
            try
            {
                if (File.Exists(FilePath)) return JsonSerializer.Deserialize<State>(File.ReadAllText(FilePath)) ?? new State();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"cloud.json 읽기 실패: {ex.Message}");
            }
            return new State();
        }

        public void Save()
        {
            try
            {
                string temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(Data));
                File.Move(temp, FilePath, true);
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
