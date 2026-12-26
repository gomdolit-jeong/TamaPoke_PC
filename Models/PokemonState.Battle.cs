using System.Text.Json.Serialization;
using TamaPoke.Utils;

namespace TamaPoke.Models
{
    public enum BattleAction { Dodge, Run }

    public partial class PokemonState
    {
        #region 실전 전투 능력치 계산 (Combat Stats)
        // 적 포켓몬의 능력치: 야생은 유전자 15, 관장은 31 고정
        private int WildStat(int? baseStat) => BattleCalculator.Stat(baseStat ?? 50, IsGymBattle ? BattleCalculator.GYM_GENE : BattleCalculator.WILD_GENE, EnemyLevel);

        // 배틀 중 내 포켓몬의 종족값/타입: 메가진화 중이면 메가 폼 값
        private PokemonInfo? MyBaseInfo => ActiveMegaForm?.ToPokemonInfo() ?? PokemonDex.Get(SpeciesId);

        private PokemonInfo? MyBattleInfo
        {
            get
            {
                if (ActiveMegaForm?.ToPokemonInfo() is { } mega) return WithBattleTypes(mega, mega.Type1, mega.Type2, _playerLostTypes);
                var (type1, type2) = PokemonForms.GetTypes(SpeciesId, SpriteFileName); // 알로라 폼 등 폼에 맞는 타입
                return WithBattleTypes(PokemonDex.Get(SpeciesId), type1, type2, _playerLostTypes);
            }
        }

        [JsonIgnore]
        public int CombatMaxHp
        {
            get
            {
                return BattleCalculator.MaxHp(MyBaseInfo?.BaseHp ?? 50, Genes.HpGene + (TrDef / 4), Level);
            }
        }

        [JsonIgnore]
        public int CombatAtk
        {
            get
            {
                return BattleCalculator.Stat(MyBaseInfo?.BaseAtk ?? 50, Genes.AtkGene + (TrAtk / 4), Level);
            }
        }

        [JsonIgnore]
        public int CombatDef
        {
            get
            {
                return BattleCalculator.Stat(MyBaseInfo?.BaseDef ?? 50, Genes.DefGene + (TrDef / 4), Level);
            }
        }

        [JsonIgnore]
        public int CombatSpeed
        {
            get
            {
                return BattleCalculator.Stat(MyBaseInfo?.BaseSpeed ?? 50, Genes.SpeGene + (TrSpeed / 4), Level);
            }
        }

        // 특수 기술용 능력치 (특수공격은 노력치 그대로, 특수방어는 노력치 절반을 더함)
        [JsonIgnore] public int CombatSpAtk => BattleCalculator.Stat(MyBaseInfo?.BaseSpA ?? 50, Genes.AtkGene - 80, Level) + TrAtk;
        [JsonIgnore] public int CombatSpDef => BattleCalculator.Stat(MyBaseInfo?.BaseSpD ?? 50, Genes.DefGene - 80, Level) + (TrDef / 2);
        #endregion

        #region 배틀 시스템 UI 상태 (Battle System UI)
        private bool _isBattleOpen = false;
        [JsonIgnore] public bool IsBattleOpen { get => _isBattleOpen; set { if (SetProperty(ref _isBattleOpen, value)) { OnPropertyChanged(nameof(IsAliveAndNotEgg)); OnPropertyChanged(nameof(MoodText)); OnPropertyChanged(nameof(CanMegaEvolveNow)); ReloadSprite(); } } } // 배틀 시작/종료 시 내 포켓몬 방향(뒷모습 ↔ 정면) 전환

        private bool _isDefeatedFadeOut = false;
        [JsonIgnore] public bool IsDefeatedFadeOut { get => _isDefeatedFadeOut; set => SetProperty(ref _isDefeatedFadeOut, value); }

        private bool _isPlayerTurn = true;
        [JsonIgnore] public bool IsPlayerTurn
        {
            get => _isPlayerTurn;
            set
            {
                if (SetProperty(ref _isPlayerTurn, value))
                {
                    OnPropertyChanged(nameof(IsMainMenuVisible));
                    OnPropertyChanged(nameof(IsAttackMenuVisible));
                }
            }
        }

        [JsonIgnore] public bool IsMainMenuVisible => !IsCatchOffered && !IsBattleResolved && !IsAttackMenuOpen && !IsInventoryOpen && IsPlayerTurn;
        [JsonIgnore] public bool IsAttackMenuVisible => !IsCatchOffered && !IsBattleResolved && IsAttackMenuOpen && !IsInventoryOpen && IsPlayerTurn;

        private bool _isBattleResolved = false;
        [JsonIgnore] public bool IsBattleResolved { get => _isBattleResolved; set { if (SetProperty(ref _isBattleResolved, value)) { OnPropertyChanged(nameof(IsMainMenuVisible)); OnPropertyChanged(nameof(IsAttackMenuVisible)); } } }

        private bool _isCatchOffered = false;
        [JsonIgnore] public bool IsCatchOffered { get => _isCatchOffered; set { if (SetProperty(ref _isCatchOffered, value)) { OnPropertyChanged(nameof(IsMainMenuVisible)); OnPropertyChanged(nameof(IsAttackMenuVisible)); } } }

        private bool _isAttackMenuOpen = false;
        [JsonIgnore] public bool IsAttackMenuOpen { get => _isAttackMenuOpen; set { if (value) MarkBattleAttended(); if (SetProperty(ref _isAttackMenuOpen, value)) { OnPropertyChanged(nameof(IsMainMenuVisible)); OnPropertyChanged(nameof(IsAttackMenuVisible)); } } }

        private bool _isBattleInventoryOpen = false;
        [JsonIgnore] public bool IsBattleInventoryOpen
        {
            get => _isBattleInventoryOpen;
            set
            {
                if (value) MarkBattleAttended();
                if (SetProperty(ref _isBattleInventoryOpen, value))
                {
                    OnPropertyChanged(nameof(IsMainMenuVisible));
                    OnPropertyChanged(nameof(IsAttackMenuVisible));
                }
            }
        }

        private bool _isEnemyVisible = true;
        [JsonIgnore] public bool IsEnemyVisible { get => _isEnemyVisible; set => SetProperty(ref _isEnemyVisible, value); }

        private bool _isPlayerVisible = true;
        [JsonIgnore] public bool IsPlayerVisible { get => _isPlayerVisible; set => SetProperty(ref _isPlayerVisible, value); }

        private int _enemySpeciesId = 1;
        [JsonIgnore] public int EnemySpeciesId { get => _enemySpeciesId; set { if (SetProperty(ref _enemySpeciesId, value)) OnPropertyChanged(nameof(EnemyName)); } }

        [JsonIgnore] public string EnemyName => PokemonDex.GetName(EnemySpeciesId);
        private string EnemyBattleName => IsGymBattle ? EnemyName : Loc.F("battle.wildName", EnemyName); // 배틀 문구에 쓰는 이름 (야생만 "야생 ○○")

        private int _enemyLevel = 1;
        [JsonIgnore] public int EnemyLevel { get => _enemyLevel; set => SetProperty(ref _enemyLevel, value); }

        private int _playerHp = 100;
        [JsonIgnore] public int PlayerHp { get => _playerHp; set { if (SetProperty(ref _playerHp, value)) OnPropertyChanged(nameof(PlayerHpColor)); } }
        private int _playerMaxHp = 100;
        [JsonIgnore] public int PlayerMaxHp { get => _playerMaxHp; set { if (SetProperty(ref _playerMaxHp, value)) OnPropertyChanged(nameof(PlayerHpColor)); } }

