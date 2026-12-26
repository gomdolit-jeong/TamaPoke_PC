// 웹판과 같은 게임 화면을 PC에 잇는 부분의 테스트: 세이브 파일, 예전 세이브 옮기기, 산책, 그림, 새 포켓몬 받기, 로그인과 서버 요청
// 창, WebView2, 인터넷 없이 돌아갑니다. 파일은 테스트 폴더에만 만들고 끝나면 지웁니다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TamaPoke.Models;
using TamaPoke.Utils;
using TamaPoke.Utils.Cloud;
using TamaPoke.Utils.Web;

static class ScreenTests
{
    const string UID = "user1";
    static Action<string, bool, string> Check = null!;

    static string PathOf(string name) => Path.Combine(AppContext.BaseDirectory, name);
    static string Read(string name) => File.Exists(PathOf(name)) ? File.ReadAllText(PathOf(name)) : "없음";
    static JsonNode SaveOf(WebSaveStore store, string? uid = null) => JsonNode.Parse(store.Get(WebSaveStore.SaveKey(uid)) ?? "{}")!;

    static void CleanUp()
    {
        foreach (string pattern in new[] { "web-save*", "save.json*", "save.bak.json", "save*.corrupt-*", "cloud.json*", "settings.json*" })
            foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, pattern)) File.Delete(file);
        if (Directory.Exists(PathOf("WebData"))) Directory.Delete(PathOf("WebData"), true);
    }

    public static void Run(Action<string, bool, string> check)
    {
        Check = check;
        var http = CloudApi.Http;
        var imageHttp = WebImages.Http;
        var spriteHttp = NewSprites.Http;
        try
        {
            CleanUp();
            FileTests();
            MoveTests();
            WalkTests();
            Task.Run(ImageTests).GetAwaiter().GetResult();
            Task.Run(NewSpriteTests).GetAwaiter().GetResult();
            Task.Run(ServerTests).GetAwaiter().GetResult();
        }
        finally
        {
            CloudApi.Http = http;
            WebImages.Http = imageHttp;
            NewSprites.Http = spriteHttp;
            PokemonState.IsSavingSuspended = false;
            SettingsManager.Save(new GameSettings());
            CleanUp();
        }
    }

    // ==========================================
    // web-save.json
    // ==========================================
    static void FileTests()
    {
        var store = WebSaveStore.Open(new CloudAccount());
        Check("세이브 파일: 처음 하는 사람은 비어 있음", store.Get("tamapoke.save") == null && !store.IsMovedFromPcSave && store.Warning == null, "");
        store.Set("tamapoke.save", """{"Name":"피카츄 \"따옴표\""}""");
        store.Save();
        Check("세이브 파일: 화면이 뜨기 전에는 만들지 않음", !WebSaveStore.Exists, "");
        store.StartAutoSave();
        store.Set("tamapoke.save", "둘째");
        store.Save();
        Check("세이브 파일: 직전 것이 백업으로 남음", Read("web-save.json").Contains("둘째") && Read("web-save.bak.json").Contains("따옴표"), "");

        int changed = 0;
        store.Changed += _ => changed++;
        store.Set("tamapoke.save", "둘째");
        store.Set("없는 이름", null);
        store.Set("tamapoke.save", null);
        Check("세이브 파일: 바뀐 것만 알림", changed == 1 && store.Get("tamapoke.save") == null, $"{changed}번");
        store.Set("tamapoke.save", "셋째");
        store.Save();

        File.WriteAllText(PathOf("web-save.json"), "{ 깨진 파일");
        store = WebSaveStore.Open(new CloudAccount());
        Check("세이브 파일: 깨지면 백업으로 되살리고 깨진 것도 남김", store.Get("tamapoke.save") == "둘째" && store.Warning != null && Directory.GetFiles(AppContext.BaseDirectory, "web-save.corrupt-*").Length == 1, store.Warning ?? "");

        // 쓸 수 없으면 한 번만 알리고, 쓸 수 있게 되면 다시 씀
        store.StartAutoSave();
        int failures = 0;
        store.SaveFailed += _ => failures++;
        using (new FileStream(PathOf("web-save.json.tmp"), FileMode.Create, FileAccess.Write, FileShare.None))
            for (int i = 0; i < 3; i++) { store.Set("tamapoke.save", $"막힘 {i}"); store.Save(); }
        store.Save();
        Check("세이브 파일: 못 쓰면 한 번만 알리고 다음에 다시 씀", failures == 1 && Read("web-save.json").Contains("막힘 2"), $"{failures}번");
        CleanUp();
    }

    // ==========================================
    // 예전 PC판 세이브(save.json) 옮기기
    // ==========================================
    static PokemonState OldPet(int fullness = 52)
    {
        var pet = new PokemonState { SpeciesId = 25, SpriteFileName = "p0025.bin", AgeMinutes = 840, Fullness = fullness, Bond = 45, UnlockedPokemon = new List<int> { 19, 25 } };
        pet.RelearnFromLevel();
        pet.SyncMainToLeader();
        pet.Party.Add(new PartyMember { SpeciesId = 19, SpriteFileName = "p0019_Alola.bin", AgeMinutes = 480, Level = 9, Skills = new[] { 33, 0, 0, 0 } });
        return pet;
    }

    static void MoveTests()
    {
        PokemonState.IsSavingSuspended = true;
        SettingsManager.Save(new GameSettings { RoamingPokemonCount = 4, UseTrayNotifications = false });
        string old = OldPet().SerializeForCloud();
        File.WriteAllText(PathOf("save.json"), old);
        var store = WebSaveStore.Open(new CloudAccount());
        var save = SaveOf(store);
        Check("옮기기: 대표와 파티", store.IsMovedFromPcSave && (int)save["SpeciesId"]! == 25 && (int)save["Fullness"]! == 52 && save["Party"]!.AsArray().Count == 1 && (string)save["Party"]![0]!["SpriteForm"]! == "Alola", save.ToJsonString()[..80]);
        Check("옮기기: PC 설정과 게스트 표시", (int)save["Settings"]!["RoamingPokemonCount"]! == 4 && !(bool)save["Settings"]!["UseNotifications"]! && store.Get("pc.guest") == "1", save["Settings"]!.ToJsonString());
        Check("옮기기: 예전 세이브는 그대로", Read("save.json") == old, "");

        // 새 폴더에 save.json만 복사해 온 사람: 포켓몬 이미지를 받기 전에 옮기게 됩니다.
        var noImage = JsonNode.Parse(old)!;
        foreach (var lead in new[] { noImage, noImage["Party"]![0]! }) (lead["SpeciesId"], lead["SpriteFileName"]) = (26, "p0026_Alola.bin");
        File.WriteAllText(PathOf("save.json"), noImage.ToJsonString());
        save = SaveOf(WebSaveStore.Open(new CloudAccount()));
        Check("옮기기: 이미지가 없어도 대표의 모습이 남음", (string?)save["SpriteForm"] == "Alola" && (int)save["SpeciesId"]! == 26 && save["Party"]!.AsArray().Count == 1, $"모습 '{save["SpriteForm"]}', 파티 {save["Party"]!.AsArray().Count}");

        // 로그인해 둔 사람: 마지막으로 맞춘 기록도 옮겨서, 어느 세이브를 쓸지 웹 화면이 바르게 정하게 함
        SettingsManager.Save(new GameSettings());
        string server = WebSaveConverter.ToWeb(old, """{ "Settings": { "RoamingPokemonCount": 2 }, "SurvivalBestScore": 77 }""");
        WebSaveStore Signed(string pcSave)
        {
            File.WriteAllText(PathOf("save.json"), pcSave);
            var account = SignedIn();
            (account.Data.Version, account.Data.ServerJson, account.Data.Baseline) = (5, server, WebSaveConverter.ToWeb(old, server));
            return WebSaveStore.Open(account);
        }
        store = Signed(old);
        Check("옮기기: 계정 칸으로 가고 서버 버전이 남음", store.Get("tamapoke.save") == null && store.Get("pc.guest") == null && store.Get($"tamapoke.cloud.version.{UID}") == "5" && (int)SaveOf(store, UID)["SurvivalBestScore"]! == 77, "");
        Check("옮기기: PC에서 안 바꾼 설정은 서버 것", (int)SaveOf(store, UID)["Settings"]!["RoamingPokemonCount"]! == 2, "");
        Check("옮기기: 맞춘 뒤로 안 바뀌었으면 같다고 적음", store.Get($"tamapoke.cloud.synced.{UID}") == store.Get(WebSaveStore.SaveKey(UID)), "");
        store = Signed(OldPet(33).SerializeForCloud());
        Check("옮기기: 맞춘 뒤로 바뀌었으면 다르다고 적음", store.Get($"tamapoke.cloud.synced.{UID}") != store.Get(WebSaveStore.SaveKey(UID)) && (int)SaveOf(store, UID)["Fullness"]! == 33, "");
        store = Signed(new PokemonState().SerializeForCloud());
        Check("옮기기: 진행한 것이 없으면 서버 세이브로 시작하게 비워 둠", store.Get(WebSaveStore.SaveKey(UID)) == null, "");
        CleanUp();

        File.WriteAllText(PathOf("save.json"), "{ 깨진 파일");
        store = WebSaveStore.Open(new CloudAccount());
        Check("옮기기: 예전 세이브가 깨졌으면 알리고 처음부터", store.Get("tamapoke.save") == null && store.Warning != null && !store.IsMovedFromPcSave, store.Warning ?? "");
        CleanUp();
    }

    static CloudAccount SignedIn()
    {
        var account = new CloudAccount();
        account.SignIn(new FirebaseSession(UID, "test@example.com", "id0", "refresh1", DateTime.UtcNow.AddHours(1)));
        return account;
    }

    // ==========================================
    // 바탕화면 산책
    // ==========================================
    static void WalkTests()
    {
        const string SAVE = """
        { "SpeciesId": 25, "SpriteForm": "Shiny", "AgeMinutes": 125, "HasMegaRing": true, "MegaStones": [], "Items": {},
          "Party": [ { "SpeciesId": 19, "SpriteForm": "Alola", "AgeMinutes": 60 }, { "SpeciesId": 4, "SpriteForm": "", "AgeMinutes": 60 } ],
          "Settings": { "RoamingPokemonCount": 2, "RoamingPetScale": 1.5 } }
        """;
        var party = WalkParty.Read(SAVE, out var settings);
        Check("산책: 대표부터 설정한 마릿수만", party.Select(w => w.Member.SpriteFileName).SequenceEqual(new[] { "p0025_Shiny.bin", "p0019_Alola.bin" }) && settings.RoamingPetScale == 1.5, string.Join(", ", party.Select(w => w.Member.SpriteFileName)));
        party = WalkParty.Read("""{ "SpeciesId": -1, "SpriteForm": "", "Items": {}, "Party": [ { "SpeciesId": 4, "SpriteForm": "", "AgeMinutes": 60 } ] }""", out _);
        Check("산책: 알은 빼고 파티만", party.Count == 1 && party[0].Member.SpeciesId == 4, $"{party.Count}마리");

        string Found(string id) => WalkParty.FindItem($"{ItemDex.Get(id).Name}을(를) 주웠어요!")?.Id ?? "없음";
        var ids = new[] { ItemDex.Potion, ItemDex.SuperPotion, ItemDex.HyperPotion, ItemDex.MonsterBall };
        Check("산책: 주운 아이템을 글에서 찾음 (상처약과 좋은상처약을 구분)", ids.All(id => Found(id) == id) && WalkParty.FindItem("날씨가 좋아요") == null, string.Join(", ", ids.Select(Found)));
    }

    // ==========================================
    // 그림과 글꼴
    // ==========================================
    sealed class Reply(Func<HttpRequestMessage, string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public readonly List<string> Asked = new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct);
            lock (Asked) Asked.Add($"{request.Method} {request.RequestUri}");
            return answer(request, body);
        }
    }

    static byte[] Png(int width, int height)
    {
        var pixels = Enumerable.Repeat((byte)255, width * height * 4).ToArray();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4)));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    static async Task ImageTests()
    {
        // 두 프레임짜리 서 있는 모션 하나만 있는 그림 파일과, 폼 목록(웹 화면 파일)이 없으면 만들어 둠
        const string SPRITE = "p0001_Shiny.bin";
        string forms = Path.Combine(WebFiles.Folder, "data", "forms.json"), bin = AppPaths.SpritePath(SPRITE);
        bool isFormsMade = !File.Exists(forms);
        if (isFormsMade)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(forms)!);
            File.WriteAllText(forms, """{ "1": { "Shiny": "0001/0000/0001" } }""");
        }
        Directory.CreateDirectory(AppPaths.SpriteFolder);
        byte[] sheet = Png(48, 40);
        using (var writer = new BinaryWriter(File.Create(bin)))
        {
            writer.Write(BinSpriteReader.FORMAT_V2_MARKER);
            writer.Write(8);
            for (int i = 0; i < 7; i++) for (int n = 0; n < 4; n++) writer.Write(0); // 빈 모션
            foreach (int number in new[] { 24, 40, 2, 10, 12, sheet.Length }) writer.Write(number);
            writer.Write(sheet);
        }

        bool isOnline = false;
        var server = new Reply((request, _) =>
        {
            if (!isOnline) throw new HttpRequestException("offline");
            return request.RequestUri!.AbsoluteUri.Contains("missing") ? new(HttpStatusCode.NotFound) : new(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes("받은 것")) };
        });
        WebImages.Http = new HttpClient(server);
        const string ROOT = "https://raw.githubusercontent.com/PMDCollab/SpriteCollab/abc/";
        var images = new WebImages();
        Task<(int Status, string Type, byte[] Body)> Get(string address) => images.GetAsync(new Uri(address), "test");

        var data = await Get($"{ROOT}sprite/0001/0000/0001/AnimData.xml");
        Check("그림: PC 그림 파일로 모션 목록을 만듦", data.Status == 200 && Encoding.UTF8.GetString(data.Body).Contains("<Name>M7</Name><Index>7</Index><FrameWidth>24</FrameWidth><FrameHeight>40</FrameHeight><Durations><Duration>10</Duration><Duration>12</Duration>"), data.Type);
        var strip = await Get($"{ROOT}sprite/0001/0000/0001/M7-Anim.png");
        var none = await Get($"{ROOT}sprite/0001/0000/0001/M3-Anim.png");
        Check("그림: 모션 그림은 그대로, 없는 모션은 없다고 답함", strip.Body.SequenceEqual(sheet) && strip.Type == "image/png" && none.Status == 404 && server.Asked.Count == 0, $"인터넷 요청 {server.Asked.Count}번");
        var face = await Get($"{ROOT}portrait/0001/0000/0001/Normal.png");
        var happy = await Get($"{ROOT}portrait/0001/0000/0001/Happy.png");
        Check("그림: 인터넷이 없으면 초상화는 얼굴을 잘라 씀", face.Status == 200 && BitmapDecoder.Create(new MemoryStream(face.Body), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0].PixelWidth == 40 && happy.Status == 404, "");
        Check("그림: 한 번 안 되면 잠시 다시 묻지 않음", server.Asked.Count == 1, $"{server.Asked.Count}번");

        isOnline = true;
        images = new WebImages();
        const string FONT = "https://fonts.googleapis.com/css2?family=Jua";
        var font = await Get(FONT);
        var missing = await Get("https://fonts.gstatic.com/missing.woff2");
        await Get("https://fonts.gstatic.com/missing.woff2");
        Check("글꼴: 인터넷이 되면 받아 옴", font is { Status: 200, Type: "text/css" } && missing.Status == 404 && server.Asked.Count == 3, $"{server.Asked.Count}번");
        isOnline = false;
        images = new WebImages();
        font = await Get(FONT);
        Check("글꼴: 받아 둔 것은 인터넷이 없어도 나옴", font.Status == 200 && Encoding.UTF8.GetString(font.Body) == "받은 것" && server.Asked.Count == 3, "");

        File.Delete(bin);
        if (isFormsMade) Directory.Delete(WebFiles.Folder, true);
    }

    // ==========================================
    // 웹판에 새로 들어온 포켓몬 받기 (가짜 저장소)
    // ==========================================
    static async Task NewSpriteTests()
    {
        const string WEB = "https://raw.githubusercontent.com/gomdolit-jeong/TamaPoke_Web/main/TamaPoke.Web/", ORIGINALS = "https://raw.githubusercontent.com/PMDCollab/SpriteCollab/";
        const string MOTIONS = """
        <AnimData><Anims>
          <Anim><Name>Walk</Name><Index>0</Index><FrameWidth>24</FrameWidth><FrameHeight>32</FrameHeight><Durations><Duration>8</Duration><Duration>10</Duration></Durations></Anim>
          <Anim><Name>Idle</Name><Index>7</Index><FrameWidth>24</FrameWidth><FrameHeight>40</FrameHeight><Durations><Duration>40</Duration></Durations></Anim>
          <Anim><Name>Rest</Name><Index>9</Index><CopyOf>Idle</CopyOf></Anim>
        </Anims></AnimData>
        """;
        string commit = new('a', 40), record = AppPaths.SpritePath("new_sprites.json"), temp = Path.Combine(AppContext.BaseDirectory, "WebData", "NewSprites");

        var web = new Dictionary<string, byte[]>(); // 주소 → 내용. 없으면 404
        string? cutAt = null;                       // 이 글자가 든 주소에서 인터넷이 끊김
        var server = new Reply((request, _) =>
        {
            string url = request.RequestUri!.AbsoluteUri;
            if (cutAt != null && url.Contains(cutAt)) throw new HttpRequestException("offline");
            return web.TryGetValue(url, out byte[]? body) ? new(HttpStatusCode.OK) { Content = new ByteArrayContent(body) } : new(HttpStatusCode.NotFound);
        });
        NewSprites.Http = WebImages.Http = new HttpClient(server);

        // 목록: 꺼진 번호와 모습들. 원본의 그림: 걷기는 여덟 방향, 서 있기는 한 방향
        static byte[] Bytes(string text) => Encoding.UTF8.GetBytes(text);
        static byte[] Species(params int[] off) => Bytes(JsonSerializer.Serialize(Enumerable.Range(1, GameConstants.MAX_POKEMON_ID + 5).Select(id => new { Id = id, DisplayName = $"{id}번", HasSprite = !off.Contains(id) })));
        void Draw(string folder)
        {
            string root = $"{ORIGINALS}{commit}/sprite/{folder}/";
            (web[root + "AnimData.xml"], web[root + "Walk-Anim.png"], web[root + "Idle-Anim.png"]) = (Bytes(MOTIONS), Png(48, 256), Png(24, 40));
        }
        void Publish(string forms, params int[] off)
        {
            web[WEB + "Sprites/SpriteLoader.cs"] = Bytes($"public const string RepoUrl = \"{ORIGINALS}{commit}\";");
            (web[WEB + "wwwroot/data/pokemon.json"], web[WEB + "wwwroot/data/forms.json"]) = (Species(off), Bytes(forms));
        }

        // 묶어 둔 목록에는 838~846번이 꺼져 있고, 나머지는 그림까지 있음
        int[] news = Enumerable.Range(838, 9).ToArray();
        string speciesList = Path.Combine(WebFiles.Folder, "data", "pokemon.json"), formList = Path.Combine(WebFiles.Folder, "data", "forms.json");
        var originals = new[] { speciesList, formList }.ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null);
        bool isFolderMade = !Directory.Exists(WebFiles.Folder);
        Directory.CreateDirectory(Path.GetDirectoryName(speciesList)!);
        void Bundle(string forms, params int[] off) { File.WriteAllBytes(speciesList, Species(off)); File.WriteAllText(formList, forms); }
        const string FORMS = """{"25":{"Shiny":"0025/0000/0001"}}""";
        Bundle(FORMS, news);
        var made = Enumerable.Range(1, GameConstants.MAX_POKEMON_ID).Except(news).Select(id => AppPaths.SpritePath($"p{id:D4}.bin")).Append(AppPaths.SpritePath("p0025_Shiny.bin")).Where(path => !File.Exists(path)).ToList();

        // 게임에 알려 주는 목록에서 새로 켜진 번호와 모습
        string Shown()
        {
            var added = NewSprites.ReadAdded();
            var on = JsonNode.Parse(NewSprites.ReadList("pokemon.json", added))!.AsArray().Where(row => (bool)row!["HasSprite"]! && news.Contains((int)row["Id"]!)).Select(row => row!["Id"]!.ToString());
            var forms = JsonNode.Parse(NewSprites.ReadList("forms.json", added))!.AsObject().Where(row => row.Key != "25").SelectMany(row => row.Value!.AsObject().Select(form => $"{row.Key}{form.Key}={form.Value}"));
            return string.Join(" ", on.Concat(forms));
        }
        bool IsMade(string file) => File.Exists(AppPaths.SpritePath(file));
        DateTime? CheckedAt() => File.Exists(record) ? JsonNode.Parse(File.ReadAllText(record))!["CheckedUtc"]?.GetValue<DateTime>() : null;
        void NextDay() { var state = JsonNode.Parse(File.ReadAllText(record))!; state["CheckedUtc"] = DateTime.UtcNow.AddHours(-25); File.WriteAllText(record, state.ToJsonString()); }
        async Task<List<string>> CheckNow() { int from = server.Asked.Count; await NewSprites.CheckAsync(); return server.Asked.Skip(from).ToList(); }

        try
        {
            Publish("""{"25":{"Shiny":"0025/0000/0001"},"838":{"Shiny":"0838/0000/0001"}}""", news[1..]);
            Draw("0838");
            Draw("0838/0000/0001");
            Check("새 포켓몬: 이미지를 아직 받지 않았으면 묻지 않음", (await CheckNow()).Count == 0 && Shown() == "", "");
            foreach (string path in made) File.WriteAllBytes(path, new byte[] { 0xFE, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0 }); // 모션이 없는 그림 파일
            _ = SpriteForms.IsUsable(838); // 그림 목록을 미리 읽어 둔 상태에서

            var asked = await CheckNow();
            Check("새 포켓몬: 새 번호와 모습만 고정 커밋에서 받아 켬", Shown() == "838 838Shiny=0838/0000/0001" && asked.Count == 9 && asked.Skip(3).All(url => url.Contains($"{commit}/sprite/0838/")) && SpriteForms.IsUsable(838), $"{Shown()}, 요청 {asked.Count}번");
            var frames = BinSpriteReader.LoadFramesFromBin(AppPaths.SpritePath("p0838_Shiny.bin"));
            Check("새 포켓몬: 산책 창도 읽을 수 있음", frames.Count == 10 && frames[0] is { FrameWidth: 24, FrameHeight: 32, Durations: [8, 10], Image.PixelHeight: 256 } && frames[9] is { FrameHeight: 40, Durations: [40] } && !Directory.Exists(temp), $"모션 {frames.Count}개");
            Check("새 포켓몬: 하루 안에는 다시 묻지 않음", (await CheckNow()).Count == 0, "");

            // 웹 화면은 예전 커밋의 주소로 물음. 받기 전에 물었을 때 없던 표정도 받은 뒤에는 나와야 함
            var images = new WebImages();
            web[$"{ORIGINALS}{commit}/portrait/0838/0000/0001/Happy.png"] = Bytes("새 얼굴");
            web[$"{ORIGINALS}old/portrait/0025/Happy.png"] = Bytes("예전 얼굴");
            async Task<string> Ask(string path) => Encoding.UTF8.GetString((await images.GetAsync(new Uri(ORIGINALS + "old/" + path), "test")).Body);
            string early = await Ask("portrait/0838/0000/0001/Happy.png");
            images.Added = NewSprites.ReadAdded();
            Check("새 포켓몬: 모션은 받아 둔 그림으로, 표정은 새 커밋에서", early == "" && (await Ask("sprite/0838/0000/0001/AnimData.xml")).Contains("<Name>M9</Name>") && await Ask("portrait/0838/0000/0001/Happy.png") == "새 얼굴" && await Ask("portrait/0025/Happy.png") == "예전 얼굴", "");

            // 다음 날: 쓸 수 없는 그림은 빼고 나머지만
            NextDay();
            commit = new('b', 40);
            Publish("""{"838":{"Shiny":"0838/0000/0001","../evil":"0838/0002","Far":"0838/../0001","Other":"0025/0003"},"844":{"Female":"0844/0000/0000/0002"}}""", 846);
            foreach (string folder in new[] { "0839", "0840", "0841", "0842", "0843", "0844", "0844/0000/0000/0002", "0845" }) Draw(folder);
            string root = $"{ORIGINALS}{commit}/sprite/";
            web.Remove(root + "0839/Walk-Anim.png");
            web[root + "0840/Idle-Anim.png"] = Png(24, 40)[..^20];
            web[root + "0841/Walk-Anim.png"] = Png(48, 64);
            web[root + "0842/AnimData.xml"] = Bytes("<html><body>로그인하세요<br></body></html>");
            web[root + "0843/Idle-Anim.png"][web[root + "0843/Idle-Anim.png"].AsSpan().IndexOf("IDAT"u8) + 4] ^= 0xFF; // 크기는 맞는데 그림이 깨짐
            web[root + "0845/AnimData.xml"] = Bytes(MOTIONS.Replace("<Index>7", "<Index>6"));
            asked = await CheckNow();
            Check("새 포켓몬: 없거나 깨졌거나 크기가 다른 그림은 켜지 않음", Shown() == "838 844 838Shiny=0838/0000/0001 844Female=0844/0000/0000/0002" && !news.Except(new[] { 838, 844 }).Any(id => IsMade($"p{id:D4}.bin")) && !Directory.Exists(temp) && CheckedAt() != null, Shown());
            Check("새 포켓몬: 이상한 이름과 모르는 번호는 묻지도 않음", !asked.Any(url => url.Contains("0002/A") && url.Contains("0838") || url.Contains("..") || url.Contains("0025") || url.Contains("/103")), $"요청 {asked.Count}번");

            // 받다가 끊김: 받은 것까지만 켜고, 다음 차례에 이어서
            NextDay();
            Draw("0840");
            Draw("0841");
            cutAt = "0841/Idle";
            await CheckNow();
            string half = Shown();
            bool isUnfinished = CheckedAt() < DateTime.UtcNow.AddHours(-24) && !IsMade("p0841.bin") && !Directory.Exists(temp);
            cutAt = "https://";
            asked = await CheckNow();
            Check("새 포켓몬: 인터넷이 없어도 받아 둔 것까지는 나옴", half.StartsWith("838 840 844 ") && isUnfinished && asked.Count == 1 && Shown() == half, half);
            cutAt = null;
            asked = await CheckNow();
            Check("새 포켓몬: 끊긴 것은 다음 차례에 이어서 받음", Shown().StartsWith("838 840 841 844 ") && !asked.Any(url => url.Contains("0840/")) && (await CheckNow()).Count == 0, $"{Shown()}, 요청 {asked.Count}번");

            // 목록의 모양이 바뀌면 그대로 두고 내일 다시
            NextDay();
            web[WEB + "wwwroot/data/pokemon.json"] = Bytes("""{"list":[]}""");
            half = Shown();
            Check("새 포켓몬: 모르는 모양의 목록이면 그대로 둠", (await CheckNow()).Count == 3 && Shown() == half && (await CheckNow()).Count == 0, "");

            // 프로그램을 업데이트해서 묶어 둔 목록이 새것이 됨. 그런데 그 가운데 842번은 그림이 없음
            NextDay();
            Draw("0842");
            Publish(FORMS, 839, 843, 845, 846);
            Bundle(FORMS, 839, 843, 845, 846);
            await CheckNow();
            Check("새 포켓몬: 업데이트한 뒤에는 묶어 둔 목록 그대로, 없는 그림만 받음", NewSprites.ReadAdded().Files.Count == 0 && NewSprites.ReadList("pokemon.json", NewSprites.ReadAdded()).SequenceEqual(File.ReadAllBytes(speciesList)) && IsMade("p0842.bin"), "");
        }
        finally
        {
            foreach (string path in made.Concat(news.SelectMany(AppPaths.GetSpriteForms)).Append(record)) File.Delete(path);
            foreach (var (path, bytes) in originals) if (bytes != null) File.WriteAllBytes(path, bytes); else File.Delete(path);
            if (isFolderMade) Directory.Delete(WebFiles.Folder, true);
            SpriteForms.ResetCache();
        }
    }

    // ==========================================
    // 로그인과 서버 요청 (가짜 서버)
    // ==========================================
    static async Task ServerTests()
    {
        string? data = null;
        int version = 0, stamp = 0, refreshes = 0, rejects = 0;
        bool isExpired = false, isOffline = false;
        var ranks = new Dictionary<string, JsonNode>();
        string Time() => $"2026-12-26T00:00:{stamp:00}Z";
        HttpResponseMessage Json(JsonNode node, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(node.ToJsonString(), Encoding.UTF8, "application/json") };
        HttpResponseMessage Failure(HttpStatusCode status) => Json(new JsonObject { ["error"] = status.ToString() }, status);

        var server = new Reply((request, body) =>
        {
            string url = request.RequestUri!.AbsoluteUri;
            if (isOffline) throw new HttpRequestException("offline");
            if (url.StartsWith("https://securetoken.googleapis.com/", StringComparison.Ordinal))
            {
                refreshes++;
                return isExpired ? Failure(HttpStatusCode.BadRequest) : Json(new JsonObject { ["user_id"] = UID, ["id_token"] = $"id{refreshes}", ["refresh_token"] = "refresh1", ["expires_in"] = "3600" });
            }
            if (url.Contains("/documents/saves/"))
                return data == null ? Failure(HttpStatusCode.NotFound) : Json(new JsonObject { ["name"] = "saves/" + UID, ["updateTime"] = Time(), ["fields"] = new JsonObject { ["data"] = new JsonObject { ["stringValue"] = data }, ["version"] = new JsonObject { ["integerValue"] = version.ToString() } } });
            if (url.EndsWith("documents:commit", StringComparison.Ordinal))
            {
                if (rejects > 0) { rejects--; return Failure(HttpStatusCode.Unauthorized); }
                var write = JsonNode.Parse(body)!["writes"]![0]!;
                string name = (string)write["update"]!["name"]!;
                var fields = write["update"]!["fields"]!;
                if (name.Contains("/players/")) { ranks[name] = fields.DeepClone(); return Json(new JsonObject()); }
                bool ok = write["currentDocument"]!["exists"] != null ? data == null : data != null && (string)write["currentDocument"]!["updateTime"]! == Time();
                if (!ok) return Json(new JsonObject { ["error"] = "FAILED_PRECONDITION" }, HttpStatusCode.BadRequest);
                (data, version, stamp) = ((string)fields["data"]!["stringValue"]!, int.Parse((string)fields["version"]!["integerValue"]!), stamp + 1);
                return Json(new JsonObject { ["writeResults"] = new JsonArray { new JsonObject { ["updateTime"] = Time() } }, ["commitTime"] = Time() });
            }
            if (url.Contains(":runQuery"))
                return Json(ranks.Count == 0 ? new JsonArray { new JsonObject { ["readTime"] = Time() } } : new JsonArray(ranks.Select(r => (JsonNode)new JsonObject { ["document"] = new JsonObject { ["name"] = r.Key, ["fields"] = r.Value.DeepClone() } }).ToArray()));
            return ranks.FirstOrDefault(r => url.Contains(r.Key)) is { Key: { } key, Value: { } value } ? Json(new JsonObject { ["name"] = key, ["fields"] = value.DeepClone() }) : Failure(HttpStatusCode.NotFound);
        });
        CloudApi.Http = new HttpClient(server);

        var cloud = new WebCloud(SignedIn());
        int expired = 0;
        cloud.SignInExpired += () => expired++;
        async Task<JsonNode> Call(string name, params object[] args) => JsonNode.Parse(await cloud.AnswerAsync(name, JsonSerializer.Serialize(args)))!;
        async Task<string> Value(string name, params object[] args) => (await Call(name, args))["value"]?.ToString() ?? "null";

        Check("서버: 로그인한 사람을 알려 줌", await Value("init") == UID && cloud.IsSignedIn, "");
        Check("서버: 세이브가 없으면 빈 글자", await Value("load") == "", "");
        Check("서버: 첫 저장은 1번째", await Value("save", "하나", 0) == "1" && data == "하나", $"{version}번째");
        int asked = server.Asked.Count;
        Check("서버: 이어서 저장할 때는 다시 읽지 않음", await Value("save", "둘", 1) == "2" && server.Asked.Count == asked + 1, $"요청 {server.Asked.Count - asked}번");
        Check("서버: 불러오기는 버전과 세이브", await Value("load") == "2\n둘", "");
        (data, version, stamp) = ("다른 기기", 5, stamp + 1);
        Check("서버: 다른 기기가 먼저 저장했으면 덮어쓰지 않음", await Value("save", "셋", 2) == "-5" && data == "다른 기기", $"{version}번째");
        rejects = 1;
        Check("서버: 로그인을 거부하면 새로 받아 다시 저장", await Value("save", "넷", 5) == "6" && refreshes == 1, $"다시 받음 {refreshes}번");

        // 순위표: 정수는 정수로, 배열과 참/거짓도 그대로 오가야 함
        const string RECORD = """{"nickname":"Ash","score":120,"shiny":true,"skills":[85,0],"rate":0.5}""";
        Check("순위표: 기록이 없으면 비어 있음", JsonNode.Parse(await Value("rankLoad", "survival", "2026-W52", 10)) is { } empty && empty["me"] == null && empty["top"]!.AsArray().Count == 0, "");
        await Call("rankSave", "survival", "2026-W52", RECORD, false);
        string stored = ranks.Values.First().ToJsonString(), top = await Value("rankTop", "survival", "2026-W52", 10);
        Check("순위표: 서버가 받는 모양으로 저장", stored.Contains("\"score\":{\"integerValue\":\"120\"}") && stored.Contains("\"rate\":{\"doubleValue\":0.5}"), stored);
        Check("순위표: 읽으면 처음 값 그대로", JsonNode.Parse(top)!["top"]![0] is { } first && (string)first["uid"]! == UID && (int)first["score"]! == 120 && (bool)first["shiny"]! && (int)first["skills"]![0]! == 85 && (double)first["rate"]! == 0.5, top);
        await Call("rankSave", "survival", "2026-W52", RECORD.Replace("120", "90"), true);
        bool isKept = ranks.Values.First().ToJsonString().Contains("\"120\"");
        await Call("rankSave", "survival", "2026-W52", RECORD.Replace("120", "150"), true);
        Check("순위표: 더 좋은 기록만 저장", isKept && ranks.Values.First().ToJsonString().Contains("\"150\""), "");

        // 대전: 예전 PC판에서 잡은 포켓몬은 유전자가 100인데 서버는 31까지만 받음
        ranks.Clear();
        string arena = $$"""{"uid":"{{UID}}","tag":"#AB12","skills":[85,0,0,0],"genes":[100,7,0,31],"shiny":false,"points":1000}""";
        int Writes() => server.Asked.Count(url => url.EndsWith("documents:commit", StringComparison.Ordinal));
        await Call("rankSave", "arena", "2026-W52", arena, false);
        string genes = string.Join(",", ranks.Values.Single()!["genes"]!["arrayValue"]!["values"]!.AsArray().Select(gene => (string)gene!["integerValue"]!));
        Check("순위표: 유전자는 서버가 받는 값으로 맞춰 올림", genes == "31,7,0,31", genes);
        int writes = Writes();
        bool isSame = await Value("rankSave", "arena", "2026-W52", arena, false) == "" && Writes() == writes;
        await Call("rankSave", "arena", "2026-W52", arena.Replace("1000", "1020"), false);
        Check("순위표: 바뀐 것이 있을 때만 다시 씀", isSame && Writes() == writes + 1 && ranks.Values.Single()!.ToJsonString().Contains("\"1020\""), $"쓰기 {Writes() - writes}번");

        isOffline = true;
        Check("서버: 인터넷이 안 되면 까닭을 돌려줌", (await Call("load"))["error"] != null && cloud.IsSignedIn, "");
        (isOffline, isExpired) = (false, true);
        cloud = new WebCloud(new CloudAccount()); // 다시 켠 것처럼
        cloud.SignInExpired += () => expired++;
        string failure = (await Call("load"))["error"]?.ToString() ?? "";
        await Call("save", "다섯", 6);
        Check("서버: 로그인이 만료되면 한 번만 알림", failure.Length > 0 && expired == 1 && data == "넷", $"{expired}번, {failure}");
        await Call("signOut");
        Check("서버: 로그아웃하면 기록을 지움", !cloud.IsSignedIn && !new CloudAccount().IsSignedIn, "");
    }
}
