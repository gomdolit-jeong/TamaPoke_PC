using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TamaPoke.Utils.Cloud
{
    // 순위표: {이름}/{시즌}/players/{uid} (웹판 js/cloud.js의 rank... 함수와 같음)
    // 이름은 arena(대전)·survival(서바이벌)·defense(디펜스), 시즌은 주 번호(2026-W52) 또는 역대(all)입니다.
    // 읽기는 로그인하지 않아도 되고, 쓰기는 본인 문서만 됩니다. 값은 서버 규칙(firestore.rules)이 다시 확인합니다.
    public static partial class CloudApi
    {
        private const string DOCUMENTS = $"projects/{PROJECT_ID}/databases/(default)/documents";

        // 순서를 정하는 값
        public static string RankField(string name) => name == "arena" ? "points" : "score";

        private static string SeasonPath(string name, string season) => $"{DOCUMENTS}/{Uri.EscapeDataString(name)}/{Uri.EscapeDataString(season)}";

        // 상위 limit명
        public static async Task<JsonArray> RankListAsync(string name, string season, int limit, CancellationToken ct)
        {
            var query = new JsonObject
            {
                ["structuredQuery"] = new JsonObject
                {
                    ["from"] = new JsonArray { new JsonObject { ["collectionId"] = "players" } },
                    ["orderBy"] = new JsonArray { new JsonObject { ["field"] = new JsonObject { ["fieldPath"] = RankField(name) }, ["direction"] = "DESCENDING" } },
                    ["limit"] = limit,
                },
            };
            var request = new HttpRequestMessage(HttpMethod.Post, $"https://firestore.googleapis.com/v1/{SeasonPath(name, season)}:runQuery?key={FIREBASE_API_KEY}")
            {
                Content = new StringContent(query.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            var rows = await SendAsync(request, ct, authFailure: false);
            var list = new JsonArray();
            foreach (var row in rows.AsArray())
                if (row?["document"] is JsonObject document) list.Add(RankEntry(document)); // 기록이 없으면 document가 없는 줄 하나만 옵니다.
            return list;
        }

        // 한 사람의 기록. 없으면 null
        public static async Task<JsonObject?> RankGetAsync(string name, string season, string uid, CancellationToken ct)
        {
            var request = new HttpRequestMessage(HttpMethod.Get, $"https://firestore.googleapis.com/v1/{SeasonPath(name, season)}/players/{Uri.EscapeDataString(uid)}?key={FIREBASE_API_KEY}");
            using var response = await Http.SendAsync(request, ct);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            return RankEntry((await ReadJsonAsync(response, ct, authFailure: false)).AsObject());
        }

        // 내 기록을 통째로 바꿉니다. 저장한 시각(updatedAt)은 서버가 적습니다.
        public static async Task RankSaveAsync(FirebaseSession session, string name, string season, JsonObject entry, CancellationToken ct)
        {
            var fields = new JsonObject();
            foreach (var (key, value) in entry)
                if (key != "uid") fields[key] = ToFirestore(value);
            var body = new JsonObject
            {
                ["writes"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["update"] = new JsonObject { ["name"] = $"{DOCUMENTS}/{name}/{season}/players/{session.Uid}", ["fields"] = fields },
                        ["updateTransforms"] = new JsonArray { new JsonObject { ["fieldPath"] = "updatedAt", ["setToServerValue"] = "REQUEST_TIME" } },
                    },
                },
            };
            var request = new HttpRequestMessage(HttpMethod.Post, $"https://firestore.googleapis.com/v1/{DOCUMENTS}:commit")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new("Bearer", session.IdToken);
            await SendAsync(request, ct, authFailure: false);
        }

        // 서버 문서 → {uid, 값...}
        private static JsonObject RankEntry(JsonObject document)
        {
            var entry = new JsonObject { ["uid"] = Required(document, "name").Split('/')[^1] };
            if (document["fields"] is JsonObject fields)
                foreach (var (key, value) in fields)
                    if (key != "updatedAt") entry[key] = FromFirestore(value);
            return entry;
        }

        // Firestore REST는 값마다 종류를 적습니다. 정수는 integerValue(글자)여야 서버 규칙의 "is int"를 통과합니다.
        private static JsonNode ToFirestore(JsonNode? value)
        {
            switch (value)
            {
                case JsonArray list: return new JsonObject { ["arrayValue"] = new JsonObject { ["values"] = new JsonArray(list.Select(v => ToFirestore(v)).ToArray()) } };
                case JsonObject map:
                    var fields = new JsonObject();
                    foreach (var (key, item) in map) fields[key] = ToFirestore(item);
                    return new JsonObject { ["mapValue"] = new JsonObject { ["fields"] = fields } };
            }
            switch (value?.GetValueKind())
            {
                case JsonValueKind.String: return new JsonObject { ["stringValue"] = value.GetValue<string>() };
                case JsonValueKind.True or JsonValueKind.False: return new JsonObject { ["booleanValue"] = value.GetValue<bool>() };
                case JsonValueKind.Number:
                    double number = value.Deserialize<double>();
                    return number % 1 == 0 ? new JsonObject { ["integerValue"] = ((long)number).ToString() } : new JsonObject { ["doubleValue"] = number };
                default: return new JsonObject { ["nullValue"] = null };
            }
        }

        private static JsonNode? FromFirestore(JsonNode? value)
        {
            if (value is not JsonObject { Count: > 0 } typed) return null;
            var (kind, content) = typed.First();
            switch (kind)
            {
                case "integerValue": return JsonNode.Parse(content!.GetValue<string>()); // 글자로 온 정수
                case "arrayValue": return new JsonArray((content?["values"] as JsonArray ?? new JsonArray()).Select(FromFirestore).ToArray());
                case "mapValue":
                    var map = new JsonObject();
                    if (content?["fields"] is JsonObject fields)
                        foreach (var (key, item) in fields) map[key] = FromFirestore(item);
                    return map;
                default: return content?.DeepClone(); // 글자, 참/거짓, 소수, 시각
            }
        }
    }
}