        private int _enemyHp = 100;
        [JsonIgnore] public int EnemyHp { get => _enemyHp; set { if (SetProperty(ref _enemyHp, value)) OnPropertyChanged(nameof(EnemyHpColor)); } }
        private int _enemyMaxHp = 100;
        [JsonIgnore] public int EnemyMaxHp { get => _enemyMaxHp; set { if (SetProperty(ref _enemyMaxHp, value)) OnPropertyChanged(nameof(EnemyHpColor)); } }

        [JsonIgnore] public System.Windows.Media.Brush PlayerHpColor => GetHpColor(PlayerHp, PlayerMaxHp);
        [JsonIgnore] public System.Windows.Media.Brush EnemyHpColor => GetHpColor(EnemyHp, EnemyMaxHp);

        private System.Windows.Media.Brush GetHpColor(int hp, int maxHp)
        {
            if (maxHp <= 0) return System.Windows.Media.Brushes.Green;
            double ratio = (double)hp / maxHp;
            if (ratio > 0.5) return BrushCache.Get("#4CAF50");
            if (ratio > 0.2) return BrushCache.Get("#FBC02D");
            return BrushCache.Get("#E53935");
        }

        private bool _isPlayerTakingDamage = false;
        [JsonIgnore] public bool IsPlayerTakingDamage { get => _isPlayerTakingDamage; set => SetProperty(ref _isPlayerTakingDamage, value); }
        private bool _isEnemyTakingDamage = false;
        [JsonIgnore] public bool IsEnemyTakingDamage { get => _isEnemyTakingDamage; set => SetProperty(ref _isEnemyTakingDamage, value); }

        private string _battleMessage = "";
        [JsonIgnore] public string BattleMessage { get => _battleMessage; set => SetProperty(ref _battleMessage, value); }

        // 기술 이펙트 재생 요청: BattleView가 그리고, 끝날 때까지 기다립니다. (화면이 없으면 바로 넘어감)
        public event Func<SkillInfo, bool, Task>? RequestSkillFx;   // 기술, 맞는 쪽이 상대인지
        public event Func<bool, bool, Task>? RequestStatFx;         // 능력치가 올랐는지, 변한 쪽이 상대인지

        private Task PlaySkillFxAsync(SkillInfo skill, bool targetIsEnemy) => RequestSkillFx?.Invoke(skill, targetIsEnemy) ?? Task.CompletedTask;
        private Task PlayStatFxAsync(bool rose, bool targetIsEnemy) => RequestStatFx?.Invoke(rose, targetIsEnemy) ?? Task.CompletedTask;

        public event Func<SkillInfo, bool, Task>? RequestChargeFx;  // 기술, 힘을 모으는 쪽이 내 포켓몬인지
        private Task PlayChargeFxAsync(SkillInfo skill, bool userIsPlayer) => RequestChargeFx?.Invoke(skill, userIsPlayer) ?? Task.CompletedTask;

        private bool _isCounterReady = false;
        [JsonIgnore] public int[] EnemySkills { get; set; } = new int[4] { 0, 0, 0, 0 };

        private void GenerateEnemySkills()
        {
            for (int i = 0; i < 4; i++) EnemySkills[i] = 0;
            var d = EnemyBattleInfo;
            if (d == null) return;

            int n = SkillDex.GetLearnCount(EnemySpeciesId);
            if (n == 0)
            {
                EnemySkills[0] = 1;
                int fallback = SkillDex.GetFallbackMove(d.Type1);
                if (fallback != 1) EnemySkills[1] = fallback;
                return;
            }

            int[] score = new int[4];
            for (int pass = 0; pass < 2; pass++)
            {
                bool tmPass = (pass == 1);
                for (int i = 0; i < n; i++)
                {
                    int at = SkillDex.GetLearnLevel(EnemySpeciesId, i);
                    if (tmPass != (at == 0)) continue;
                    if (!tmPass && at > EnemyLevel) continue;
                    if (tmPass && EnemyLevel < 30) continue;

                    int mv = SkillDex.GetLearnMove(EnemySpeciesId, i);
                    if (mv == 0 || EnemySkills.Contains(mv)) continue;

                    var m = SkillDex.GetSkill(mv);
                    if (m == null || !m.IsSupported) continue; // 일격필살/카운터/회복기 등 효과가 없는 기술 제외

                    int sc = (m.Category == SkillCategory.Status) ? 10 : m.Power + 20;
                    if (m.Category != SkillCategory.Status && (m.Type == d.Type1 || m.Type == d.Type2)) sc += 40;

                    sc += (at == 0 ? 50 : at);

                    int slot = -1;
                    for (int s = 0; s < 4; s++) { if (sc > score[s]) { slot = s; break; } }
                    if (slot < 0) continue;
                    for (int s = 3; s > slot; s--) { score[s] = score[s - 1]; EnemySkills[s] = EnemySkills[s - 1]; }
                    score[slot] = sc; EnemySkills[slot] = mv;
                }
            }

            bool hasAttack = false;
            for (int i = 0; i < 4; i++)
            {
                if (EnemySkills[i] != 0 && SkillDex.GetSkill(EnemySkills[i])?.Power > 0)
                {
                    hasAttack = true; break;
                }
            }

            if (!hasAttack)
            {
                int slotToFill = 0;
                for (int i = 0; i < 4; i++) { if (EnemySkills[i] == 0) { slotToFill = i; break; } }
                int fallback = SkillDex.GetFallbackMove(d.Type1);
                EnemySkills[slotToFill] = fallback > 0 ? fallback : 1;
            }

            // 자기 타입 공격기가 하나도 없으면 그 타입의 기본 기술을 넣습니다. (낮은 레벨의 관장/야생도 자기 타입 기술을 쓰도록)
            bool hasStab = EnemySkills.Any(id => SkillDex.GetSkill(id) is { } s && s.Power > 0 && (s.Type == d.Type1 || s.Type == d.Type2));
            int stabMove = SkillDex.GetFallbackMove(d.Type1);
            if (!hasStab && !EnemySkills.Contains(stabMove))
            {
                int slot = Array.IndexOf(EnemySkills, 0);
                if (slot < 0) slot = 3; // 꽉 찼으면 점수가 가장 낮은 마지막 칸을 바꿉니다.
                EnemySkills[slot] = stabMove;
            }
        }

