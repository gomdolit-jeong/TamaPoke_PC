using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TamaPoke.Utils.Cloud
{
    // 로그인 정보가 무효가 되어 다시 로그인해야 하는 경우 (계정 삭제, 토큰 취소, 설정 오류 등)
    public class CloudAuthException(string message) : Exception(message);

    public sealed record FirebaseSession(string Uid, string Email, string IdToken, string RefreshToken, DateTime ExpiresUtc);

    public sealed record ServerSave(string Data, int Version, string UpdateTime, DateTime? SavedAtUtc);

    // 구글 로그인(데스크톱 앱용 루프백 + PKCE), Firebase 인증, Firestore saves/{uid} 읽기/쓰기를 REST로 합니다.
    // 웹판(js/cloud.js)과 같은 Firebase 프로젝트와 문서를 씁니다. 자세한 근거는 docs/research.md
    public static partial class CloudApi
    {
        // 웹판 js/cloud.js와 같은 공개 식별값입니다. 접근은 Firestore 규칙(본인 문서만)으로 막습니다.
        private const string FIREBASE_API_KEY = "AIzaSyBd08Nlr2P9gHR6hCDdxGLLwfSV0J21uKM";
        private const string PROJECT_ID = "tamapoke-b6130";

        // 시험에서는 가짜 서버로 바꿉니다.
        public static HttpClient Http { get; set; } = new() { Timeout = TimeSpan.FromSeconds(20) };

        // 구글 "데스크톱 앱" OAuth 클라이언트. 공개 저장소에 두지 않고 빌드할 때 Assets/cloud_oauth.json을 넣습니다.
        private sealed record OAuthClient(string ClientId, string ClientSecret);
        private static readonly Lazy<OAuthClient?> Client = new(LoadOAuthClient);

        public static bool IsConfigured => Client.Value != null;

        private static OAuthClient? LoadOAuthClient()
        {
            try
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("cloud_oauth.json");
                if (stream == null) return null;
                // 구글 콘솔에서 내려받은 파일({"installed": {...}})을 이름만 바꿔 넣어도 되고, client_id/client_secret만 적어도 됩니다.
                var root = JsonNode.Parse(stream);
                var node = root?["installed"] ?? root;
                string? id = node?["client_id"]?.GetValue<string>(), secret = node?["client_secret"]?.GetValue<string>();
                return string.IsNullOrEmpty(id) || string.IsNullOrEmpty(secret) ? null : new OAuthClient(id, secret);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"로그인 설정 파일을 읽지 못했습니다: {ex.Message}");
                return null;
            }
        }

        // ===== 1. 구글 로그인: 기본 브라우저를 열고, 127.0.0.1로 돌아오는 응답을 받습니다. =====
        public static async Task<FirebaseSession> SignInAsync(CancellationToken ct)
        {
            var client = Client.Value ?? throw new CloudAuthException("not-configured");

            string verifier = Base64Url(RandomNumberGenerator.GetBytes(32));
            string challenge = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
            string state = Base64Url(RandomNumberGenerator.GetBytes(16));

            // HttpListener는 주소 예약(관리자 권한)이 필요할 수 있어서, 루프백 TCP로 직접 받습니다.
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                string redirectUri = $"http://127.0.0.1:{port}/";
                string url = "https://accounts.google.com/o/oauth2/v2/auth"
                    + $"?client_id={Uri.EscapeDataString(client.ClientId)}"
                    + $"&redirect_uri={Uri.EscapeDataString(redirectUri)}"
                    + "&response_type=code&scope=openid%20email%20profile&prompt=select_account"
                    + $"&code_challenge={challenge}&code_challenge_method=S256&state={state}";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });

                string code = await WaitForCodeAsync(listener, state, ct);
                string googleIdToken = await ExchangeCodeAsync(client, code, verifier, redirectUri, ct);
                return await SignInWithGoogleAsync(googleIdToken, ct);
            }
            finally
            {
                listener.Stop();
            }
        }

        // 브라우저가 돌아온 요청에서 code를 꺼냅니다. favicon 같은 다른 요청은 건너뜁니다.
        private static async Task<string> WaitForCodeAsync(TcpListener listener, string state, CancellationToken ct)
        {
            while (true)
            {
                using var tcp = await listener.AcceptTcpClientAsync(ct);
                using var stream = tcp.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, false, 4096, leaveOpen: true);
                string? requestLine = await reader.ReadLineAsync(ct);
                // 요청 줄: GET /?code=...&state=... HTTP/1.1
                string target = requestLine?.Split(' ') is { Length: >= 2 } parts ? parts[1] : "";
                var query = ParseQuery(target.Contains('?') ? target[(target.IndexOf('?') + 1)..] : "");

                bool isCallback = query.ContainsKey("code") || query.ContainsKey("error");
                await WriteResponseAsync(stream, isCallback ? Loc.T("cloud.browser.done") : "", ct);
                if (!isCallback) continue;

                if (query.TryGetValue("error", out var error)) throw new OperationCanceledException($"구글 로그인 취소: {error}");
                if (!query.TryGetValue("state", out var gotState) || gotState != state) throw new CloudAuthException("state-mismatch");
                return query["code"];
            }
        }

        private static async Task WriteResponseAsync(Stream stream, string message, CancellationToken ct)
        {
            string html = $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>TamaPoke</title></head>"
                + $"<body style=\"font-family:sans-serif;text-align:center;padding-top:60px\"><h2>{WebUtility.HtmlEncode(message)}</h2></body></html>";
            byte[] body = Encoding.UTF8.GetBytes(html);
            string head = $"HTTP/1.1 {(message.Length > 0 ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
            await stream.WriteAsync(body, ct);
        }

        private static async Task<string> ExchangeCodeAsync(OAuthClient client, string code, string verifier, string redirectUri, CancellationToken ct)
        {
            var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = client.ClientId, ["client_secret"] = client.ClientSecret, ["code"] = code,
                ["code_verifier"] = verifier, ["grant_type"] = "authorization_code", ["redirect_uri"] = redirectUri,
            });
            var json = await SendAsync(new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token") { Content = form }, ct, authFailure: true);
            return json["id_token"]?.GetValue<string>() ?? throw new CloudAuthException("no-id-token");
        }

        // ===== 2. Firebase 인증 =====
        private static async Task<FirebaseSession> SignInWithGoogleAsync(string googleIdToken, CancellationToken ct)
        {
            var body = new JsonObject
            {
                ["postBody"] = $"id_token={Uri.EscapeDataString(googleIdToken)}&providerId=google.com",
                ["requestUri"] = "http://localhost",
                ["returnSecureToken"] = true,
                ["returnIdpCredential"] = true,
            };
            var request = new HttpRequestMessage(HttpMethod.Post, $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithIdp?key={FIREBASE_API_KEY}")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            var json = await SendAsync(request, ct, authFailure: true);
            return new FirebaseSession(
                Required(json, "localId"), json["email"]?.GetValue<string>() ?? "",
                Required(json, "idToken"), Required(json, "refreshToken"), ExpiresAt(json["expiresIn"]));
        }

        // 저장해 둔 refresh token으로 새 idToken을 받습니다. 토큰이 무효면 CloudAuthException
        public static async Task<FirebaseSession> RefreshAsync(string refreshToken, string email, CancellationToken ct)
        {
            var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken });
            var request = new HttpRequestMessage(HttpMethod.Post, $"https://securetoken.googleapis.com/v1/token?key={FIREBASE_API_KEY}") { Content = form };
            var json = await SendAsync(request, ct, authFailure: true);
            return new FirebaseSession(Required(json, "user_id"), email, Required(json, "id_token"), Required(json, "refresh_token"), ExpiresAt(json["expires_in"]));
        }

        // ===== 3. Firestore saves/{uid} =====
        private static string DocName(string uid) => $"projects/{PROJECT_ID}/databases/(default)/documents/saves/{uid}";

        // 서버 세이브. 없으면 null
        public static async Task<ServerSave?> LoadAsync(FirebaseSession session, CancellationToken ct)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://firestore.googleapis.com/v1/{DocName(session.Uid)}");
            request.Headers.Authorization = new("Bearer", session.IdToken);
            using var response = await Http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            var json = await ReadJsonAsync(response, ct, authFailure: false);

            var fields = json["fields"];
            string data = fields?["data"]?["stringValue"]?.GetValue<string>() ?? throw new InvalidDataException("서버 세이브에 data가 없습니다.");
            // Firestore REST는 정수를 문자열로 줍니다.
            string versionText = fields?["version"]?["integerValue"]?.GetValue<string>() ?? "0";
            DateTime? savedAt = DateTime.TryParse(fields?["savedAt"]?["timestampValue"]?.GetValue<string>(), null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToUniversalTime() : null;
            return new ServerSave(data, int.Parse(versionText), Required(json, "updateTime"), savedAt);
        }

        // 서버가 expectedUpdateTime 그대로일 때만 저장합니다. (null이면 문서가 없을 때만)
        // 성공하면 새 updateTime, 다른 기기가 먼저 저장했으면 null
        public static async Task<string?> SaveAsync(FirebaseSession session, string data, int newVersion, string? expectedUpdateTime, CancellationToken ct)
        {
            var precondition = expectedUpdateTime == null ? new JsonObject { ["exists"] = false } : new JsonObject { ["updateTime"] = expectedUpdateTime };
            var body = new JsonObject
            {
                ["writes"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["update"] = new JsonObject
                        {
                            ["name"] = DocName(session.Uid),
                            ["fields"] = new JsonObject
                            {
                                ["data"] = new JsonObject { ["stringValue"] = data },
                                ["version"] = new JsonObject { ["integerValue"] = newVersion.ToString() },
                            },
                        },
                        ["updateTransforms"] = new JsonArray { new JsonObject { ["fieldPath"] = "savedAt", ["setToServerValue"] = "REQUEST_TIME" } },
                        ["currentDocument"] = precondition,
                    },
                },
            };
            var request = new HttpRequestMessage(HttpMethod.Post, $"https://firestore.googleapis.com/v1/projects/{PROJECT_ID}/databases/(default)/documents:commit")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new("Bearer", session.IdToken);
            using var response = await Http.SendAsync(request, ct);

            // 조건 불일치: 400 FAILED_PRECONDITION(바뀜) 또는 409 ALREADY_EXISTS(그사이 생김)
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Conflict)
            {
                string text = await response.Content.ReadAsStringAsync(ct);
                if (text.Contains("FAILED_PRECONDITION") || text.Contains("ALREADY_EXISTS")) return null;
                throw new HttpRequestException($"클라우드 저장 실패 ({(int)response.StatusCode}): {Short(text)}");
            }
            var json = await ReadJsonAsync(response, ct, authFailure: false);
            return json["writeResults"]?[0]?["updateTime"]?.GetValue<string>() ?? json["commitTime"]?.GetValue<string>();
        }

        // ===== 공통 =====
        private static async Task<JsonNode> SendAsync(HttpRequestMessage request, CancellationToken ct, bool authFailure)
        {
            using var response = await Http.SendAsync(request, ct);
            return await ReadJsonAsync(response, ct, authFailure);
        }

        // authFailure: 4xx를 "다시 로그인해야 함"으로 볼지 (로그인/토큰 요청)
        private static async Task<JsonNode> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct, bool authFailure)
        {
            string text = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                int status = (int)response.StatusCode;
                if (status == 401 || status == 403 || (authFailure && status >= 400 && status < 500))
                    throw new CloudAuthException($"{status}: {Short(text)}");
                throw new HttpRequestException($"서버 오류 ({status}): {Short(text)}");
            }
            return JsonNode.Parse(text) ?? throw new InvalidDataException("빈 응답");
        }

        private static string Required(JsonNode json, string key) => json[key]?.GetValue<string>() ?? throw new InvalidDataException($"응답에 {key}가 없습니다.");

        // 만료 1분 전을 만료로 봅니다. (expiresIn은 문자열 "3600")
        private static DateTime ExpiresAt(JsonNode? seconds) =>
            DateTime.UtcNow.AddSeconds((int.TryParse(seconds?.GetValue<string>(), out int s) ? s : 3600) - 60);

        private static string Short(string text) => text.Length > 300 ? text[..300] : text;

        private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        private static Dictionary<string, string> ParseQuery(string query)
        {
            var result = new Dictionary<string, string>();
            foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                string key = Uri.UnescapeDataString(eq < 0 ? pair : pair[..eq]);
                string value = eq < 0 ? "" : Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
                result[key] = value;
            }
            return result;
        }
    }
}
