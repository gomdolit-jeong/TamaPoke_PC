using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TamaPoke.Utils.Web
{
    // 웹 화면이 인터넷에서 찾는 그림과 글꼴에 대신 답합니다.
    // 포켓몬 그림은 이 PC에 받아 둔 .bin에서 만들고, PC에 없는 것(표정 초상화, 글꼴 등)은 인터넷이 될 때 한 번 받아 WebData\Files에 남겨 둡니다.
    // 인터넷이 없을 때 초상화는 서 있는 그림의 얼굴로 대신하고, 나머지는 없다고 답합니다. (웹 화면이 기본 그림과 기본 글꼴을 씀)
    public sealed class WebImages
    {
        public const string SPRITES = "https://raw.githubusercontent.com/PMDCollab/SpriteCollab/";
        public static readonly IReadOnlyList<string> Addresses = new[] { SPRITES, "https://fonts.googleapis.com/", "https://fonts.gstatic.com/" };

        private const int IDLE_ACTION = 7;   // 서 있는 모션
        private const int FACE_SIZE = 40;    // 초상화 크기
        private const byte SOLID_ALPHA = 60; // 이보다 투명하면 빈 곳으로 봅니다.
        private static readonly TimeSpan OfflineRetry = TimeSpan.FromMinutes(1);

        // 인터넷에서 받는 데 씁니다. (시험에서는 가짜 서버로 바꿈)
        public static HttpClient Http { get; set; } = new() { Timeout = TimeSpan.FromSeconds(8) };

        private readonly record struct Strip(int Width, int Height, int[] Durations, long Offset, int Length);

        private readonly Lazy<Dictionary<string, string>> _files = new(ReadForms); // "0025/0000/0001" → "p0025_Shiny.bin"
        private readonly ConcurrentDictionary<string, Dictionary<int, Strip>> _strips = new();
        private readonly ConcurrentDictionary<string, bool> _missing = new(); // 인터넷에도 없는 파일
        private DateTime _offlineUntil;

        // 프로그램을 만든 뒤에 웹판에 들어온 포켓몬. 전에 없던 초상화를 이제 찾을 수 있으므로, 없다고 적어 둔 것은 지웁니다.
        public NewSprites.State Added
        {
            private get => _added;
            set { _added = value; _missing.Clear(); }
        }
        private NewSprites.State _added = new();

        // 포켓몬 이미지를 새로 받은 뒤에 부릅니다.
        public void Refresh() => _strips.Clear();

        public Task<(int Status, string Type, byte[] Body)> GetAsync(Uri uri, string userAgent) => Task.Run(async () =>
        {
            var local = uri.AbsoluteUri.StartsWith(SPRITES, StringComparison.Ordinal) ? FromBin(uri) : null;
            if (local is { IsLast: true }) return Reply(uri, local.Value.Body);
            return Reply(uri, await FromCacheOrInternetAsync(uri, userAgent) ?? local?.Body);
        });

        private static (int, string, byte[]) Reply(Uri uri, byte[]? body) =>
            body != null ? (200, TypeOf(uri), body) : (404, "text/plain", Array.Empty<byte>());

        private static string TypeOf(Uri uri) => Path.GetExtension(uri.AbsolutePath) switch
        {
            ".png" => "image/png",
            ".xml" => "text/xml",
            ".woff2" => "font/woff2",
            _ => "text/css", // 글꼴 목록
        };

        // ==========================================
        // PC에 받아 둔 포켓몬 이미지
        // ==========================================
        private static Dictionary<string, string> ReadForms()
        {
            var files = new Dictionary<string, string> { ["0000/0004"] = "p0000_Egg.bin" };
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(WebFiles.Folder, "data", "forms.json")));
            foreach (var species in doc.RootElement.EnumerateObject())
                foreach (var form in species.Value.EnumerateObject())
                    files[form.Value.GetString()!] = $"p{int.Parse(species.Name):D4}_{form.Name}.bin";
            return files;
        }

        // 주소: .../{커밋}/sprite|portrait/{도감 번호/폼}/{파일}. IsLast면 이 답으로 끝내고, 아니면 인터넷에 없을 때만 씁니다.
        private (byte[]? Body, bool IsLast)? FromBin(Uri uri)
        {
            string[] parts = uri.AbsolutePath.Trim('/').Split('/'); // PMDCollab / SpriteCollab / 커밋 / 종류 / 번호... / 파일
            if (parts.Length < 6) return null;
            string kind = parts[3], path = string.Join('/', parts[4..^1]), file = parts[^1];
            if (!_files.Value.TryGetValue(path, out string? name) && !Added.Files.TryGetValue(path, out name)) name = path.Contains('/') ? null : $"p{path}.bin";
            if (name == null || !File.Exists(AppPaths.SpritePath(name))) return null;

            string bin = AppPaths.SpritePath(name);
            var strips = _strips.GetOrAdd(bin, ReadStrips);
            // 초상화: 진짜 그림이 있으면 그것을 쓰고, 없으면 얼굴 부분을 잘라 씁니다. (표정 그림이 없으면 웹 화면이 Normal을 찾음)
            if (kind == "portrait") return file == "Normal.png" && strips.Count > 0 ? (MakeFace(bin, strips), false) : null;
            if (file == "AnimData.xml") return (MakeAnimData(strips), true);
            // 모션 이름은 AnimData.xml에서 M{번호}로 적어 줍니다. 위치 표시 그림(-Offsets.png)은 PC에 없어서 없다고 답합니다.
            if (file.EndsWith("-Anim.png", StringComparison.Ordinal) && int.TryParse(file[1..^9], out int action) && strips.TryGetValue(action, out var strip)) return (ReadPng(bin, strip), true);
            return (null, true);
        }

        private static byte[] MakeAnimData(Dictionary<int, Strip> strips)
        {
            var xml = new StringBuilder("<AnimData><Anims>");
            foreach (var (action, strip) in strips)
            {
                xml.Append($"<Anim><Name>M{action}</Name><Index>{action}</Index><FrameWidth>{strip.Width}</FrameWidth><FrameHeight>{strip.Height}</FrameHeight><Durations>");
                foreach (int duration in strip.Durations) xml.Append($"<Duration>{duration}</Duration>");
                xml.Append("</Durations></Anim>");
            }
            return Encoding.UTF8.GetBytes(xml.Append("</Anims></AnimData>").ToString());
        }

        private static FileStream OpenBin(string bin) => new(bin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        private static Dictionary<int, Strip> ReadStrips(string bin)
        {
            using var reader = new BinaryReader(OpenBin(bin));
            int first = reader.ReadInt32();
            bool isV2 = first == BinSpriteReader.FORMAT_V2_MARKER;
            int count = isV2 ? reader.ReadInt32() : first;
            var strips = new Dictionary<int, Strip>();
            for (int action = 0; action < count; action++)
            {
                int width = reader.ReadInt32(), height = reader.ReadInt32();
                var durations = new int[isV2 ? reader.ReadInt32() : 0];
                for (int i = 0; i < durations.Length; i++) durations[i] = reader.ReadInt32();
                int length = reader.ReadInt32();
                if (length > 0) strips[action] = new Strip(width, height, durations, reader.BaseStream.Position, length);
                reader.BaseStream.Seek(length, SeekOrigin.Current);
            }
            return strips;
        }

        private static byte[] ReadPng(string bin, Strip strip)
        {
            using var stream = OpenBin(bin);
            stream.Seek(strip.Offset, SeekOrigin.Begin);
            var png = new byte[strip.Length];
            stream.ReadExactly(png);
            return png;
        }

        // 초상화 대신: 서 있는 그림의 정면 첫 장면에서 얼굴 쪽을 네모로 잘라 냅니다.
        private static byte[] MakeFace(string bin, Dictionary<int, Strip> strips)
        {
            var strip = strips.TryGetValue(IDLE_ACTION, out var idle) ? idle : strips.OrderBy(s => s.Key).First().Value;
            var sheet = BitmapDecoder.Create(new MemoryStream(ReadPng(bin, strip)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            int width = strip.Width, height = strip.Height;
            var pixels = new byte[width * height * 4];
            new FormatConvertedBitmap(sheet, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
            bool IsSolid(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && pixels[(y * width + x) * 4 + 3] >= SOLID_ALPHA;

            int left = width, top = height, right = -1, bottom = -1;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (!IsSolid(x, y)) continue;
                    (left, right) = (Math.Min(left, x), Math.Max(right, x));
                    (top, bottom) = (Math.Min(top, y), Math.Max(bottom, y));
                }

            int side = Math.Clamp(Math.Min(right - left + 1, bottom - top + 1), 16, FACE_SIZE);
            int faceLeft = (left + right + 1 - side) / 2, faceTop = Math.Max(0, top - 1);
            var face = new byte[FACE_SIZE * FACE_SIZE * 4];
            for (int y = 0; y < FACE_SIZE; y++)
                for (int x = 0; x < FACE_SIZE; x++)
                {
                    int fromX = faceLeft + x * side / FACE_SIZE, fromY = faceTop + y * side / FACE_SIZE, to = (y * FACE_SIZE + x) * 4;
                    if (IsSolid(fromX, fromY)) Array.Copy(pixels, (fromY * width + fromX) * 4, face, to, 4);
                    else (face[to], face[to + 1], face[to + 2], face[to + 3]) = (0xC8, 0xE8, 0xF8, 0xFF); // 연한 바탕
                }

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(FACE_SIZE, FACE_SIZE, 96, 96, PixelFormats.Bgra32, null, face, FACE_SIZE * 4)));
            using var result = new MemoryStream();
            encoder.Save(result);
            return result.ToArray();
        }

        // ==========================================
        // 인터넷에서 한 번 받아 남겨 두는 것
        // ==========================================
        // 새 포켓몬의 초상화는 웹 화면이 아는 커밋에는 없을 수 있어서, 그림을 받은 커밋에서 찾습니다.
        private Uri AddressOf(Uri uri)
        {
            string[] parts = uri.AbsolutePath.Split('/'); // 빈 글자 / PMDCollab / SpriteCollab / 커밋 / 종류 / 번호... / 파일
            if (!uri.AbsoluteUri.StartsWith(SPRITES, StringComparison.Ordinal) || parts.Length < 7 || !Added.Files.ContainsKey(string.Join('/', parts[5..^1]))) return uri;
            parts[3] = Added.Commit;
            return new Uri(uri, string.Join('/', parts));
        }

        private async Task<byte[]?> FromCacheOrInternetAsync(Uri uri, string userAgent)
        {
            string name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(uri.AbsoluteUri)))[..32] + Path.GetExtension(uri.AbsolutePath);
            string path = Path.Combine(AppPaths.BaseDir, "WebData", "Files", name);
            if (File.Exists(path)) return await File.ReadAllBytesAsync(path);

            // 한 번 안 되면 1분 동안은 다시 묻지 않습니다. (인터넷이 없을 때 그림마다 기다리지 않게)
            if (_missing.ContainsKey(name) || DateTime.UtcNow < _offlineUntil || !NetworkInterface.GetIsNetworkAvailable()) return null;
            byte[] body;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, AddressOf(uri));
                if (userAgent.Length > 0) request.Headers.TryAddWithoutValidation("User-Agent", userAgent); // 글꼴 형식이 브라우저에 따라 다름
                using var response = await Http.SendAsync(request);
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound) _missing[name] = true;
                if (!response.IsSuccessStatusCode) return null;
                body = await response.Content.ReadAsByteArrayAsync();
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                _offlineUntil = DateTime.UtcNow + OfflineRetry;
                return null;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string temp = $"{path}.{Guid.NewGuid():N}.tmp"; // 같은 그림을 동시에 받아도 섞이지 않게
                await File.WriteAllBytesAsync(temp, body);
                File.Move(temp, path, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.WriteLine($"받은 파일 남기기 실패: {ex.Message}"); }
            return body;
        }
    }
}