        private SkillInfo ChooseEnemySkill()
        {
            if (_enemyLock.Forced != null) return _enemyLock.Forced; // 모으기 2턴째, 재충전, 고정 행동

            var enemyInfo = EnemyBattleInfo;
            var myInfo = MyBattleInfo;
            Random rand = new Random();

            var availableSkills = EnemySkills.Where(id => id != 0).Select(id => SkillDex.GetSkill(id))
                .Where(s => s != null && s.IsSupported && EnemyCanUseNow(s)).ToList();
            if (availableSkills.Count == 0) return SkillDex.GetSkill(1)!;

            SkillInfo bestSkill = availableSkills[0]!;
            int bestScore = -9999;

            foreach (var m in availableSkills)
            {
                int score = 0;
                if (m!.Category == SkillCategory.Status)
                {
                    // 상태이상을 걸 수 있는 상황이면 40% 확률로 우선 사용, 걸 수 없으면 사용하지 않음
                    bool canInflict = m.Ailment != SkillAilment.None && PlayerAilment == SkillAilment.None &&
                                      !AilmentHelper.IsImmune(m, myInfo);
                    if (m.Ailment != SkillAilment.None) score = canInflict && rand.Next(100) < 40 ? 500 : -100;
                    else if (m.HasStatChanges)
                    {
                        // 능력치 변화: 아직 충분히 오르거나(자신) 내려가지(상대) 않았으면 30% 확률로 사용
                        var stages = m.StatTarget == StatTarget.User ? _enemyStages : _playerStages;
                        bool useful = m.StatChanges!.Any(c => c.Change > 0 ? stages[(int)c.Stat] < 2 : stages[(int)c.Stat] > -2);
                        score = useful && rand.Next(100) < 30 ? 300 : -100;
                    }
                    else score = -100;
                }
                else
                {
                    double typeMult = BattleCalculator.TypeMultiplier(m.Type, myInfo);
                    double stabMult = BattleCalculator.StabMultiplier(m.Type, enemyInfo);
                    int enemyAtk = WildStat(m.Category == SkillCategory.Special ? enemyInfo?.BaseSpA : enemyInfo?.BaseAtk);
                    int DamageAt(int power) => BattleCalculator.RawDamage(EnemyLevel, enemyAtk, m.Category == SkillCategory.Special ? CombatSpDef : CombatDef, typeMult, stabMult, BattleCalculator.BurnMultiplier(m.Category, EnemyAilment), crit: false, power);

                    score = DamageAt(BattleCalculator.ExpectedPower(m));
                    if (DamageAt(BattleCalculator.SurePower(m)) >= PlayerHp) score += 1000;

                    int acc = m.Accuracy == 0 ? 100 : m.Accuracy;
                    score = score * acc / 100;

                    if (IsGymBattle)
                    {
                        if (typeMult == 0) score = -9999;
                        else if (typeMult >= 2.0) score += 200;
                        else if (typeMult <= 0.5) score -= 50;
                    }
                }

                if (!IsGymBattle) score += rand.Next(0, 10);
                if (score > bestScore) { bestScore = score; bestSkill = m; }
            }
            return bestSkill;
        }
        #endregion

        #region 상태이상 관리 (Ailments & Battle Logic)
        private SkillAilment _playerAilment = SkillAilment.None;
        // 배지/효과 표시는 BattleView에서 AilmentStyleConverter로 변환합니다.
        [JsonIgnore] public SkillAilment PlayerAilment { get => _playerAilment; set => SetProperty(ref _playerAilment, value); }
        private int _playerAilmentTurns = 0;
        private int _playerBadPoisonTurnCount = 0;

        private SkillAilment _enemyAilment = SkillAilment.None;
        [JsonIgnore] public SkillAilment EnemyAilment { get => _enemyAilment; set => SetProperty(ref _enemyAilment, value); }

        // 상태이상이 막 걸린 순간 배지를 깜빡이게 하는 신호
        private bool _isPlayerAilmentFlash;
        [JsonIgnore] public bool IsPlayerAilmentFlash { get => _isPlayerAilmentFlash; set => SetProperty(ref _isPlayerAilmentFlash, value); }
        private bool _isEnemyAilmentFlash;
        [JsonIgnore] public bool IsEnemyAilmentFlash { get => _isEnemyAilmentFlash; set => SetProperty(ref _isEnemyAilmentFlash, value); }
        private int _enemyAilmentTurns = 0;
        private int _enemyBadPoisonTurnCount = 0;

        private bool _isEnemyShiny = false;
        [JsonIgnore] public bool IsEnemyShiny { get => _isEnemyShiny; set => SetProperty(ref _isEnemyShiny, value); }

        private bool _isEnemyFemale = false;
        private bool _isEnemyGenderless = false;
        private string _enemySpriteFileName = "";

        // 대기 중 저절로 시작된 배틀은 이 시간 동안 아무 조작이 없으면 자동으로 도망칩니다. (자리를 비운 경우)
        private const int AUTO_ENCOUNTER_TIMEOUT_SECONDS = 60;
        private int _battleSerial;      // 배틀마다 바뀌는 번호 (이전 배틀의 대기 작업이 새 배틀을 건드리지 않도록)
        private bool _battleAttended;   // 이번 배틀에서 플레이어가 조작했는지

        // 체육관 보상 개수 (재도전은 적게)
        private const int GYM_PRIZE_POTIONS = 2, GYM_PRIZE_BALLS = 3;
        private const int GYM_REMATCH_PRIZE_POTIONS = 1, GYM_REMATCH_PRIZE_BALLS = 1;

        private void BeginBattleSession()
        {
            _battleSerial++;
            _battleAttended = false;
            _enemyTempActionTimer = 0;
            ResetStatStages();
        }

        private void MarkBattleAttended() => _battleAttended = true;

        private async void FleeIfUnattendedAsync(int serial)
        {
            await Task.Delay(AUTO_ENCOUNTER_TIMEOUT_SECONDS * 1000);
            if (serial != _battleSerial || !IsBattleOpen || _battleAttended || !IsPlayerTurn || IsBattleResolved) return;

            IsPlayerTurn = false;
            BattleMessage = Loc.T("battle.autoFled");
            await Task.Delay(2000);
            if (serial != _battleSerial) return;
            CloseBattle();
            IsPlayerTurn = true;
        }

        // autoEncounter: 대기 중 저절로 시작된 배틀 (1분 동안 조작이 없으면 자동 도망)
        public async void StartWildBattle(bool autoEncounter = false)
        {
            if (IsEgg || IsSleeping || Ceremony != 0 || IsAnyMiniGameOpen || IsBattleOpen || IsSwapMode) return;
            BeginBattleSession();

            IsProfileOpen = false; _isCounterReady = false;
            IsBattleResolved = false; IsCatchOffered = false; IsAttackMenuOpen = false; IsEnemyVisible = true;
            IsSkillLearnMenuOpen = false; IsSkillReplaceMenuOpen = false;
            IsGymBattle = false;
            ResetMegaForBattle();

            PlayerAilment = SkillAilment.None; _playerAilmentTurns = 0; _playerBadPoisonTurnCount = 0;
            EnemyAilment = SkillAilment.None; _enemyAilmentTurns = 0; _enemyBadPoisonTurnCount = 0;

            Random rand = new Random();
            // 야생 상대: 설정에서 고른 세대 중 기본 이미지가 있는 포켓몬 (부화와 같은 세대 기준)
            var legendaries = LegendaryIds.Where(id => IsInSelectedGenerations(id) && SpriteForms.IsUsable(id)).ToArray();
            if (rand.Next(100) < GameConstants.WILD_LEGENDARY_CHANCE_PERCENT && legendaries.Length > 0) { EnemySpeciesId = legendaries[rand.Next(legendaries.Length)]; }
            else { var ids = PokemonDex.AllPokemons.Where(p => IsInSelectedGenerations(p.Id) && !LegendaryIds.Contains(p.Id) && SpriteForms.IsUsable(p.Id)).Select(p => p.Id).ToList(); EnemySpeciesId = ids.Count > 0 ? ids[rand.Next(ids.Count)] : 1; }

            EnemyLevel = Math.Max(1, Level + rand.Next(-2, 3));
            PlayerMaxHp = CombatMaxHp; PlayerHp = PlayerMaxHp;

            IsEnemyShiny = rand.Next(100) < GameConstants.WILD_SHINY_CHANCE_PERCENT;
            (_isEnemyGenderless, _isEnemyFemale) = PokemonDex.RollGender(EnemySpeciesId, rand);

            string[] allForms = AppPaths.GetSpriteForms(EnemySpeciesId);
            _enemySpriteFileName = SpriteForms.ApplyVariants(allForms, SpriteForms.PickBaseForm(EnemySpeciesId, allForms, rand), IsEnemyShiny, _isEnemyFemale);

            var enemyInfo = PokemonDex.Get(EnemySpeciesId);
            int enemyBaseHp = enemyInfo != null ? enemyInfo.BaseHp : 50;
            EnemyMaxHp = BattleCalculator.MaxHp(enemyBaseHp, BattleCalculator.WILD_GENE, EnemyLevel);
            EnemyHp = EnemyMaxHp;

            GenerateEnemySkills();
            UpdateEnemyAnimation(ANIM_IDLE);

            IsBattleOpen = true; IsPlayerTurn = false;
            BattleMessage = Loc.F(IsEnemyShiny ? "battle.appear.shiny" : "battle.appear", EnemyName);

            if (autoEncounter && Settings.UseTrayNotifications) TrayNotificationRequested?.Invoke(Loc.T("notify.wild.title"), "⚔️");

            await Task.Delay(1500);
            BattleMessage = Loc.T("battle.choose");
            IsPlayerTurn = true;

            if (autoEncounter) FleeIfUnattendedAsync(_battleSerial);
        }

