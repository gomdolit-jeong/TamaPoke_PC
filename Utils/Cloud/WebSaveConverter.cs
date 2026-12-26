using System.Text.Json;
using System.Text.Json.Nodes;

namespace TamaPoke.Utils.Cloud
{
    // PC판 세이브(save.json)와 웹판 세이브(클라우드 saves/{uid}.data)를 서로 바꿉니다.
    // 한쪽에만 있는 값은 상대 세이브를 바탕(base)으로 깔아서 지킵니다. (웹의 생존 모드·대전 기록, PC의 가방 옛 이름 등)
    public static class WebSaveConverter
    {
        // 두 판에서 이름과 뜻이 같은 값. 그대로 옮깁니다.
        // IsMuted(소리)와 설정은 기기마다 따로 둡니다.
        public static readonly IReadOnlyList<string> SharedKeys = new[]
        {
            "SpeciesId", "Fullness", "Joy", "Energy", "Hygiene", "Weight", "Bond", "Poops", "CareMistakes", "MistakeCooldown", "NeglectTicks",
            "AgeMinutes", "IsSleeping", "BerryKnown", "IsFemale", "IsGenderless", "IsEvolutionPostponed", "IsFarewellPostponed",
            "LastEnd", "IsShiny", "UnlockedPokemon", "Medals", "Streak", "LastPlayedDate", "Ceremony",
            "TrAtk", "TrDef", "TrSpeed", "Genes", "Skills",
            "GymBadges", "HasMegaRing", "MegaShards", "MegaStones",
            "GameHighScore", "CatchHighScore", "MemoHighScore", "CleanHighScore",
            "Daily", // 하루 보상 횟수. PC → 웹일 때는 덮어쓰지 않고 합칩니다. (MergeDaily)
        };

        // 파티 멤버에서 두 판이 같은 값 (모습은 따로 바꿉니다)
        private static readonly string[] MemberKeys =
        {
            "SpeciesId", "IsShiny", "AgeMinutes", "IsFemale", "IsGenderless", "TrAtk", "TrDef", "TrSpeed",
            "Fullness", "Joy", "Energy", "Hygiene", "Bond", "Weight", "CareMistakes", "BerryKnown", "IsEvolutionPostponed",
            "Medals", "Skills", "Genes",
        };

        private const int MINUTES_PER_LEVEL = 60; // 두 판 모두 1시간에 1레벨
        private const string EGG_FILE = "p0000.bin";

        // 이별/가출/놔주기 연출 중이면 대표 포켓몬은 이미 파티를 떠난 것으로 봅니다.
        private static bool IsLeaving(int ceremony) => ceremony is >= 1 and <= 3;

        // ===== PC → 웹 =====
        // baseWebJson: 서버에 있던 웹 세이브(없으면 null). 웹에만 있는 값은 여기서 그대로 가져갑니다.
        public static string ToWeb(string pcJson, string? baseWebJson)
        {
            var pc = Parse(pcJson) ?? throw new JsonException("PC 세이브를 읽을 수 없습니다.");
            var web = (baseWebJson != null ? Parse(baseWebJson) : null) ?? new JsonObject { ["SaveVersion"] = 1 };

            int oldSpecies = GetInt(web, "SpeciesId", int.MinValue);
            int oldAge = GetInt(web, "AgeMinutes", int.MinValue);
            string oldForm = web["SpriteForm"]?.GetValue<string>() ?? "";
            var daily = MergeDaily(web["Daily"] as JsonObject, pc["Daily"] as JsonObject);

            foreach (var key in SharedKeys) CopyIfPresent(pc, web, key);
            if (daily != null) web["Daily"] = daily;

            int species = GetInt(web, "SpeciesId", -1);
            string form = FormFromFile(pc["SpriteFileName"]?.GetValue<string>(), species);
            // 예전 버전은 PC에 이미지가 없으면 알 이미지 이름을 저장했습니다. 같은 포켓몬이면 웹 쪽 모습을 그대로 둡니다.
            // 처음 올리는 포켓몬이면 이로치 여부만이라도 살립니다.
            if (form.Length == 0 && species > 0 && IsEggFile(pc["SpriteFileName"]?.GetValue<string>()))
                form = species == oldSpecies ? oldForm : (pc["IsShiny"] is JsonValue shiny && shiny.TryGetValue(out bool isShiny) && isShiny ? "Shiny" : "");
            web["SpriteForm"] = form;

            // PC에 없는 진행 값: 포켓몬이 바뀌었거나 나이가 달라졌으면 처음 값으로 둡니다.
            if (species != oldSpecies) { web["EvolvedFromSpeciesId"] = 0; web["EggTaps"] = 0; }
            if (species != oldSpecies || GetInt(web, "AgeMinutes", 0) != oldAge) web["AgeSeconds"] = 0;
            web["CeremonyElapsedMs"] = 0;

            // 파티: PC는 대표가 Party[0]에 있고, 웹은 대표를 파티에 넣지 않습니다.
            var party = new JsonArray();
            if (pc["Party"] is JsonArray pcParty)
            {
                for (int i = 0; i < pcParty.Count; i++)
                {
                    if (pcParty[i] is not JsonObject member) continue;
                    if (i == 0 && IsLeader(member, pc)) continue;
                    party.Add(MemberToWeb(member));
                }
            }
            web["Party"] = party;

            // 가방: PC는 [{ItemId, Quantity}], 웹은 {아이템: 개수}
            if (pc["Inventory"] is JsonArray inventory)
            {
                var items = new JsonObject();
                foreach (var node in inventory)
                {
                    string? id = node?["ItemId"]?.GetValue<string>();
                    if (string.IsNullOrEmpty(id)) continue;
                    items[id] = GetInt(node!.AsObject(), "Quantity", 0) + (items[id] is JsonValue v ? v.GetValue<int>() : 0);
                }
                web["Items"] = items;
            }

            return web.ToJsonString();
        }

