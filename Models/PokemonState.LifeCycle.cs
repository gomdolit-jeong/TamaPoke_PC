using System.IO;
using System.Text.Json.Serialization;
using System.Windows.Threading;
using TamaPoke.Utils;

namespace TamaPoke.Models
{
    public partial class PokemonState
    {
        #region 생애 주기 (Life Cycle)

        private string _spriteFileName = "p0000.bin";

        // 세이브에는 이미지가 아직 없어도 원래 모습을 적습니다. (아래 SpriteFileName은 화면용이라, 이미지가 없으면 알을 돌려줍니다)
        [JsonInclude, JsonPropertyName(nameof(SpriteFileName))]
        private string SavedSpriteFileName { get => _spriteFileName; set => SpriteFileName = value; }

        [JsonIgnore]
        public string SpriteFileName
        {
            get
            {
                string fullPath = AppPaths.SpritePath(_spriteFileName);

                if (!File.Exists(fullPath))
                {
                    return "p0000.bin";
                }

                return _spriteFileName;
            }
            set
            {
                if (SetProperty(ref _spriteFileName, value))
                {
                    _animationFrames = null;
                    _currentActionId = -1;

                    OnPropertyChanged(nameof(FormDescription));
                    OnPropertyChanged(nameof(Type1));
                    OnPropertyChanged(nameof(Type2));
                    OnPropertyChanged(nameof(HasType2));
                    OnPropertyChanged(nameof(Name));
                }
            }
        }

        // ==========================================
        // 🌟 진화 테이블 시스템
        // ==========================================
        public static Dictionary<int, (int EvolveLevel, int[] NextSpeciesIds)> DexTable { get; private set; } = new();

        public static void InitializeEvolutionTable()
        {
            DexTable.Clear();

            foreach (var p in PokemonDex.AllPokemons)
            {
                if (p.EvolveTo > 0)
                {
                    int safeEvolveLevel = p.EvolveLevel > 0 ? p.EvolveLevel : 36;
                    DexTable[p.Id] = (safeEvolveLevel, new int[] { p.EvolveTo });
                }
            }

            DexTable[44] = (36, new int[] { 45, 182 });
            DexTable[61] = (36, new int[] { 62, 186 });
            DexTable[79] = (37, new int[] { 80, 199 });
            DexTable[133] = (30, new int[] { 134, 135, 136, 196, 197, 470, 471, 700 });
            DexTable[236] = (20, new int[] { 106, 107, 237 });
            DexTable[265] = (7, new int[] { 266, 268 });
            DexTable[281] = (30, new int[] { 282, 475 });
            DexTable[290] = (20, new int[] { 291, 292 });
            DexTable[361] = (42, new int[] { 362, 478 });
            DexTable[366] = (30, new int[] { 367, 368 });
            DexTable[412] = (20, new int[] { 413, 414 });
            DexTable[415] = (21, new int[] { 416 });

            DexTable[52] = (28, new int[] { 53, 863 });
            DexTable[123] = (40, new int[] { 212, 900 });
            DexTable[439] = (18, new int[] { 122, 866 });
            DexTable[562] = (34, new int[] { 563, 867 });
            DexTable[790] = (53, new int[] { 791, 792 });
            DexTable[840] = (30, new int[] { 841, 842, 1011 });
            DexTable[935] = (30, new int[] { 936, 937 });
            DexTable[194] = (20, new int[] { 195, 980 });
            DexTable[215] = (28, new int[] { 461, 903 });
        }

        // ==========================================
        // 🌟 알 부화 (탄생) 로직
        // ==========================================

        public void Hatch()
        {
            _overrideName = null;
            _overrideLevel = null;

            Random rand = new Random();

            SpeciesId = DetermineHatchSpecies(rand);
            (IsGenderless, IsFemale) = PokemonDex.RollGender(SpeciesId, rand);
            ApplyShinyAndSprite(rand);
            ResetNewbornStats(rand);
            RegisterToPartyAndDex();

            RefreshPokedex();
            Save();

            OnPropertyChanged(nameof(Name));
            CheckStateAndAnimate();
        }

        #region Hatch() 헬퍼 메서드 모음