        public void CloseBattle()
        {
            // 기절 모션을 먼저 풉니다. (메가진화를 풀 때 스프라이트를 다시 읽어 현재 모션이 바뀌므로 그 전에)
            if (_tempActionId == ANIM_FAINT) PlayTempAction(ANIM_IDLE, 0);
            EndMegaEvolution();
            IsBattleOpen = false;
            IsGymBattle = false;
            BattleMessage = "";
        }

        private async Task<bool> PlayerCanActThisTurnAsync()
        {
            if (PlayerAilment != SkillAilment.None)
            {
                if (_playerAilmentTurns > 0) _playerAilmentTurns--;
                bool canAct = AilmentHelper.CanActThisTurn(PlayerAilment, ref _playerAilmentTurns, Name, out string statusMsg, out bool cured);
                if (cured) PlayerAilment = SkillAilment.None;

                if (!string.IsNullOrEmpty(statusMsg))
                {
                    BattleMessage = statusMsg;
                    await Task.Delay(1500);
                }
                return canAct;
            }
            return true;
        }

        public async Task ExecuteTurnAsync(BattleAction playerAction)
        {
            if (!IsBattleOpen || PlayerHp <= 0 || EnemyHp <= 0 || !IsPlayerTurn) return;
            MarkBattleAttended();
            if (playerAction == BattleAction.Run && _playerTrapTurns > 0)
            {
                BattleMessage = Loc.F("battle.trapped", PlayerBattleName); // 턴을 쓰지 않고 다시 고릅니다.
                return;
            }
            IsPlayerTurn = false; Random rand = new Random();

            if (playerAction == BattleAction.Run)
            {
                BattleMessage = Loc.T("battle.ran");
                await Task.Delay(1000);
                CloseBattle();
                IsPlayerTurn = true;
                return;
            }

            bool playerDodged = false;
            if (playerAction == BattleAction.Dodge)
            {
                if (!await PlayerCanActThisTurnAsync())
                {
                    await EnemyTurnAction(false);
                    return;
                }

                if (rand.Next(100) < 70)
                {
                    playerDodged = true; _isCounterReady = true;
                    BattleMessage = Loc.T("battle.dodge.ready");
                }
                else BattleMessage = Loc.T("battle.dodge.fail");

                await Task.Delay(1500);
            }

            if (EnemyHp <= 0) { await CheckBattleEndAsync(); return; }
            await EnemyTurnAction(playerDodged);
        }

        // 기술 턴: 기술을 고르는 순간 상대도 기술을 정하고, 스피드로 먼저 움직일 쪽을 정합니다. (회피/아이템/포획/도망은 항상 먼저)
        public async Task ExecuteSkillTurnAsync(SkillInfo playerSkill)
        {
            if (!IsBattleOpen || PlayerHp <= 0 || EnemyHp <= 0 || !IsPlayerTurn) return;
            MarkBattleAttended();
            IsPlayerTurn = false; IsAttackMenuOpen = false;
            Random rand = new Random();

            SkillInfo enemySkill = ChooseEnemySkill();
            _playerChoice = playerSkill; _enemyChoice = enemySkill;
            if (DecidePlayerFirst(playerSkill, enemySkill, rand))
            {
                await PlayerActAsync(playerSkill, rand);
                await EnemyActAsync(enemySkill, playerDodged: false, rand);
            }
            else
            {
                await EnemyActAsync(enemySkill, playerDodged: false, rand);
                await PlayerActAsync(playerSkill, rand);
            }
            await FinishTurnAsync();
        }

        // 내 포켓몬의 기술 사용 (먼저 쓰러졌거나 상태이상으로 못 움직이면 아무것도 하지 않음)
        private async Task PlayerActAsync(SkillInfo playerSkill, Random rand)
        {
            if (!IsBattleOpen || PlayerHp <= 0 || EnemyHp <= 0) return;
            if (await RestIfRechargingAsync(userIsPlayer: true, PlayerBattleName)) return;

            bool canAct = await PlayerCanActThisTurnAsync();
            if (!canAct && !(playerSkill.NeedsUserAsleep && PlayerAilment == SkillAilment.Sleep))
            {
                ClearMoveLock(userIsPlayer: true);
                return;
            }
            if (_playerFlinched)
            {
                ClearMoveLock(userIsPlayer: true);
                BattleMessage = Loc.F("battle.flinched", PlayerBattleName);
                await Task.Delay(1500);
                return;
            }
            if (playerSkill.FailsIfHitFirst && _playerHitBy != null)
            {
                BattleMessage = Loc.F("battle.focusLost", PlayerBattleName);
                await Task.Delay(1500);
                return;
            }

            var myInfo = MyBattleInfo;
            var enemyInfo = EnemyBattleInfo;

            BattleMessage = Loc.F("battle.used", PlayerBattleName, playerSkill.Name);
            await Task.Delay(1000);

            bool wasFirstMove = !_playerHasMoved;
            _playerHasMoved = true;
            bool conditionMet = MoveConditionMet(playerSkill, userIsPlayer: true, wasFirstMove);
            _playerUsedMoves.Add(playerSkill.Id);
            if (!conditionMet)
            {
                ClearMoveLock(userIsPlayer: true);
                BattleMessage = Loc.T("battle.failed");
                await Task.Delay(1500);
                return;
            }

            if (await StartChargeAsync(playerSkill, userIsPlayer: true, PlayerBattleName)) return;
            AdvanceMoveLock(playerSkill, userIsPlayer: true, rand);
            await WakeByUproarAsync(playerSkill, userIsPlayer: true);

            bool isHit = !MissesHiddenTarget(playerSkill, _enemyLock) && RollHit(playerSkill, _playerStages, _enemyStages, rand);

            if (isHit && playerSkill.Power > 0)
            {
                bool special = playerSkill.Category == SkillCategory.Special;
                double typeMultiplier = BattleCalculator.TypeMultiplier(playerSkill.Type, enemyInfo);
                double stabMultiplier = BattleCalculator.StabMultiplier(playerSkill.Type, myInfo);

                // 상성 0배: 데미지도 상태이상/능력치 변화도 없습니다.
                if (typeMultiplier == 0)
                {
                    _isCounterReady = false;
                    ClearMoveLock(userIsPlayer: true);
                    BattleMessage = Loc.F("battle.noEffectOn", EnemyBattleName);
                    await Task.Delay(1500);
                    return;
                }

                bool counter = _isCounterReady; // 회피 뒤 반격 2배는 이번 기술의 모든 타격에 적용
                _isCounterReady = false;

                int hits = BattleCalculator.RollHitCount(playerSkill, rand), landed = 0, dealt = 0;
                int attackAnim = AttackAnimationFor(playerSkill, hits);
                while (landed < hits && EnemyHp > 0)
                {
                    bool crit = BattleCalculator.RollCrit(playerSkill, rand);
                    double myCombatAtk = (special ? CombatSpAtk : CombatAtk) * AttackStage(_playerStages, special ? BattleStat.SpAttack : BattleStat.Attack, crit);
                    double enemyCombatDef = WildStat(special ? enemyInfo?.BaseSpD : enemyInfo?.BaseDef);
                    if (IsGymBattle) enemyCombatDef *= BattleCalculator.GYM_BONUS;
                    enemyCombatDef *= DefenseStage(_enemyStages, special ? BattleStat.SpDefense : BattleStat.Defense, crit);

                    int damage = BattleCalculator.RawDamage(Level, (int)myCombatAtk, (int)enemyCombatDef, typeMultiplier, stabMultiplier, BattleCalculator.BurnMultiplier(playerSkill.Category, PlayerAilment), crit, PowerOf(playerSkill, userIsPlayer: true));
                    if (counter) damage *= 2;
                    damage = Math.Max(1, damage);

                    // 공격 모션 → 이펙트 → 체력 감소 순서 (연속 공격은 타격마다)
                    PlayTempAction(attackAnim, 15); UpdateAnimation(attackAnim);
                    await PlaySkillFxAsync(playerSkill, targetIsEnemy: true);

                    IsEnemyTakingDamage = true;
                    dealt += Math.Min(damage, EnemyHp);
                    EnemyHp = Math.Max(0, EnemyHp - damage);
                    _enemyHitBy = playerSkill;
                    landed++;

                    BattleMessage = Loc.F("battle.damage.dealt", BattleCalculator.HitText(typeMultiplier, crit), damage);

                    PlayHitMotion(targetIsEnemy: true);

                    await Task.Delay(hits > 1 ? MULTI_HIT_SHAKE_MS : HIT_SHAKE_MS);
                    IsEnemyTakingDamage = false;
                    await Task.Delay(landed < hits && EnemyHp > 0 ? MULTI_HIT_GAP_MS : HIT_REST_MS);
                }

                await FinishHitsAsync(playerSkill, hits > 1 ? landed : 0, dealt, userIsPlayer: true, rand);
            }
            else if (isHit)
            {
                // 위력 0인 변화 기술 (전기자석파, 칼춤, 울음소리 등)
                PlayTempAction(ANIM_ROTATE, 30); UpdateAnimation(ANIM_ROTATE);
                await UseStatusMoveAsync(playerSkill, userIsPlayer: true);
            }
            else
            {
                _isCounterReady = false;
                ClearMoveLock(userIsPlayer: true);
                BattleMessage = Loc.F("battle.missed", PlayerBattleName);
                await Task.Delay(1500);
            }
        }

