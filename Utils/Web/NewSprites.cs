using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using TamaPoke.Models;

namespace TamaPoke.Utils.Web
{
    // 웹판에 새로 들어온 포켓몬과 모습을, 프로그램을 업데이트하지 않아도 나오게 합니다.
    // 하루 한 번 웹판의 최신 목록을 보고, 이 PC에 그림이 없는 것만 원본 저장소에서 받아 .bin으로 만듭니다.
    // 게임에는 묶어 둔 목록(Web\data)에 .bin까지 다 만든 것만 더해서 알려 주므로, 인터넷이 없어도 받아 둔 것까지는 그대로 나옵니다.
    public static class NewSprites
    {
        private const string WEB = "https://raw.githubusercontent.com/gomdolit-jeong/TamaPoke_Web/main/TamaPoke.Web/";
        private const string SPECIES_LIST = "pokemon.json", FORM_LIST = "forms.json";
        private const int IDLE_ACTION = 7; // 서 있는 모션
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(24);

        // 인터넷에서 받은 이름과 폴더는 파일 이름이 되므로 정해진 글자만 받습니다. (웹판 tools/update_sprites.py와 같은 규칙)
        private static readonly Regex CommitPattern = new("PMDCollab/SpriteCollab/([0-9a-f]{40})");
        private static readonly Regex FormPattern = new(@"^[A-Za-z0-9_-]+\z"), FolderPattern = new(@"^[0-9]{4}(/[0-9]{4})+\z"), MotionPattern = new(@"^[A-Za-z0-9_]+\z");

        // 인터넷에서 받는 데 씁니다. (시험에서는 가짜 서버로 바꿈)
        public static HttpClient Http { get; set; } = new() { Timeout = TimeSpan.FromSeconds(30) };

        // 묶어 둔 목록에 없는 새 포켓몬의 기록
        public sealed class State
        {
            public DateTime? CheckedUtc { get; set; } // 빠짐없이 확인한 때
            public string Commit { get; set; } = "";  // 그림을 받은 원본 커밋
            public Dictionary<string, string> Files { get; set; } = new(); // 원본 폴더 → 파일: "0838/0000/0001" → "p0838_Shiny.bin"
        }

        // 기록은 그림 폴더에 둡니다. (Web과 Data 폴더는 프로그램을 업데이트할 때 덮어씁니다)
        private static string StatePath => AppPaths.SpritePath("new_sprites.json");
        private static string TempFolder => Path.Combine(AppPaths.BaseDir, "WebData", "NewSprites");
        private static string BundledPath(string list) => Path.Combine(WebFiles.Folder, "data", list);

        // ==========================================
        // 게임에 알려 주는 목록
        // ==========================================
        // 그림까지 받아 둔 새 포켓몬
        public static State ReadAdded()
        {
            var state = LoadState();
            state.Files = state.Files.Where(f => File.Exists(AppPaths.SpritePath(f.Value))).ToDictionary();
            return state;
        }

        // 웹 화면이 켤 때 읽는 목록(pokemon.json, forms.json)에 새 포켓몬을 더합니다.
        public static byte[] ReadList(string list, State added)
        {
            byte[] bundled = File.ReadAllBytes(BundledPath(list));
            if (added.Files.Count == 0) return bundled;

            var data = JsonNode.Parse(bundled)!;
            if (list == SPECIES_LIST)
            {
                foreach (var row in data.AsArray())
                    if (added.Files.ContainsKey($"{(int)row!["Id"]!:D4}")) row["HasSprite"] = true;
            }
            else
            {
                foreach (var (folder, file) in added.Files.Where(f => f.Key.Contains('/')))
                {
                    string id = int.Parse(file[1..5]).ToString();
                    data[id] ??= new JsonObject();
                    data[id]![file[6..^4]] = folder;
                }
            }
            return Encoding.UTF8.GetBytes(data.ToJsonString());
        }