        private int DetermineHatchSpecies(Random rand)
        {
            if (DexTable.Count == 0) InitializeEvolutionTable();

            var allEvolvedIds = new HashSet<int>();

            void CollectEvolutions(int currentId)
            {
                if (DexTable.TryGetValue(currentId, out var data))
                {
                    foreach (int nextId in data.NextSpeciesIds)
                    {
                        if (allEvolvedIds.Add(nextId)) CollectEvolutions(nextId);
                    }
                }
            }

            foreach (var rootId in DexTable.Keys) CollectEvolutions(rootId);

            var baseSpeciesIds = PokemonDex.AllPokemons
                .Where(p => IsInSelectedGenerations(p.Id)
                            && !allEvolvedIds.Contains(p.Id)
                            && !LegendaryIds.Contains(p.Id)
                            && SpriteForms.IsUsable(p.Id))
                .Select(p => p.Id)
                .ToList();

            // 전설은 야생에서 얻기 힘들어서 부화로 드물게 나옵니다. (선택한 세대의 전설만)
            if (RegisteredCount >= GameConstants.LEGENDARY_HATCH_MIN_DEX && rand.Next(100) < GameConstants.LEGENDARY_HATCH_CHANCE_PERCENT)
            {
                var validLegendaries = LegendaryIds.Where(id => IsInSelectedGenerations(id) && SpriteForms.IsUsable(id)).ToArray();
                if (validLegendaries.Length > 0)
                {
                    return validLegendaries[rand.Next(validLegendaries.Length)];
                }
            }

            return baseSpeciesIds.Count > 0 ? baseSpeciesIds[rand.Next(baseSpeciesIds.Count)] : 1;
        }

        private void ApplyShinyAndSprite(Random rand)
        {
            int shinyBase = (LastEnd == 1 ? GameConstants.SHINY_ODDS_AFTER_FAREWELL : GameConstants.SHINY_ODDS_DEFAULT) - CareBonus();
            if (shinyBase < GameConstants.SHINY_ODDS_MIN) shinyBase = GameConstants.SHINY_ODDS_MIN;
            IsShiny = (rand.Next(shinyBase) == 0);

            Directory.CreateDirectory(AppPaths.SpriteFolder);
            string[] allForms = AppPaths.GetSpriteForms(SpeciesId);
            if (allForms.Length == 0)
            {
                SpriteFileName = "p0000.bin";
                return;
            }

            string baseFileName = SpriteForms.BaseFileName(SpeciesId);
            SpriteFileName = SpriteForms.ApplyVariants(allForms, SpriteForms.PickBaseForm(SpeciesId, allForms, rand), IsShiny, IsFemale);

            if (SpriteFileName.ToLower().Contains("shiny") && Settings.UseTrayNotifications)
            {
                TrayNotificationRequested?.Invoke(Loc.T("notify.shiny.title"), Loc.T("notify.shiny.message"));
            }
            else if (SpriteFileName != baseFileName && !SpriteFileName.ToLower().Contains("female") && Settings.UseTrayNotifications)
            {
                TrayNotificationRequested?.Invoke(Loc.T("notify.special.title"), Loc.T("notify.special.message"));
            }
        }

        private void ResetNewbornStats(Random rand)
        {
            Genes = new PokemonGene
            {
                HpGene = rand.Next(0, 32),
                AtkGene = rand.Next(0, 32),
                DefGene = rand.Next(0, 32),
                SpeGene = rand.Next(0, 32)
            };

            for (int i = 0; i < 4; i++) Skills[i] = 0;
            RelearnFromLevel();

            BerryKnown = false;
            NeglectTicks = 0;
            _ageSeconds = 0;
            AgeMinutes = 0;

            ResetPosition();

            IsEvolutionPostponed = false;
            IsFarewellPostponed = false;
            Ceremony = 0;

            Fullness = 80;
            Joy = 80;
            Energy = 100;
            Hygiene = 100;
        }