        // 턴 마무리: 상태이상 데미지 → 승패 확인 → 다음 행동 선택
        private async Task FinishTurnAsync()
        {
            _playerFlinched = _enemyFlinched = false; // 풀죽음은 그 턴에만
            ClearTurnState();
            if (PlayerHp <= 0 || EnemyHp <= 0) { await CheckBattleEndAsync(); return; }

            await ProcessEnemyTurnEndAilment();
            await ProcessPlayerTurnEndAilment();
            await ProcessTrapDamageAsync(targetIsPlayer: false);
            await ProcessTrapDamageAsync(targetIsPlayer: true);

            if (PlayerHp <= 0 || EnemyHp <= 0) { await CheckBattleEndAsync(); return; }

            // 모으기 2턴째, 재충전, 고정 행동: 메뉴 없이 바로 다음 턴을 진행합니다.
            if (_playerLock.Forced != null)
            {
                IsPlayerTurn = true;
                await ExecuteSkillTurnAsync(_playerLock.Forced);
                return;
            }

            BattleMessage = Loc.T("battle.choose");
            IsPlayerTurn = true;
        }

        public async Task ExecuteItemTurnAsync(ItemInfo selectedItem)
        {
            if (!IsBattleOpen || PlayerHp <= 0 || EnemyHp <= 0 || !IsPlayerTurn) return;
            MarkBattleAttended();
            IsPlayerTurn = false;

            if (selectedItem.Type == ItemType.Potion)
            {
                int healAmount = (int)(PlayerMaxHp * (selectedItem.EffectValue / 100.0));
                if (healAmount < 1) healAmount = 1;
                PlayerHp = Math.Min(PlayerMaxHp, PlayerHp + healAmount);

                BattleMessage = Loc.F("battle.item.used", Name, selectedItem.Name, healAmount);

                PlayTempAction(10, 30); CheckStateAndAnimate();
                await Task.Delay(1500);

                await EnemyTurnAction(false);
            }
        }

        // 기술의 상태이상을 대상에게 걸어 봅니다. (확률, 이미 걸린 상태, 타입 면역 반영)
        // isStatusMove: 위력 0인 변화 기술이면 실패/무효 메시지도 보여줍니다.
        private async Task<bool> TryInflictAilmentAsync(SkillInfo skill, bool targetIsEnemy, bool isStatusMove)
        {
            string targetName = targetIsEnemy ? EnemyBattleName : Name;

            if ((targetIsEnemy ? EnemyHp : PlayerHp) <= 0) return false; // 쓰러진 쪽에는 걸리지 않음

            if (skill.Ailment == SkillAilment.None)
            {
                if (isStatusMove) { BattleMessage = Loc.T("battle.nothing"); await Task.Delay(1500); }
                return false;
            }

            var targetInfo = targetIsEnemy ? EnemyBattleInfo : MyBattleInfo; // 메가진화 중이면 메가 폼 타입
            bool alreadyAiled = (targetIsEnemy ? EnemyAilment : PlayerAilment) != SkillAilment.None
                                || (skill.Ailment == SkillAilment.Sleep && IsUproarActive); // 소란피기 중에는 아무도 잠들지 못함
            bool immune = AilmentHelper.IsImmune(skill, targetInfo);

            if (alreadyAiled || immune)
            {
                if (isStatusMove)
                {
                    BattleMessage = immune ? Loc.F("battle.noEffectOn", targetName) : Loc.T("battle.failed");
                    await Task.Delay(1500);
                }
                return false;
            }

            if (new Random().Next(100) >= skill.AilmentChance)
            {
                if (isStatusMove) { BattleMessage = Loc.T("battle.failed"); await Task.Delay(1500); }
                return false;
            }

            if (targetIsEnemy)
            {
                EnemyAilment = skill.Ailment;
                _enemyAilmentTurns = AilmentHelper.GetInitialTurns(EnemyAilment);
                _enemyBadPoisonTurnCount = 0;
            }
            else
            {
                PlayerAilment = skill.Ailment;
                _playerAilmentTurns = AilmentHelper.GetInitialTurns(PlayerAilment);
                _playerBadPoisonTurnCount = 0;
            }

            BattleMessage = Loc.F("battle.ailment.inflicted", targetName, AilmentHelper.GetAilmentIcon(skill.Ailment));
            if (targetIsEnemy) IsEnemyAilmentFlash = true; else IsPlayerAilmentFlash = true;
            await Task.Delay(1500);
            IsEnemyAilmentFlash = false; IsPlayerAilmentFlash = false;
            return true;
        }

        private async Task ProcessPlayerTurnEndAilment()
        {
            if (PlayerAilment != SkillAilment.None && PlayerHp > 0)
            {
                if (PlayerAilment == SkillAilment.BadPoison) _playerBadPoisonTurnCount++;
                int tickDamage = AilmentHelper.GetTurnEndDamage(PlayerAilment, PlayerMaxHp, _playerBadPoisonTurnCount, out string ailmentMsg);
                if (tickDamage > 0)
                {
                    PlayerHp = Math.Max(0, PlayerHp - tickDamage);
                    BattleMessage = Loc.F("battle.ailment.tick", Name, ailmentMsg, tickDamage);
                    await Task.Delay(1500);
                }
            }
        }