        // ===== 웹 → PC =====
        // basePcJson: 지금 PC 세이브(없으면 null). PC에만 있는 값은 여기서 그대로 가져갑니다.
        public static string ToPc(string webJson, string? basePcJson)
        {
            var web = Parse(webJson) ?? throw new JsonException("웹 세이브를 읽을 수 없습니다.");
            var pc = (basePcJson != null ? Parse(basePcJson) : null) ?? new JsonObject();

            foreach (var key in SharedKeys) CopyIfPresent(web, pc, key);

            int species = GetInt(pc, "SpeciesId", -1);
            pc["SpriteFileName"] = FileFromForm(species, web["SpriteForm"]?.GetValue<string>());

            var party = new JsonArray();
            // 대표 포켓몬을 Party[0]에 넣습니다. 알이거나 떠나는 중이면 넣지 않습니다.
            if (species > 0 && !IsLeaving(GetInt(pc, "Ceremony", 0)))
                party.Add(MemberToPc(LeaderAsWebMember(web)));
            if (web["Party"] is JsonArray webParty)
            {
                foreach (var node in webParty)
                    if (node is JsonObject member) party.Add(MemberToPc(member));
            }
            pc["Party"] = party;

            if (web["Items"] is JsonObject items)
            {
                var inventory = new JsonArray();
                foreach (var (id, count) in items)
                {
                    if (count is JsonValue value && value.TryGetValue(out int quantity))
                        inventory.Add(new JsonObject { ["ItemId"] = id, ["Quantity"] = quantity });
                }
                pc["Inventory"] = inventory;
            }

            return pc.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }

        // 웹 세이브 요약 (충돌 안내용): 도감 번호, 레벨, 파티 수(대표 포함)
        public static (int SpeciesId, int Level, int PartyCount) Summarize(string webJson)
        {
            var web = Parse(webJson);
            if (web == null) return (-1, 0, 0);
            int species = GetInt(web, "SpeciesId", -1);
            int party = (web["Party"] as JsonArray)?.Count ?? 0;
            return (species, 1 + GetInt(web, "AgeMinutes", 0) / MINUTES_PER_LEVEL, party + (species > 0 ? 1 : 0));
        }

        // 진행한 것이 없는 세이브인지 (웹판 HasNoProgress와 같은 기준)
        public static bool HasNoProgress(string webJson)
        {
            var web = Parse(webJson);
            if (web == null) return true;
            return GetInt(web, "SpeciesId", -1) <= 0
                && ((web["UnlockedPokemon"] as JsonArray)?.Count ?? 0) == 0
                && ((web["Party"] as JsonArray)?.Count ?? 0) == 0;
        }

        // ===== 모습: p0025_Shiny_Female.bin ↔ "Shiny_Female" =====
        public static string FormFromFile(string? fileName, int speciesId)
        {
            if (string.IsNullOrEmpty(fileName) || speciesId <= 0) return "";
            string stem = fileName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) ? fileName[..^4] : fileName;
            string prefix = $"p{speciesId:D4}_";
            return stem.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? stem[prefix.Length..] : "";
        }