        private void RegisterToPartyAndDex()
        {
            if (SpeciesId > 0 && !UnlockedPokemon.Contains(SpeciesId))
            {
                UnlockedPokemon.Add(SpeciesId);
                UnlockedPokemon.Sort();
                OnPropertyChanged(nameof(RegisteredCount));
            }

            // 새로 태어난 포켓몬은 메인이므로 항상 Party[0]에 들어갑니다.
            InsertNewLeader(CreatePartyMemberSnapshot());
        }

        #endregion

        // ==========================================
        // 🌟 진화 로직
        // ==========================================
        public async void StartEvolutionCeremony()
        {
            if (IsCeremony || IsEgg || IsSleeping || IsAnyMiniGameOpen || IsProfileOpen || IsBattleOpen) return;
            if (IsFinalEvolution || !CanEvolveNow) return;

            Ceremony = 4;
            IsEvolutionPostponed = false;

            string oldName = Name;
            ResetPosition();

            EvolutionMessage = Loc.T("evolve.what");
            PlayTempAction(17, 90);
            CheckStateAndAnimate();
            await Task.Delay(1500);

            EvolutionMessage = Loc.F("evolve.happening", oldName);
            IsEvolvingFlash = true;
            PosY = -20;
            CheckStateAndAnimate();
            await Task.Delay(3000);

            IsEvolvingFlash = false;
            PosY = 0;

            ExecuteActualEvolve();

            PlayTempAction(10, 60);
            CheckStateAndAnimate();

            EvolutionMessage = Loc.F("evolve.done", oldName, Name);
            await Task.Delay(3500);

            Ceremony = 0;
            EvolutionMessage = "";
        }

        private void ExecuteActualEvolve()
        {
            int[] possibleNextForms = GetEvolutionTargets();
            int nextSpeciesId = -1;

            if (possibleNextForms != null && possibleNextForms.Length > 0)
            {
                int randomIndex = new Random().Next(possibleNextForms.Length);
                nextSpeciesId = possibleNextForms[randomIndex];
            }

            if (nextSpeciesId == -1) return;

            SpeciesId = nextSpeciesId;

            RefreshSpriteFileName();
            ReloadSprite();

            _overrideName = null;
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(FormDescription));

            IsEvolutionPostponed = false;
            ResetPosition();

            if (SpeciesId > 0 && !UnlockedPokemon.Contains(SpeciesId))
            {
                UnlockedPokemon.Add(SpeciesId);
                UnlockedPokemon.Sort();
                OnPropertyChanged(nameof(RegisteredCount));
            }
            RefreshPokedex();

            PlayerHp = CombatMaxHp;
            SyncMainToLeader();
            Save();
        }

        // 이미지가 있는 진화 후보만 돌려줍니다. (이미지가 없는 포켓몬으로는 진화하지 않습니다)
        private int[] GetEvolutionTargets() =>
            DexTable.TryGetValue(SpeciesId, out var data) ? data.NextSpeciesIds.Where(SpriteForms.IsUsable).ToArray() : Array.Empty<int>();

        public void RefreshSpriteFileName()
        {
            Directory.CreateDirectory(AppPaths.SpriteFolder);
            string[] allForms = AppPaths.GetSpriteForms(SpeciesId);
            SpriteFileName = allForms.Length == 0
                ? "p0000.bin"
                : SpriteForms.ApplyVariants(allForms, SpriteForms.BaseFileName(SpeciesId), IsShiny, IsFemale);
        }

