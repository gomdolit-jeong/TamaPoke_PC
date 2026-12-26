using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Threading;
using TamaPoke.Models;
using TamaPoke.Utils.Cloud;

namespace TamaPoke.Utils.Web
{
    // 웹 화면의 세이브를 브라우저 대신 프로그램 폴더의 web-save.json에 둡니다. (웹판이 브라우저 저장소에 쓰는 이름과 값 그대로)
    // 직전 것은 web-save.bak.json으로 남습니다. 웹 화면 쪽은 pc.js가 이어 줍니다.
    public sealed class WebSaveStore
    {
        private const string GUEST_KEY = "pc.guest"; // 게스트로 하고 있음: 켤 때 시작 화면을 건너뜁니다. (pc.js)
        private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(2);

        // 값이 세이브 JSON이라 따옴표가 많습니다. 기본 방식(\u0022)은 파일이 몇 배로 커져서 짧게 씁니다.
        private static readonly JsonSerializerOptions JsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private static string FilePath => Path.Combine(AppPaths.BaseDir, "web-save.json");
        private static string BackupPath => Path.Combine(AppPaths.BaseDir, "web-save.bak.json");

        // 웹 화면으로 플레이한 적이 있는지
        public static bool Exists => File.Exists(FilePath) || File.Exists(BackupPath);

        // 웹판 SaveStore와 같은 이름. 계정 세이브는 게스트 세이브와 칸이 다릅니다.
        public static string SaveKey(string? uid) => uid == null ? "tamapoke.save" : $"tamapoke.save.user.{uid}";

        private Dictionary<string, string> _values = new();
        private bool _isDirty;
        private bool _isSaveFailed;
        private DispatcherTimer? _timer;

        public event Action<string>? Changed;    // 바뀐 이름
        public event Action<string>? SaveFailed; // 까닭 (다시 성공할 때까지 한 번만)

        // 이번에 예전 PC판 세이브(save.json)에서 옮겨 왔는지
        public bool IsMovedFromPcSave { get; private set; }

        // 세이브가 깨져서 복구했거나 새로 시작하면 그 안내
        public string? Warning { get; private set; }

        public string? Get(string key) => _values.GetValueOrDefault(key);

        public void Set(string key, string? value)
        {
            if (Get(key) == value) return;
            if (value == null) _values.Remove(key);
            else _values[key] = value;
            _isDirty = true;
            Changed?.Invoke(key);
        }

        public string ToJson() => JsonSerializer.Serialize(_values, JsonOptions);

        // ==========================================
        // 파일
        // ==========================================
        public static WebSaveStore Open(CloudAccount account)
        {
            // 이제 세이브는 web-save.json입니다. PC판 코드가 save.json을 다시 쓰지 않게 막아, 옮기기 전 그대로 남깁니다.
            PokemonState.IsSavingSuspended = true;

            var store = new WebSaveStore();
            if (!Exists) store.MoveFromPcSave(account);
            else if (Read(FilePath) is { } values) store._values = values;
            else
            {
                string corruptName = KeepCorruptFile(FilePath);
                if (Read(BackupPath) is { } backup)
                {
                    store._values = backup;
                    store.Warning = Loc.F("save.restored", corruptName);
                }
                else
                {
                    KeepCorruptFile(BackupPath);
                    store.MoveFromPcSave(account);
                    store.Warning = Loc.F("game.save.corrupted", corruptName);
                }
                store._isDirty = true;
            }
            return store;
        }