        // 회피/아이템 뒤의 상대 차례 (회피·아이템은 항상 먼저 처리됩니다)
        private async Task EnemyTurnAction(bool playerDodged)
        {
            if (!IsBattleOpen || PlayerHp <= 0 || EnemyHp <= 0 || IsBattleResolved) return;
            await EnemyActAsync(ChooseEnemySkill(), playerDodged, new Random());
            await FinishTurnAsync();
        }

        // 상대 포켓몬의 기술 사용 (먼저 쓰러졌거나 상태이상으로 못 움직이면 아무것도 하지 않음)
        private async Task EnemyActAsync(SkillInfo enemySkill, bool playerDodged, Random rand)
        {
            if (!IsBattleOpen || PlayerHp <= 0 || EnemyHp <= 0 || IsBattleResolved) return;

            string enemyName = EnemyBattleName;
            if (await RestIfRechargingAsync(userIsPlayer: false, enemyName)) return;

            var myInfo = MyBattleInfo;
            var enemyInfo = EnemyBattleInfo;

            if (EnemyAilment != SkillAilment.None)
            {
                if (_enemyAilmentTurns > 0) _enemyAilmentTurns--;

                bool canAct = AilmentHelper.CanActThisTurn(EnemyAilment, ref _enemyAilmentTurns, EnemyBattleName, out string statusMsg, out bool cured);
                if (cured) EnemyAilment = SkillAilment.None;
                if (!string.IsNullOrEmpty(statusMsg))
                {
                    BattleMessage = statusMsg;
                    await Task.Delay(1500);
                }
                if (!canAct && !(enemySkill.NeedsUserAsleep && EnemyAilment == SkillAilment.Sleep))
                {
                    ClearMoveLock(userIsPlayer: false);
                    return;
                }
            }

            if (_enemyFlinched)
            {
                ClearMoveLock(userIsPlayer: false);
                BattleMessage = Loc.F("battle.flinched", enemyName);
                await Task.Delay(1500);
                return;
            }
            if (enemySkill.FailsIfHitFirst && _enemyHitBy != null)
            {
                BattleMessage = Loc.F("battle.focusLost", enemyName);
                await Task.Delay(1500);
                return;
            }

            BattleMessage = Loc.F("battle.used", enemyName, enemySkill.Name);
            await Task.Delay(1000);

            bool wasFirstMove = !_enemyHasMoved;
            _enemyHasMoved = true;
            bool conditionMet = MoveConditionMet(enemySkill, userIsPlayer: false, wasFirstMove);
            _enemyUsedMoves.Add(enemySkill.Id);
            if (!conditionMet)
            {
                ClearMoveLock(userIsPlayer: false);
                BattleMessage = Loc.T("battle.failed");
                await Task.Delay(1500);
                return;
            }

            if (await StartChargeAsync(enemySkill, userIsPlayer: false, enemyName)) return;
            AdvanceMoveLock(enemySkill, userIsPlayer: false, rand);
            await WakeByUproarAsync(enemySkill, userIsPlayer: false);

            // 자기 능력치만 올리는 기술(칼춤 등)은 회피와 상관없이 성공합니다.
            if (playerDodged && IsSelfTargetingStatusMove(enemySkill)) playerDodged = false;
            bool enemyHits = !MissesHiddenTarget(enemySkill, _playerLock) && RollHit(enemySkill, _enemyStages, _playerStages, rand);

            if (!playerDodged && enemyHits && enemySkill.Power > 0)
            {
                bool special = enemySkill.Category == SkillCategory.Special;
                double typeMultiplier = BattleCalculator.TypeMultiplier(enemySkill.Type, myInfo);
                double stabMultiplier = BattleCalculator.StabMultiplier(enemySkill.Type, enemyInfo);

                // 상성 0배: 데미지도 상태이상/능력치 변화도 없습니다.
                if (typeMultiplier == 0)
                {
                    ClearMoveLock(userIsPlayer: false);
                    BattleMessage = Loc.F("battle.noEffectOn", PlayerBattleName);
                    await Task.Delay(1500);
                    return;
                }

                int hits = BattleCalculator.RollHitCount(enemySkill, rand), landed = 0, dealt = 0;
                int attackAnim = AttackAnimationFor(enemySkill, hits);
                while (landed < hits && PlayerHp > 0)
                {
                    bool crit = BattleCalculator.RollCrit(enemySkill, rand);
                    double enemyCombatAtk = WildStat(special ? enemyInfo?.BaseSpA : enemyInfo?.BaseAtk);
                    if (IsGymBattle) enemyCombatAtk *= BattleCalculator.GYM_BONUS;
                    enemyCombatAtk *= AttackStage(_enemyStages, special ? BattleStat.SpAttack : BattleStat.Attack, crit);
                    double myCombatDef = (special ? CombatSpDef : CombatDef) * DefenseStage(_playerStages, special ? BattleStat.SpDefense : BattleStat.Defense, crit);

                    int enemyDamage = Math.Max(1, BattleCalculator.RawDamage(EnemyLevel, (int)enemyCombatAtk, (int)myCombatDef, typeMultiplier, stabMultiplier, BattleCalculator.BurnMultiplier(enemySkill.Category, EnemyAilment), crit, PowerOf(enemySkill, userIsPlayer: false)));

                    // 공격 모션 → 이펙트 → 체력 감소 순서 (연속 공격은 타격마다)
                    _enemyTempActionTimer = 15; UpdateEnemyAnimation(attackAnim);
                    await PlaySkillFxAsync(enemySkill, targetIsEnemy: false);

                    IsPlayerTakingDamage = true;
                    dealt += Math.Min(enemyDamage, PlayerHp);
                    PlayerHp = Math.Max(0, PlayerHp - enemyDamage);
                    _playerHitBy = enemySkill;
                    landed++;

                    BattleMessage = Loc.F("battle.damage.taken", BattleCalculator.HitText(typeMultiplier, crit), PlayerBattleName, enemyDamage);

                    PlayHitMotion(targetIsEnemy: false);

                    await Task.Delay(hits > 1 ? MULTI_HIT_SHAKE_MS : HIT_SHAKE_MS);
                    IsPlayerTakingDamage = false;
                    await Task.Delay(landed < hits && PlayerHp > 0 ? MULTI_HIT_GAP_MS : HIT_REST_MS);
                }

                await FinishHitsAsync(enemySkill, hits > 1 ? landed : 0, dealt, userIsPlayer: false, rand);
            }
            else if (!playerDodged && enemyHits)
            {
                // 위력 0인 변화 기술
                _enemyTempActionTimer = 30; UpdateEnemyAnimation(ANIM_ROTATE);
                await UseStatusMoveAsync(enemySkill, userIsPlayer: false);
            }
            else if (playerDodged) { ClearMoveLock(userIsPlayer: false); BattleMessage = Loc.F("battle.dodged", PlayerBattleName); await Task.Delay(1500); }
            else { ClearMoveLock(userIsPlayer: false); BattleMessage = Loc.F("battle.missed", enemyName); await Task.Delay(1500); }
        }

        private async Task ProcessEnemyTurnEndAilment()
        {
            if (EnemyAilment != SkillAilment.None && EnemyHp > 0)
            {
                if (EnemyAilment == SkillAilment.BadPoison) _enemyBadPoisonTurnCount++;
                int tickDamage = AilmentHelper.GetTurnEndDamage(EnemyAilment, EnemyMaxHp, _enemyBadPoisonTurnCount, out string ailmentMsg);
                if (tickDamage > 0)
                {
                    EnemyHp = Math.Max(0, EnemyHp - tickDamage);
                    BattleMessage = Loc.F("battle.ailment.tick", EnemyBattleName, ailmentMsg, tickDamage);
                    await Task.Delay(1500);
                }
            }
        }
        #endregion