        // ==========================================
        // 🌟 새 게임 (알) 강제 준비
        // ==========================================
        public void PrepareNewEgg()
        {
            SpeciesId = -1; EggTaps = 0; _ageSeconds = 0; AgeMinutes = 0;
            _overrideName = null;
            _overrideLevel = null;

            Fullness = 80; Joy = 80; Energy = 80; Hygiene = 100;
            Poops = 0; Weight = 0; CareMistakes = 0; MistakeCooldown = 0; Bond = 0; NeglectTicks = 0;
            IsSleeping = false; IsShiny = false; IsFemale = false; IsGenderless = false; Genes = new PokemonGene(); BerryKnown = false;
            Ceremony = 0; IsEvolutionPostponed = false; IsFarewellPostponed = false;

            IsBallGameOpen = false; IsCatchGameOpen = false; IsMemoGameOpen = false; IsCleanGameOpen = false;
            IsBattleOpen = false; IsAttackMenuOpen = false; IsBattleResolved = false; IsCatchOffered = false;

            IsPartyOpen = false;
            IsSwapMode = false;
            _pendingRetiree = null;

            // 이전 포켓몬 기준으로 열려 있던 창/메뉴를 모두 닫습니다.
            IsProfileOpen = false; IsDexOpen = false; IsInventoryOpen = false; IsFeedMenuOpen = false; IsPlayMenuOpen = false;
            IsBattleInventoryOpen = false; IsGymConfirmOpen = false;
            IsSkillLearnMenuOpen = false; IsSkillReplaceMenuOpen = false; RecommendedSkill1 = null; RecommendedSkill2 = null;
            _notifiedHunger = false; _notifiedSadness = false;

            TrAtk = 0; TrDef = 0; TrSpeed = 0; Medals = 0;
            for (int i = 0; i < 4; i++) Skills[i] = 0;

            OnPropertyChanged("CurrentSkills");
            OnPropertyChanged(nameof(PoopDisplay)); OnPropertyChanged(nameof(IsEating)); OnPropertyChanged(nameof(IsPlaying));
            OnPropertyChanged(nameof(Name));

            ResetPosition();
        }

        // ==========================================
        // 🌟 이별, 가출, 방생 로직
        // ==========================================

        public void StartFarewell()
        {
            if (IsEgg || Ceremony != 0) return;
            ResetPosition();

            RemoveLeaderFromParty();

            LastEnd = 1;
            Ceremony = 1;
            ExecuteCeremonyTimer();
        }

        public void StartRunaway()
        {
            if (IsEgg || Ceremony != 0) return;
            ResetPosition();

            RemoveLeaderFromParty();

            LastEnd = 2;
            Ceremony = 2;
            ExecuteCeremonyTimer();
        }

        // 자연으로 놔줄 수 있는 때: 배틀·미니게임·이별 연출·파티 교체 중이 아닐 때 (자는 중에도 됩니다)
        [System.Text.Json.Serialization.JsonIgnore]
        public bool CanRelease => !IsEgg && !IsCeremony && !IsBattleOpen && !IsAnyMiniGameOpen && !IsSwapMode;

        public void StartRelease()
        {
            if (!CanRelease) return;
            IsSleeping = false; // 자는 중이었으면 깨어서 떠남
            ResetPosition();

            RemoveLeaderFromParty();

            LastEnd = 3;
            Ceremony = 3;
            ExecuteCeremonyTimer();
        }

        private void ExecuteCeremonyTimer()
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                Ceremony = 0;
                PrepareNewEgg();
            };
            timer.Start();
        }

        // ==========================================
        // 🌟 모든 데이터 공장 초기화
        // ==========================================
        // 배틀/미니게임/연출이 진행 중이면 비동기 진행 코드가 초기화 이후에도 데이터를 건드리므로 막습니다.
        [System.Text.Json.Serialization.JsonIgnore]
        public bool CanFactoryReset => !IsBattleOpen && !IsAnyMiniGameOpen && Ceremony == 0;

        public void FactoryReset()
        {
            if (!CanFactoryReset) return;

            if (System.IO.File.Exists(SaveFilePath)) System.IO.File.Delete(SaveFilePath);
            if (System.IO.File.Exists(BackupFilePath)) System.IO.File.Delete(BackupFilePath);

            UnlockedPokemon.Clear(); FullPokedex.Clear(); OnPropertyChanged(nameof(RegisteredCount)); Streak = 0; LastEnd = 1; LastPlayedDate = DateTime.Now.Date;
            GameHighScore = 0; CatchHighScore = 0; MemoHighScore = 0; CleanHighScore = 0;
            GymBadges = 0;
            HasMegaRing = false; MegaShards.Clear(); MegaStones.Clear();
            Daily = new DailyRewards();
            IsGymBattle = false;

            TrAtk = 0;
            TrDef = 0;
            TrSpeed = 0;

            if (Party != null) Party.Clear();

            InitializeInventory();

            PrepareNewEgg();
            RefreshPokedex();
            Save();
        }

        #endregion
    }
}