        public static string FileFromForm(int speciesId, string? form)
        {
            if (speciesId <= 0) return EGG_FILE;
            return string.IsNullOrEmpty(form) ? $"p{speciesId:D4}.bin" : $"p{speciesId:D4}_{form}.bin";
        }

        private static bool IsEggFile(string? fileName) => string.IsNullOrEmpty(fileName) || fileName.Equals(EGG_FILE, StringComparison.OrdinalIgnoreCase);

        // ===== 파티 멤버 =====
        private static JsonObject MemberToWeb(JsonObject pc)
        {
            var web = new JsonObject();
            foreach (var key in MemberKeys) CopyIfPresent(pc, web, key);
            web["SpriteForm"] = FormFromFile(pc["SpriteFileName"]?.GetValue<string>(), GetInt(pc, "SpeciesId", 0));
            return web;
        }

        private static JsonObject MemberToPc(JsonObject web)
        {
            var pc = new JsonObject();
            int species = GetInt(web, "SpeciesId", 0);
            pc["SpeciesId"] = species;
            pc["Name"] = "";
            pc["SpriteFileName"] = FileFromForm(species, web["SpriteForm"]?.GetValue<string>());
            pc["Level"] = 1 + GetInt(web, "AgeMinutes", 0) / MINUTES_PER_LEVEL;
            foreach (var key in MemberKeys) CopyIfPresent(web, pc, key);
            return pc;
        }

        // 웹 세이브의 대표 포켓몬을 파티 멤버 모양으로 만듭니다.
        private static JsonObject LeaderAsWebMember(JsonObject web)
        {
            var member = new JsonObject();
            foreach (var key in MemberKeys) CopyIfPresent(web, member, key);
            member["SpriteForm"] = web["SpriteForm"]?.GetValue<string>() ?? "";
            return member;
        }

        // PC 세이브의 Party[0]이 대표 포켓몬인지 (PC RepairLeaderSlot과 같은 기준: 도감 번호, 모습, 유전자)
        private static bool IsLeader(JsonObject member, JsonObject pc)
        {
            if (IsLeaving(GetInt(pc, "Ceremony", 0)) || GetInt(pc, "SpeciesId", -1) <= 0) return false;
            return GetInt(member, "SpeciesId", 0) == GetInt(pc, "SpeciesId", -1)
                && member["SpriteFileName"]?.GetValue<string>() == pc["SpriteFileName"]?.GetValue<string>()
                && JsonNode.DeepEquals(member["Genes"], pc["Genes"]);
        }

        // ===== 하루 보상 횟수 =====
        // 서버에 있던 횟수와 PC의 횟수를 합칩니다. 날짜가 늦은 쪽을 쓰고, 같은 날이면 항목마다 큰 값을 씁니다.
        // (PC에서 올릴 때 웹에서 오늘 받은 횟수가 지워져, 같은 보상을 또 받는 일이 없게)
        private static JsonObject? MergeDaily(JsonObject? server, JsonObject? pc)
        {
            if (server == null || pc == null) return (server ?? pc)?.DeepClone().AsObject();

            int order = string.CompareOrdinal(GetText(pc, "Date"), GetText(server, "Date")); // "2026-12-26" 모양이라 글자 순서가 날짜 순서와 같음
            if (order != 0) return (order > 0 ? pc : server).DeepClone().AsObject();

            var merged = server.DeepClone().AsObject();
            if (pc["Counts"] is not JsonObject mine) return merged;
            if (merged["Counts"] is not JsonObject counts) { counts = new JsonObject(); merged["Counts"] = counts; }
            foreach (var key in mine.Select(c => c.Key))
                counts[key] = Math.Max(GetInt(counts, key, 0), GetInt(mine, key, 0));
            return merged;
        }

        // ===== 공통 =====
        private static JsonObject? Parse(string json)
        {
            try { return JsonNode.Parse(json) as JsonObject; }
            catch (JsonException) { return null; }
        }

        private static void CopyIfPresent(JsonObject from, JsonObject to, string key)
        {
            if (from.TryGetPropertyValue(key, out var value)) to[key] = value?.DeepClone();
        }

        private static int GetInt(JsonObject obj, string key, int fallback) =>
            obj[key] is JsonValue value && value.TryGetValue(out int result) ? result : fallback;

        private static string GetText(JsonObject obj, string key) =>
            obj[key] is JsonValue value && value.TryGetValue(out string? text) ? text : "";
    }
}
