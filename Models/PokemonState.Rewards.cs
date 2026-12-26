using System.Text.Json.Serialization;
using TamaPoke.Utils;

namespace TamaPoke.Models
{
    // 이름은 하루 첫 판 선물의 열쇠("game.Ball" 등)로도 씁니다. 클라우드 세이브를 같이 쓰므로 웹판과 같아야 합니다.
    public enum MiniGame { Ball, Catch, Memo, Clean }

    // 오늘 받은 보상의 횟수. 날짜가 바뀌면 비웁니다.
    public sealed class DailyRewards
    {
        public DateOnly Date { get; set; }
        public Dictionary<string, int> Counts { get; set; } = new();
    }

    // 놀이 보상의 하루 상한. 규칙과 열쇠 이름은 웹판 PokemonState.Rewards.cs와 같습니다. (PC와 웹에서 받은 횟수를 합쳐서 셉니다)
    // 알을 새로 받아도(PrepareNewEgg) 가방처럼 그대로 남습니다.
    public partial class PokemonState
    {
        #region 하루 보상 (Daily Rewards)
        public const int DAILY_SHARDS = 3;        // 놀이마다 하루에 얻는 메가스톤 조각 (산책과 체육관 첫 승은 따로)
        public const int DAILY_GYM_REMATCHES = 3; // 고급상처약과 조각을 주는 체육관 재도전

        private const string GYM = "gym", WILD = "wild";

        // 상자 하나에서 나오는 물건과 무게
        private static readonly (string Item, int Weight)[] PotionBox =
        {
            (ItemDex.Potion, 55), (ItemDex.MonsterBall, 25), (ItemDex.SuperPotion, 15), (ItemDex.HyperPotion, 5),
        };

        // 저장되는 값
        public DailyRewards Daily { get; set; } = new();

        // 오늘 횟수. 시계를 되돌려 다시 받지 못하게 날짜는 앞으로만 갑니다. (시계가 이틀 넘게 앞서 있던 세이브는 횟수를 둔 채 오늘로 맞춤)
        private Dictionary<string, int> TodayCounts()
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            if (today > Daily.Date) Daily = new DailyRewards { Date = today };
            else if (today < Daily.Date.AddDays(-1)) Daily.Date = today;
            return Daily.Counts;
        }

        // 하루 limit번 가운데 오늘 남은 횟수
        public int DailyLeft(string key, int limit) => Math.Max(0, limit - TodayCounts().GetValueOrDefault(key));

        // 남은 횟수가 있으면 하나 쓰고 true
        private bool TakeDaily(string key, int limit)
        {
            if (DailyLeft(key, limit) == 0) return false;
            Daily.Counts[key] = Daily.Counts.GetValueOrDefault(key) + 1;
            Save();
            return true;
        }

        // 체육관 재도전 보상이 오늘 몇 번 남았는지 (화면 안내용)
        [JsonIgnore] public int GymRewardsLeft => DailyLeft(GYM, DAILY_GYM_REMATCHES);

        // 미니게임의 오늘 첫 판 상자가 남았는지
        public bool HasGameGift(MiniGame game) => DailyLeft($"game.{game}", 1) > 0;
        [JsonIgnore] public bool HasBallGift => HasGameGift(MiniGame.Ball);
        [JsonIgnore] public bool HasCatchGift => HasGameGift(MiniGame.Catch);
        [JsonIgnore] public bool HasMemoGift => HasGameGift(MiniGame.Memo);
        [JsonIgnore] public bool HasCleanGift => HasGameGift(MiniGame.Clean);

        // 놀기 메뉴를 열 때마다 다시 봅니다. (날짜가 바뀌었거나 방금 받았을 수 있음)
        private void RefreshGameGifts()
        {
            OnPropertyChanged(nameof(HasBallGift)); OnPropertyChanged(nameof(HasCatchGift));
            OnPropertyChanged(nameof(HasMemoGift)); OnPropertyChanged(nameof(HasCleanGift));
        }

        // 놀이에서 얻는 메가스톤 조각 하나. 하루 상한을 다 채웠거나 받을 수 없으면 null입니다.
        private string? GiveDailyShard(string game, Random rand)
        {
            if (DailyLeft($"shard.{game}", DAILY_SHARDS) == 0 || GiveMegaShards(1, rand) is not { } message) return null;
            TakeDaily($"shard.{game}", DAILY_SHARDS);
            return message;
        }

        // 물건을 주고 "몬스터볼 3개, 상처약 2개"처럼 한 줄로 돌려줍니다.
        private string GiveItems(IEnumerable<(string Item, int Count)> items)
        {
            var given = items.ToList();
            foreach (var (item, count) in given) AddItem(item, count);
            return string.Join(", ", given.Select(i => Loc.F("reward.count", ItemDex.Get(i.Item).Name, i.Count)));
        }

        // 상자를 count개 열어 나온 물건을 종류마다 묶어 줍니다.
        private string OpenBoxes(int count, (string Item, int Weight)[] table)
        {
            var found = Enumerable.Range(0, count).Select(_ => PickItem(table)).ToList();
            return GiveItems(table.Select(t => (t.Item, Count: found.Count(id => id == t.Item))).Where(i => i.Count > 0));
        }

        private static string PickItem((string Item, int Weight)[] table)
        {
            int roll = Random.Shared.Next(table.Sum(x => x.Weight));
            foreach (var (item, weight) in table)
            {
                if (roll < weight) return item;
                roll -= weight;
            }
            return table[^1].Item;
        }
        #endregion
    }
}