        private static Dictionary<string, string>? Read(string path)
        {
            try { return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) : null; }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"세이브 읽기 실패 ({Path.GetFileName(path)}): {ex.Message}");
                return null;
            }
        }

        // 깨진 파일은 지우지 않고 이름을 바꿔 남깁니다.
        private static string KeepCorruptFile(string path)
        {
            if (!File.Exists(path)) return "-";
            string name = $"{Path.GetFileNameWithoutExtension(path)}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json";
            try { File.Move(path, Path.Combine(AppPaths.BaseDir, name), true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Console.WriteLine($"깨진 세이브 남기기 실패: {ex.Message}"); }
            return name;
        }

        // 화면이 뜬 뒤부터 바뀐 것을 2초마다 모아 씁니다. (화면이 뜨지 않으면 파일을 만들지 않아서, 예전 화면으로 되돌아갈 수 있음)
        public void StartAutoSave()
        {
            if (_timer != null) return;
            _timer = new DispatcherTimer { Interval = SaveInterval };
            _timer.Tick += (_, _) => Save();
            _timer.Start();
            Save();
        }

        // 바뀐 것이 있으면 바로 씁니다. 임시 파일에 먼저 쓰고 바꿔 끼워서, 쓰는 도중에 꺼져도 세이브가 깨지지 않습니다.
        public void Save()
        {
            if (!_isDirty || _timer == null) return;
            string temp = FilePath + ".tmp";
            try
            {
                File.WriteAllText(temp, ToJson());
                if (!File.Exists(FilePath)) File.Move(temp, FilePath);
                else
                {
                    try { File.Replace(temp, FilePath, BackupPath, true); }
                    catch (IOException) // 교체를 지원하지 않는 드라이브: 백업 복사 후 덮어쓰기
                    {
                        File.Copy(FilePath, BackupPath, true);
                        File.Copy(temp, FilePath, true);
                        File.Delete(temp);
                    }
                }
                _isDirty = _isSaveFailed = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.WriteLine($"세이브 쓰기 실패: {ex.Message}");
                if (_isSaveFailed) return; // 다음 차례에 다시 쓰고, 알리는 것은 한 번만
                _isSaveFailed = true;
                SaveFailed?.Invoke(ex.Message);
            }
        }

        // ==========================================
        // 처음 켤 때: 예전 PC판 세이브 옮기기 (save.json은 읽기만 하고 그대로 둡니다)
        // ==========================================
        private void MoveFromPcSave(CloudAccount account)
        {
            string? original = PokemonState.ReadSaveFileText();
            if (original == null) return; // 처음 하는 사람

            // 옛 버전 세이브 정리와 깨진 세이브 복구는 예전 화면과 같은 코드로 합니다.
            var pet = PokemonState.Load();
            pet.StopAnimationLoop();
            string corruptName = PokemonState.CorruptSaveFileName ?? "-";
            if (PokemonState.LastLoadResult == PokemonState.SaveLoadResult.RestoredFromBackup) Warning = Loc.F("save.restored", corruptName);
            if (PokemonState.LastLoadResult == PokemonState.SaveLoadResult.Corrupted)
            {
                Warning = Loc.F("save.corrupted", corruptName);
                return;
            }

            var synced = account.Data;
            string pcSave = pet.SerializeForCloud();
            string save = WithPcSettings(WebSaveConverter.ToWeb(pcSave, synced.ServerJson), pcSave);
            if (!account.IsSignedIn)
            {
                _values[SaveKey(null)] = save;
                _values[GUEST_KEY] = "1";
            }
            else
            {
                // 진행한 것이 없으면 적지 않습니다. 그러면 웹 화면이 서버 세이브로 시작합니다.
                if (!WebSaveConverter.HasNoProgress(save)) _values[SaveKey(synced.Uid)] = save;

                // 웹판 CloudSave가 보는 기록: 마지막으로 맞춘 서버 버전과 그때 세이브.
                // 그 뒤로 이 PC에서 바뀐 것이 없으면 지금 세이브와 같다고 적습니다. (서버가 더 새로우면 묻지 않고 받고, 바뀌었으면 어느 쪽을 쓸지 물음)
                _values[$"tamapoke.cloud.version.{synced.Uid}"] = synced.Version.ToString();
                _values[$"tamapoke.cloud.synced.{synced.Uid}"] = IsUnchangedSinceSync(original, synced) ? save : synced.Baseline ?? "";
            }
            IsMovedFromPcSave = _isDirty = true;
        }

        // 마지막으로 서버와 맞춘 뒤 이 PC에서 달라진 것이 없는지 (예전 화면의 CloudSync와 같은 기준)
        private static bool IsUnchangedSinceSync(string pcSave, CloudAccount.State synced)
        {
            if (synced.NeedsBaseline) return true;
            try { return synced.Baseline != null && WebSaveConverter.ToWeb(pcSave, synced.ServerJson) == synced.Baseline; }
            catch (JsonException) { return false; }
        }

        // 설정과 소리는 그동안 PC와 웹이 따로 가지고 있었습니다. PC에서 바꿔 둔 설정은 가져오고, 기본값 그대로면 서버 세이브(웹)의 값을 둡니다.
        private static string WithPcSettings(string webSave, string pcSave)
        {
            var save = JsonNode.Parse(webSave)!.AsObject();
            if (save["Settings"] is not JsonObject settings) save["Settings"] = settings = new JsonObject();

            var pc = SettingsManager.Current;
            var basic = new GameSettings();
            void Take(string key, bool isChanged, JsonNode value)
            {
                if (isChanged || settings[key] == null) settings[key] = value;
            }
            Take("FarewellAgeDays", pc.FarewellAgeDays != basic.FarewellAgeDays, pc.FarewellAgeDays);
            Take("RoamingPokemonCount", pc.RoamingPokemonCount != basic.RoamingPokemonCount, pc.RoamingPokemonCount);
            Take("RoamingPetScale", pc.RoamingPetScale != basic.RoamingPetScale, pc.RoamingPetScale);
            Take("SelectedGenerations", !pc.SelectedGenerations.ToHashSet().SetEquals(basic.SelectedGenerations),
                new JsonArray(pc.SelectedGenerations.Select(g => (JsonNode)g).ToArray()));
            settings["UseNotifications"] = pc.UseTrayNotifications;
            if (JsonNode.Parse(pcSave)?["IsMuted"] is { } isMuted) save["IsMuted"] = isMuted.DeepClone();
            return save.ToJsonString(JsonOptions);
        }
    }
}