        private static State LoadState()
        {
            try
            {
                if (File.Exists(StatePath)) return JsonSerializer.Deserialize<State>(File.ReadAllText(StatePath)) ?? new State();
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { Console.WriteLine($"새 포켓몬 기록 읽기 실패: {ex.Message}"); }
            return new State(); // 다음에 확인할 때 다시 만들어집니다.
        }

        private static void SaveState(State state)
        {
            try
            {
                File.WriteAllText(StatePath + ".tmp", JsonSerializer.Serialize(state));
                File.Move(StatePath + ".tmp", StatePath, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.WriteLine($"새 포켓몬 기록 쓰기 실패: {ex.Message}"); }
        }

        // ==========================================
        // 확인하고 받기
        // ==========================================
        // 하루가 지났으면 확인해서 받습니다. 인터넷이 없거나 받다가 끊기면 그만두고, 다음에 부를 때 이어서 합니다.
        public static Task CheckAsync() => Task.Run(async () =>
        {
            var state = LoadState();
            if (state.CheckedUtc is { } last && (DateTime.UtcNow - last).Duration() < CheckInterval) return;
            // 포켓몬 이미지를 아직 받지 않았으면 업데이트 창에서 한꺼번에 받는 것이 먼저입니다.
            if (!NetworkInterface.GetIsNetworkAvailable() || ResourceCheck.GetSpriteState(out _, out _) != ResourceCheck.SpriteState.Ok) return;

            try
            {
                var commit = CommitPattern.Match(await Http.GetStringAsync(WEB + "Sprites/SpriteLoader.cs"));
                if (!commit.Success) throw new InvalidDataException("원본 커밋을 찾지 못함");
                var latest = ReadFiles(await Http.GetStringAsync(WEB + "wwwroot/data/" + SPECIES_LIST), await Http.GetStringAsync(WEB + "wwwroot/data/" + FORM_LIST));
                var bundled = ReadFiles(File.ReadAllText(BundledPath(SPECIES_LIST)), File.ReadAllText(BundledPath(FORM_LIST)));

                // 먼저 적어 두고 하나씩 받습니다. 그림이 없는 것은 게임에 알리지 않으므로 도중에 꺼져도 괜찮습니다.
                state.Commit = commit.Groups[1].Value;
                state.Files = latest.Where(f => !bundled.ContainsKey(f.Key)).ToDictionary();
                SaveState(state);

                // 새로 들어온 것 먼저. 묶어 둔 목록에 있어도 이미지를 받은 뒤에 나온 포켓몬은 그림이 없을 수 있습니다.
                foreach (var (folder, file) in latest.Where(f => !File.Exists(AppPaths.SpritePath(f.Value))).OrderBy(f => bundled.ContainsKey(f.Key)))
                {
                    try { await MakeBinAsync(state.Commit, folder, file); }
                    catch (Exception ex) when (ex is InvalidDataException or XmlException or HttpRequestException { StatusCode: HttpStatusCode.NotFound })
                    {
                        Console.WriteLine($"새 포켓몬 그림을 쓸 수 없음 ({file}): {ex.Message}"); // 이것만 빼고, 내일 다시 받아 봅니다.
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"새 포켓몬 확인 실패: {ex.Message}");
                if (ex is HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException) return;
                // 그 밖에는 웹판 목록의 모양이 바뀐 것이라, 자주 묻지 않고 내일 다시 봅니다.
            }
            finally { DeleteTemp(); }

            state.CheckedUtc = DateTime.UtcNow;
            SaveState(state);
        });

        // 목록에서 그림이 있는 포켓몬과 그 모습들: 원본 폴더 → 파일 이름
        private static Dictionary<string, string> ReadFiles(string speciesJson, string formsJson)
        {
            using var species = JsonDocument.Parse(speciesJson);
            using var forms = JsonDocument.Parse(formsJson);
            var files = new Dictionary<string, string>();
            foreach (var row in species.RootElement.EnumerateArray())
            {
                int id = row.GetProperty("Id").GetInt32();
                if (id is < 1 or > GameConstants.MAX_POKEMON_ID || !row.GetProperty("HasSprite").GetBoolean()) continue;
                files[$"{id:D4}"] = SpriteForms.BaseFileName(id);

                if (!forms.RootElement.TryGetProperty(id.ToString(), out var names)) continue;
                foreach (var form in names.EnumerateObject())
                {
                    string folder = form.Value.GetString() ?? "";
                    if (FormPattern.IsMatch(form.Name) && FolderPattern.IsMatch(folder) && folder.StartsWith($"{id:D4}/", StringComparison.Ordinal))
                        files[folder] = $"p{id:D4}_{form.Name}.bin";
                }
            }
            return files;
        }

        // 그림을 모두 받아 확인한 뒤 임시 폴더에서 .bin으로 만들고, 다 만든 것만 그림 폴더로 옮깁니다.
        private static async Task MakeBinAsync(string commit, string folder, string file)
        {
            DeleteTemp();
            Directory.CreateDirectory(TempFolder);
            string address = $"{WebImages.SPRITES}{commit}/sprite/{folder}/";
            string xml = Path.Combine(TempFolder, "AnimData.xml"), bin = Path.Combine(TempFolder, file);

            await File.WriteAllBytesAsync(xml, await Http.GetByteArrayAsync(address + "AnimData.xml"));
            foreach (var (name, width, height, frames) in ReadMotions(xml))
            {
                byte[] png = await Http.GetByteArrayAsync($"{address}{name}-Anim.png");
                if (!IsSheet(png, width, height, frames)) throw new InvalidDataException($"{name}-Anim.png가 깨졌거나 크기가 맞지 않음");
                await File.WriteAllBytesAsync(Path.Combine(TempFolder, $"{name}-Anim.png"), png);
            }
            if (!SpriteConverter.AutoConvertPmdToBin(TempFolder, xml, bin)) throw new InvalidDataException("변환하지 못함");
            File.Move(bin, AppPaths.SpritePath(file), true);
            SpriteForms.ResetCache();
        }

        // 받아야 할 모션 그림: 이름, 한 장면의 너비와 높이, 장면 수
        private static HashSet<(string Name, int Width, int Height, int Frames)> ReadMotions(string xml)
        {
            static int Number(XElement? element) => int.TryParse(element?.Value, out int number) ? number : 0;

            var anims = XDocument.Load(xml).Descendants("Anim").ToList();
            var motions = new Dictionary<int, (string, int, int, int)>();
            foreach (var anim in anims)
            {
                if (!int.TryParse(anim.Element("Index")?.Value, out int index)) continue;
                string name = (anim.Element("CopyOf") ?? anim.Element("Name"))?.Value ?? ""; // CopyOf는 다른 모션의 그림을 그대로 씁니다.
                var source = anims.FirstOrDefault(a => a.Element("Name")?.Value == name);
                if (source == null || !MotionPattern.IsMatch(name)) throw new InvalidDataException("AnimData.xml의 모션 이름이 맞지 않음");
                motions[index] = (name, Number(source.Element("FrameWidth")), Number(source.Element("FrameHeight")), source.Elements("Durations").Elements("Duration").Count());
            }
            if (!motions.ContainsKey(IDLE_ACTION)) throw new InvalidDataException("서 있는 모션이 없음");
            return motions.Values.ToHashSet();
        }

        // PNG가 끝까지 왔고, 가로는 장면 수만큼, 세로는 한 방향이나 여덟 방향만큼인지 봅니다.
        private static bool IsSheet(byte[] png, int width, int height, int frames)
        {
            ReadOnlySpan<byte> data = png, start = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            if (data.Length < 33 || !data.StartsWith(start) || data.IndexOf("IEND"u8) < 0 || width <= 0 || height <= 0 || frames <= 0) return false;
            int sheetWidth = BinaryPrimitives.ReadInt32BigEndian(data[16..]), sheetHeight = BinaryPrimitives.ReadInt32BigEndian(data[20..]);
            return sheetWidth == width * frames && (sheetHeight == height || sheetHeight == height * 8);
        }

        private static void DeleteTemp()
        {
            try { if (Directory.Exists(TempFolder)) Directory.Delete(TempFolder, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.WriteLine($"임시 폴더 지우기 실패: {ex.Message}"); }
        }
    }
}