        #region 승리 및 보상 분기 시퀀스 (Victory & Sequence)

        // [시퀀스 1] 전투 종료 판정
        private async Task CheckBattleEndAsync()
        {
            IsPlayerTurn = false; // 턴 잠금
            if (PlayerHp <= 0) PlayHitMotion(targetIsEnemy: false); // 지속 데미지나 반동으로 쓰러진 경우에도 기절 모션
            if (EnemyHp <= 0) PlayHitMotion(targetIsEnemy: true);

            if (PlayerHp <= 0)
            {
                IsBattleResolved = true;
                BattleMessage = Loc.T(IsGymBattle ? "battle.lost.gym" : "battle.lost.wild");
                Joy = Math.Max(0, Joy - 10);
                Energy = Math.Max(0, Energy - 20);

                IsDefeatedFadeOut = true;
                await Task.Delay(3000);

                IsDefeatedFadeOut = false;
                IsGymBattle = false;
                CloseBattle();
            }
            else if (EnemyHp <= 0)
            {
                IsBattleResolved = true;
                TrAtk = Math.Min(100, TrAtk + 5);
                Bond = Math.Min(100, Bond + 5);

                if (IsGymBattle)
                {
                    // 도전한 체육관 기준: 다음 차례 체육관이면 배지, 이미 깬 체육관이면 재대결 승리
                    var leader = GymManager.GetLeader(_selectedGymIndex);
                    if (leader != null && !_isGymRematch)
                    {
                        GymBadges++; Save();
                        BattleMessage = Loc.F("battle.gym.won", leader.LeaderName, leader.BadgeName);
                        await Task.Delay(3000);

                        if (TryGrantMegaRing())
                        {
                            BattleMessage = Loc.T("mega.ring.got");
                            await Task.Delay(3000);
                        }
                    }
                    else if (leader != null)
                    {
                        BattleMessage = Loc.F("battle.gym.rematchWon", leader.LeaderName);
                        await Task.Delay(3000);
                    }
                }
                else
                {
                    BattleMessage = Loc.T("battle.won");
                    await Task.Delay(2000);
                }

                // [시퀀스 2] 스킬 학습 단계로 이동
                CheckAndLearnSkillAfterVictory();
            }
        }

        // [시퀀스 2] 스킬 학습 처리
        public void CheckAndLearnSkillAfterVictory()
        {
            var activeMoves = SkillDex.GetActiveLearnset(SpeciesId);

            if (activeMoves.Count == 0)
            {
                ProceedToCatchOrEnd();
                return;
            }

            var availableSkills = activeMoves
                .Where(m => m.Level <= Level && !KnowsSkill(m.MoveId))
                .Select(m => new { m.Level, Skill = SkillDex.GetSkill(m.MoveId) })
                .Where(x => x.Skill != null && x.Skill.IsSupported)
                .ToList();

            if (availableSkills.Count > 0)
            {
                Random rand = new Random();
                var picked = availableSkills.OrderByDescending(x => x.Level).ThenBy(x => rand.Next()).Take(2).Select(x => x.Skill!).ToList();

                RecommendedSkill1 = picked.Count > 0 ? picked[0] : null;
                RecommendedSkill2 = picked.Count > 1 ? picked[1] : null;

                IsSkillLearnMenuOpen = true;
                BattleMessage = Loc.T("battle.newSkill");
            }
            else
            {
                ProceedToCatchOrEnd();
            }
        }

        // [시퀀스 3] 최종 분기점 (체육관 보상 vs 야생 포획)
        public async void ProceedToCatchOrEnd()
        {
            if (IsGymBattle)
            {
                // 체육관은 포획 없이 바로 보상 시퀀스 진입!
                await ProcessGymBattleRewardsAsync();
            }
            else
            {
                // 야생은 포획 선택 창 오픈!
                BattleMessage = Loc.T("battle.askCatch");
                IsCatchOffered = true;
            }
        }

        // [시퀀스 4-A] 체육관 전용 보상
        private async Task ProcessGymBattleRewardsAsync()
        {
            BattleMessage = Loc.T("battle.gym.prize");
            await Task.Delay(2000);

            // 이미 이긴 관장은 하루 DAILY_GYM_REMATCHES번까지만 고급상처약과 조각을 주고, 그 뒤로는 상처약을 줍니다.
            bool isFullPrize = !_isGymRematch || TakeDaily(GYM, DAILY_GYM_REMATCHES);
            string potion = isFullPrize ? ItemDex.HyperPotion : ItemDex.Potion;
            int potions = _isGymRematch ? GYM_REMATCH_PRIZE_POTIONS : GYM_PRIZE_POTIONS, balls = _isGymRematch ? GYM_REMATCH_PRIZE_BALLS : GYM_PRIZE_BALLS;
            AddItem(potion, potions);
            AddItem(ItemDex.MonsterBall, balls);

            BattleMessage = Loc.F("battle.gym.prizeItems", ItemDex.Get(potion).Name, potions, ItemDex.Get(ItemDex.MonsterBall).Name, balls);
            await Task.Delay(2500);

            string? shardMessage = isFullPrize ? GiveMegaShards(_isGymRematch ? GYM_REMATCH_SHARDS : GYM_SHARDS, new Random()) : null;
            if (shardMessage != null)
            {
                BattleMessage = shardMessage;
                await Task.Delay(2500);
            }

            Bond = Math.Min(100, Bond + 10);

            BattleMessage = Loc.F("battle.bondUp", Name);
            await Task.Delay(2500);

            IsGymBattle = false;
            CloseBattle();
        }

        // [시퀀스 4-B] 야생 포획 연출
        // [시퀀스 4-B] 야생 포획 연출 및 확률 계산
        public async Task ExecuteCatchResultAsync()
        {
            MarkBattleAttended();
            double hpPercent = (double)EnemyHp / EnemyMaxHp;
            int catchRate = 10;
            if (hpPercent <= 0.2) catchRate = 70;
            else if (hpPercent <= 0.5) catchRate = 35;

            Random rand = new Random();
            bool isCaught = rand.Next(100) < catchRate;

            if (isCaught)
            {
                UnlockPokemonInPokedex(EnemySpeciesId);

                var newMember = new PartyMember
                {
                    SpeciesId = EnemySpeciesId,
                    Name = EnemyName,
                    Level = EnemyLevel,
                    AgeMinutes = (EnemyLevel - 1) * MINUTES_PER_LEVEL,
                    IsShiny = IsEnemyShiny,
                    IsFemale = _isEnemyFemale,
                    IsGenderless = _isEnemyGenderless,
                    TrAtk = 0,
                    TrDef = 0,
                    TrSpeed = 0,
                    Weight = new Random().Next(10, 31), // 야생에서 막 온 포켓몬: 바로 퍼펙트 바디를 받지 않도록
                    Skills = (int[])EnemySkills.Clone(),
                    Genes = new PokemonGene { HpGene = 0, AtkGene = 0, DefGene = 0, SpeGene = 0 }, // 웹판과 같게 (서버 순위표는 31까지만 받음)
                    SpriteFileName = _enemySpriteFileName
                };

                if (Party != null && Party.Count >= 6)
                {
                    _pendingRetiree = newMember;
                    IsSwapMode = true;
                    SyncMainToLeader();
                    UpdatePartyFirstFlags();
                    IsPartyOpen = true;

                    BattleMessage = Loc.F("battle.caught.full", EnemyName);
                    await Task.Delay(2500);
                }
                else if (Party != null)
                {
                    Party.Add(newMember);
                    BattleMessage = Loc.F("battle.caught", EnemyName);
                    await Task.Delay(2000);
                }

                // 포획 성공 시 보상 획득 후 종료
                await ProcessWildBattleRewardsAsync();
            }
            else
            {
                IsEnemyVisible = !_enemyLock.Hidden;
                BattleMessage = Loc.F("battle.brokeFree", EnemyName);
                await Task.Delay(2000);

                // 🌟 핵심 분기: 적의 체력에 따라 전투 중인지, 승리 후인지 판단합니다.
                if (EnemyHp <= 0)
                {
                    // [승리 후 포획 실패] 다시 포획/그냥가기 선택 창을 띄웁니다.
                    BattleMessage = Loc.T("battle.throwAgain");
                    IsCatchOffered = true;
                }
                else
                {
                    // [전투 중 포획 실패] 배틀이 안 끝났으므로 팝업 없이 적의 턴으로 넘깁니다!
                    await EnemyTurnAction(false);
                }
            }
        }

