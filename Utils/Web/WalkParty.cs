using System.Text.Json;
using System.Text.Json.Nodes;
using TamaPoke.Models;
using TamaPoke.Utils.Cloud;

namespace TamaPoke.Utils.Web
{
    // 바탕화면 산책에 데리고 나갈 포켓몬: 웹 화면의 세이브에서 대표와 파티를 읽어 PC판 산책 창(RoamingPet)이 쓰는 모양으로 바꿉니다.
    public static class WalkParty
    {
        public sealed record Walker(PartyMember Member, List<MegaFormInfo> MegaForms);

        // 대표부터 설정한 마릿수까지. 마릿수와 크기는 웹 설정 화면, 작업표시줄 모드는 PC 설정(트레이 메뉴)의 값을 씁니다.
        public static List<Walker> Read(string webSave, out GameSettings settings)
        {
            var pc = JsonNode.Parse(WebSaveConverter.ToPc(webSave, null))!;
            var web = JsonNode.Parse(webSave)!["Settings"];
            settings = new GameSettings
            {
                RoamingPokemonCount = web?["RoamingPokemonCount"]?.GetValue<int>() ?? 6,
                RoamingPetScale = web?["RoamingPetScale"]?.GetValue<double>() ?? 2.0,
                IsTaskbarMode = SettingsManager.Current.IsTaskbarMode,
            };

            var owner = new PokemonState
            {
                HasMegaRing = pc["HasMegaRing"]?.GetValue<bool>() ?? false,
                MegaStones = pc["MegaStones"]?.Deserialize<List<string>>() ?? new List<string>(),
            };
            var party = pc["Party"]?.Deserialize<List<PartyMember>>() ?? new List<PartyMember>();
            return party.Take(settings.RoamingPokemonCount).Select(member => new Walker(member, owner.GetUsableMegaForms(member.SpeciesId))).ToList();
        }

        // "OO을(를) 주웠어요!" 같은 글에서 아이템을 찾습니다. ("좋은상처약"에 "상처약"도 들어 있어서 긴 이름부터 봅니다)
        public static ItemDefinition? FindItem(string text) =>
            new[] { ItemDex.MonsterBall, ItemDex.Potion, ItemDex.SuperPotion, ItemDex.HyperPotion }.Select(ItemDex.Get).Append(ItemDex.MegaShard)
                .Where(item => item.Name.Length > 0 && text.Contains(item.Name)).OrderByDescending(item => item.Name.Length).FirstOrDefault();
    }
}