        // [시퀀스 4-C] 야생에서 도망가기
        public async void LeaveWildBattle()
        {
            IsCatchOffered = false;
            BattleMessage = Loc.F("battle.leave", EnemyName);
            await Task.Delay(1500);

            // 도망 후 야생 보상으로 이동
            await ProcessWildBattleRewardsAsync();
        }

        // [시퀀스 5] 야생 전용 보상 및 종료
        private async Task ProcessWildBattleRewardsAsync()
        {
            Random rand = new Random();
            string dropMessage = "";

            if (rand.Next(100) < 50)
            {
                int itemRoll = rand.Next(100);
                if (itemRoll < 50) { AddItem(ItemDex.MonsterBall, 1); dropMessage = Loc.F("battle.drop", ItemDex.Get(ItemDex.MonsterBall).Name); }
                else
                {
                    int potionRoll = rand.Next(100);
                    if (potionRoll < 60) { AddItem(ItemDex.Potion, 1); dropMessage = Loc.F("battle.drop", ItemDex.Get(ItemDex.Potion).Name); }
                    else if (potionRoll < 90) { AddItem(ItemDex.SuperPotion, 1); dropMessage = Loc.F("battle.drop", ItemDex.Get(ItemDex.SuperPotion).Name); }
                    else { AddItem(ItemDex.HyperPotion, 1); dropMessage = Loc.F("battle.drop.rare", ItemDex.Get(ItemDex.HyperPotion).Name); }
                }
            }

            if (!string.IsNullOrEmpty(dropMessage))
            {
                BattleMessage = dropMessage;
                await Task.Delay(2000);
            }

            if (rand.Next(100) < WILD_SHARD_CHANCE)
            {
                string? shardMessage = GiveDailyShard(WILD, rand);
                if (shardMessage != null)
                {
                    BattleMessage = shardMessage;
                    await Task.Delay(2000);
                }
            }

            CloseBattle();
        }

        #endregion

        #region 체육관 시스템 (Gym System)
        private int _gymBadges = 0;
        public int GymBadges { get => _gymBadges; set => SetProperty(ref _gymBadges, value); }

        private bool _isGymBattle = false;
        [JsonIgnore] public bool IsGymBattle { get => _isGymBattle; set => SetProperty(ref _isGymBattle, value); }

        private bool _isGymConfirmOpen;
        [JsonIgnore] public bool IsGymConfirmOpen { get => _isGymConfirmOpen; set => SetProperty(ref _isGymConfirmOpen, value); }

        private GymLeaderInfo? _selectedGymLeader;
        [JsonIgnore] public GymLeaderInfo? SelectedGymLeader { get => _selectedGymLeader; set { if (SetProperty(ref _selectedGymLeader, value)) OnPropertyChanged(nameof(GymChallengePrompt)); } }
        [JsonIgnore] public string GymChallengePrompt => Loc.F("gym.challenge.prompt", SelectedGymLeader?.GymName);

        // 이미 이긴 체육관이면 오늘 남은 재도전 보상 횟수를 알려 줍니다. (처음 도전하는 체육관이면 빈 글)
        [JsonIgnore] public bool IsGymRematchPrompt => SelectedGymLeader != null && _selectedGymIndex < GymBadges;
        [JsonIgnore] public string GymRewardNote => !IsGymRematchPrompt ? "" : GymRewardsLeft > 0 ? Loc.F("gym.rematch", GymRewardsLeft) : Loc.T("gym.rematchDone");

        private int _selectedGymIndex;
        private bool _isGymRematch; // 이미 배지를 받은 체육관에 다시 도전 중
        public void PromptGymChallenge(int gymIndex)
        {
            if (IsEgg || IsSleeping || Ceremony != 0 || IsAnyMiniGameOpen || IsBattleOpen || IsSwapMode) return;

            var leader = GymManager.GetLeader(gymIndex);
            if (leader == null || gymIndex > GymBadges) return;

            _selectedGymIndex = gymIndex;
            SelectedGymLeader = leader;
            OnPropertyChanged(nameof(IsGymRematchPrompt)); OnPropertyChanged(nameof(GymRewardNote));
            IsGymConfirmOpen = true;
        }

        public void ConfirmGymChallenge() { IsGymConfirmOpen = false; StartSpecificGymBattle(_selectedGymIndex); }
        public void CancelGymChallenge() { IsGymConfirmOpen = false; }

        public async void StartSpecificGymBattle(int gymIndex)
        {
            if (IsEgg || IsSleeping || Ceremony != 0 || IsAnyMiniGameOpen || IsBattleOpen || IsSwapMode) return;

            var leader = GymManager.GetLeader(gymIndex);
            if (leader == null || gymIndex > GymBadges) return;

            _selectedGymIndex = gymIndex;
            _isGymRematch = gymIndex < GymBadges;
            BeginBattleSession();

            IsProfileOpen = false; _isCounterReady = false;
            IsBattleResolved = false; IsCatchOffered = false; IsAttackMenuOpen = false; IsEnemyVisible = true;
            IsSkillLearnMenuOpen = false; IsSkillReplaceMenuOpen = false;
            IsGymBattle = true;
            ResetMegaForBattle();

            PlayerAilment = SkillAilment.None;
            _playerAilmentTurns = 0;
            _playerBadPoisonTurnCount = 0;

            EnemyAilment = SkillAilment.None;
            _enemyAilmentTurns = 0;
            _enemyBadPoisonTurnCount = 0;

            EnemySpeciesId = leader.PokemonSpeciesId;
            _enemySpriteFileName = SpriteForms.BaseFileName(EnemySpeciesId); // 관장 포켓몬은 기본 모습
            IsEnemyShiny = false; // 바로 전에 만난 야생이 이로치였어도 표시가 남지 않게
            EnemyLevel = leader.Level;
            PlayerMaxHp = CombatMaxHp; PlayerHp = PlayerMaxHp;

            var enemyInfo = PokemonDex.Get(EnemySpeciesId);
            int enemyBaseHp = enemyInfo != null ? enemyInfo.BaseHp : 50;

            EnemyMaxHp = (int)(BattleCalculator.MaxHp(enemyBaseHp, BattleCalculator.GYM_GENE, EnemyLevel) * BattleCalculator.GYM_BONUS);
            EnemyHp = EnemyMaxHp;

            GenerateEnemySkills(); // 관장 레벨까지 배우는 자력기 중 자기 타입/위력 높은 기술 우선
            UpdateEnemyAnimation(ANIM_IDLE);

            IsBattleOpen = true; IsPlayerTurn = false;
            BattleMessage = Loc.F("battle.gym.intro", leader.LeaderName);

            await Task.Delay(2000);
            BattleMessage = Loc.T("battle.choose");
            IsPlayerTurn = true;
        }
        #endregion
    }
}