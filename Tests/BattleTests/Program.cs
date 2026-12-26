// 전투 규칙 회귀 테스트. 실행 방법은 BattleTests.csproj 참고
using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Collections.Generic;
using TamaPoke.Models;
using System.Linq;
using TamaPoke.Utils;
using TamaPoke.Utils.Cloud;

static class T
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static int fails = 0;
    static PokemonState New(int me, int foe)
    {
        var p = new PokemonState { SpeciesId = me, AgeMinutes = 35 * 60 };
        p.EnemySpeciesId = foe; p.EnemyLevel = 35;
        p.IsBattleOpen = true; p.PlayerMaxHp = 500; p.PlayerHp = 500; p.EnemyMaxHp = 500; p.EnemyHp = 500;
        return p;
    }
    static Task PlayerAct(PokemonState p, SkillInfo s) => (Task)typeof(PokemonState).GetMethod("PlayerActAsync", F)!.Invoke(p, new object[] { s, new Random() })!;
    static Task EnemyAct(PokemonState p, SkillInfo s) => (Task)typeof(PokemonState).GetMethod("EnemyActAsync", F)!.Invoke(p, new object[] { s, false, new Random() })!;
    static int[] Stages(PokemonState p, string n) => (int[])typeof(PokemonState).GetField(n, F)!.GetValue(p)!;
    static SkillInfo Sure(int id) { var m = SkillDex.GetSkill(id)!; return new SkillInfo { Id = m.Id, NameKo = m.NameKo, Type = m.Type, Category = m.Category, Power = m.Power, Accuracy = 0, Ailment = m.Ailment, AilmentChance = m.Ailment != SkillAilment.None ? 100 : 0, StatChanges = m.StatChanges, StatTarget = m.StatTarget, StatChance = m.StatChanges != null ? 100 : 0, Priority = m.Priority, MinHits = m.MinHits, MaxHits = m.MaxHits, Drain = m.Drain, CritRate = m.CritRate, FlinchChance = m.FlinchChance }; }
    static void Check(string name, bool ok, string detail) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}  [{detail}]"); if (!ok) fails++; }

    // 소수점 버림 때문에 절반 값은 1 차이까지 허용하지 않고, 원래 값의 절반 버림 또는 올림과 비교합니다.
    static int BurnHalf(int full) => full <= 1 ? 1 : full / 2;
    const int SANDSHREW = 27, GASTLY = 92, PIKACHU = 25, RATTATA = 19;
    static async Task Run()
    {
        // 화상: 물리 데미지만 절반 (같은 조건에서 화상 유무 비교)
        async Task<int> Mine(int move, SkillAilment a) { while (true) { var q = New(RATTATA, PIKACHU); q.PlayerAilment = a; await PlayerAct(q, Sure(move)); if (!q.BattleMessage.Contains("급소")) return 500 - q.EnemyHp; } }
        async Task<int> Foes(int move, SkillAilment a) { while (true) { var q = New(PIKACHU, RATTATA); q.EnemyAilment = a; await EnemyAct(q, Sure(move)); if (!q.BattleMessage.Contains("급소")) return 500 - q.PlayerHp; } }
        int a1 = await Mine(33, SkillAilment.None), a2 = await Mine(33, SkillAilment.Burn);
        Check("내 물리기 화상 절반 (몸통박치기)", a2 == BurnHalf(a1), $"{a1} → {a2}");
        int s1 = await Mine(55, SkillAilment.None), s2 = await Mine(55, SkillAilment.Burn);
        Check("내 특수기 화상 영향 없음 (물대포)", s1 == s2, $"{s1} → {s2}");
        int b1 = await Foes(33, SkillAilment.None), b2 = await Foes(33, SkillAilment.Burn);
        Check("상대 물리기 화상 절반 (몸통박치기)", b2 == BurnHalf(b1), $"{b1} → {b2}");
        int f1 = await Foes(55, SkillAilment.None), f2 = await Foes(55, SkillAilment.Burn);
        Check("상대 특수기 화상 영향 없음 (물대포)", f1 == f2, $"{f1} → {f2}");
        // ---- 스프라이트 새 버전 확인 ----
        {
            var now = new DateTime(2026, 11, 4, 0, 0, 0, DateTimeKind.Utc);
            var st = new SpriteUpdateChecker.State();
            Check("기록 없으면 기준만 잡고 안내 안 함", !SpriteUpdateChecker.ApplyCheckResult(st, "A", now) && st.Sha == "A" && st.LastNotifiedUtc == null, $"{st.Sha}");
            Check("같은 커밋이면 안내 안 함", !SpriteUpdateChecker.ApplyCheckResult(st, "A", now), "");
            Check("바뀌면 안내", SpriteUpdateChecker.ApplyCheckResult(st, "B", now) && st.LastNotifiedUtc == now && st.Sha == "A", "받기 전이므로 기록은 그대로");
            Check("한 달 안에는 또 바뀌어도 안내 안 함", !SpriteUpdateChecker.ApplyCheckResult(st, "C", now.AddDays(29)), "29일");
            Check("한 달이 지나면 다시 안내", SpriteUpdateChecker.ApplyCheckResult(st, "D", now.AddDays(59)), "59일");
            var due = new SpriteUpdateChecker.State { LastCheckUtc = now };
            Check("확인은 하루 한 번", !SpriteUpdateChecker.IsCheckDue(due, now.AddHours(23)) && SpriteUpdateChecker.IsCheckDue(due, now.AddHours(24)) && SpriteUpdateChecker.IsCheckDue(new SpriteUpdateChecker.State(), now), "");

            // 실제 GitHub 응답(curl로 저장)과 파일 저장. 이 환경은 .NET 네트워크가 막혀 있어 네트워크 실패 경로도 함께 확인합니다.
            string json = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "gh_commits.json"));
            string? real = SpriteUpdateChecker.ParseLatestSha(json);
            Check("실제 GitHub 응답에서 커밋 번호를 읽음", real?.Length == 40, real ?? "null");
            System.IO.Directory.CreateDirectory(AppPaths.SpriteFolder);
            string file = System.IO.Path.Combine(AppPaths.SpriteFolder, "sprite_version.json");
            SpriteUpdateChecker.MarkInstalled(real);
            var saved = SpriteUpdateChecker.LoadState();
            Check("받은 뒤 기록하고 파일에서 다시 읽음", saved.Sha == real && saved.LastNotifiedUtc == null && saved.LastCheckUtc != null, "");
            SpriteUpdateChecker.MarkInstalled(null);
            Check("커밋을 못 받았으면 기록을 비움", SpriteUpdateChecker.LoadState().Sha == null && SpriteUpdateChecker.LoadState().LastCheckUtc == null, "");
            System.IO.File.WriteAllText(file, "깨진 파일");
            Check("기록 파일이 깨져도 멈추지 않음", SpriteUpdateChecker.LoadState().Sha == null, "");
            SpriteUpdateChecker.MarkInstalled("옛날커밋");
            var offline = SpriteUpdateChecker.LoadState(); offline.LastCheckUtc = null;
            System.IO.File.WriteAllText(file, System.Text.Json.JsonSerializer.Serialize(offline));
            bool ahead = await SpriteUpdateChecker.CheckForUpdateAsync();
            bool again = await SpriteUpdateChecker.CheckForUpdateAsync();
            Check("실제 서버: 레포가 앞서면 안내하고, 바로 다시 확인하면 안내 안 함", ahead && !again && SpriteUpdateChecker.LoadState().Sha == "옛날커밋", $"{ahead}, {again}");
            System.IO.File.Delete(file);
        }

        // ---- 프로그램 새 버전 안내 기록 ----
        {
            string notice = System.IO.Path.Combine(AppContext.BaseDirectory, "update_notice.txt");
            if (System.IO.File.Exists(notice)) System.IO.File.Delete(notice);
            Check("새 버전은 처음 한 번 안내", AppVersionUpdater.TryMarkNotified("9.9.9.9"), "");
            Check("같은 버전은 다시 안내 안 함", !AppVersionUpdater.TryMarkNotified("9.9.9.9"), "");
            Check("더 새 버전은 다시 안내", AppVersionUpdater.TryMarkNotified("9.9.9.10"), "");
            System.IO.File.Delete(notice);
            // 현재 버전을 1.0.0.0으로 만들어 서버 버전이 항상 새 버전이 되게 합니다. (빌드가 테스트 폴더에 실제 version.json을 복사합니다)
            string localVersionFile = System.IO.Path.Combine(AppContext.BaseDirectory, "version.json");
            if (System.IO.File.Exists(localVersionFile)) System.IO.File.Delete(localVersionFile);
            var live = await AppVersionUpdater.CheckForNewVersionToNotifyAsync();
            Check("실제 서버: 새 버전을 받아 한 번 안내", live != null && new Version(live.Version) > new Version("1.0.0.0") && System.IO.File.ReadAllText(notice) == live.Version, live?.Version ?? "null");
            Check("실제 서버: 다시 확인하면 안내 안 함", await AppVersionUpdater.CheckForNewVersionToNotifyAsync() == null, "");
            System.IO.File.Delete(notice);
            string? liveSha = await SpriteUpdateChecker.GetLatestShaAsync();
            Check("실제 서버: 스프라이트 레포 최신 커밋", liveSha?.Length == 40, liveSha ?? "null");
        }

        // ---- 웹 버전에서 나온 버그 확인 ----
        {
            var g = New(RATTATA, PIKACHU); g.IsGymBattle = true; g.EnemySpeciesId = RATTATA;
            int gymEnemy = g.EnemySpeciesId; int gymHp = g.EnemyHp;
            g.StartWildBattle(autoEncounter: true);
            g.StartWildBattle();
            Check("체육관 배틀 중에는 야생 배틀이 시작되지 않음", g.IsGymBattle && g.IsBattleOpen && g.EnemySpeciesId == gymEnemy && g.EnemyHp == gymHp, $"상대 {g.EnemySpeciesId}");
            Check("체육관 배틀 문구", g.MoodText == Loc.T("mood.gymBattle"), g.MoodText);
            g.IsGymBattle = false;
            Check("야생 배틀 문구", g.MoodText == Loc.T("mood.battle"), g.MoodText);

            bool CanAuto(PokemonState q) => (bool)typeof(PokemonState).GetProperty("CanAutoEncounter", F)!.GetValue(q)!;
            var m = new PokemonState { SpeciesId = RATTATA, AgeMinutes = 60 };
            Check("메뉴가 없으면 자동 출현 가능", CanAuto(m), "");
            m.IsPartyOpen = true; Check("파티 창이 열려 있으면 자동 출현 안 함", !CanAuto(m), ""); m.IsPartyOpen = false;
            m.IsDexOpen = true; Check("도감이 열려 있으면 자동 출현 안 함", !CanAuto(m), ""); m.IsDexOpen = false;
            m.IsInventoryOpen = true; Check("가방이 열려 있으면 자동 출현 안 함", !CanAuto(m), ""); m.IsInventoryOpen = false;
            PokemonState.IsModalWindowOpen = true; Check("설정 창이 열려 있으면 자동 출현 안 함", !CanAuto(m), ""); PokemonState.IsModalWindowOpen = false;

            var tauros = new PartyMember { SpeciesId = 128, SpriteFileName = "p0128_paldea.bin" };
            var plain = new PartyMember { SpeciesId = 128, SpriteFileName = "p0128.bin" };
            Check("파티: 폼에 맞는 타입", tauros.Type1Display == "FIGHTING" && tauros.Type2Display == "", $"{tauros.Type1Display}/{tauros.Type2Display}");
            Check("파티: 기본 폼은 원래 타입", plain.Type1Display == "NORMAL" && plain.Type2Display == "", $"{plain.Type1Display}/{plain.Type2Display}");
        }

        // ---- 배틀의 폼 타입 ----
        {
            PokemonInfo Info(PokemonState q, string prop) => (PokemonInfo)typeof(PokemonState).GetProperty(prop, F)!.GetValue(q)!;
            // SpriteFileName은 실제 파일이 있을 때만 그 이름을 돌려주므로 테스트용 빈 파일을 둡니다.
            System.IO.Directory.CreateDirectory(AppPaths.SpriteFolder);
            System.IO.File.WriteAllBytes(AppPaths.SpritePath("p0128_paldea.bin"), Array.Empty<byte>());
            var mine = New(128, RATTATA); mine.SpriteFileName = "p0128_paldea.bin";
            Check("내 폼 타입 (팔데아 켄타로스 = 격투)", Info(mine, "MyBattleInfo").Type1 == PokemonType.Fighting && Info(mine, "MyBattleInfo").Type2 == PokemonType.None, $"{Info(mine, "MyBattleInfo").Type1}");
            var plainMe = New(128, RATTATA); plainMe.SpriteFileName = "p0128.bin";
            Check("기본 폼은 원래 타입 (노말)", Info(plainMe, "MyBattleInfo").Type1 == PokemonType.Normal, $"{Info(plainMe, "MyBattleInfo").Type1}");
            Check("폼이 달라도 종족값은 그대로", Info(mine, "MyBattleInfo").BaseAtk == Info(plainMe, "MyBattleInfo").BaseAtk && Info(mine, "MyBattleInfo").BaseAtk > 0, "");

            var foe = New(RATTATA, 128); SetF(foe, "_enemySpriteFileName", "p0128_paldea.bin");
            Check("상대 폼 타입", Info(foe, "EnemyBattleInfo").Type1 == PokemonType.Fighting, $"{Info(foe, "EnemyBattleInfo").Type1}");
            await PlayerAct(foe, Sure(16));
            int formHit = 500 - foe.EnemyHp;
            var foe2 = New(RATTATA, 128); SetF(foe2, "_enemySpriteFileName", "p0128.bin");
            await PlayerAct(foe2, Sure(16));
            Check("비행 기술이 격투 폼에 효과가 굉장함", foe.BattleMessage.Contains("굉장") && !foe2.BattleMessage.Contains("굉장"), $"{formHit} / {500 - foe2.EnemyHp}");

            var ghostFoe = New(128, GASTLY); ghostFoe.SpriteFileName = "p0128_paldea.bin";
            await PlayerAct(ghostFoe, Sure(2));
            Check("내 격투 폼의 격투 기술 자속 + 고스트에 0배", ghostFoe.EnemyHp == 500, $"HP {ghostFoe.EnemyHp}");
            var normalMove = New(128, GASTLY); normalMove.SpriteFileName = "p0128_paldea.bin";
            bool stabOn = BattleCalculator.StabMultiplier(PokemonType.Fighting, Info(normalMove, "MyBattleInfo")) == 1.5 && BattleCalculator.StabMultiplier(PokemonType.Normal, Info(normalMove, "MyBattleInfo")) == 1.0;
            Check("폼 타입으로 자속 계산 (격투 1.5배, 노말 1배)", stabOn, "");
            System.IO.File.Delete(AppPaths.SpritePath("p0128_paldea.bin"));
        }

        // ---- 대체 모션 ----
        {
            var img = System.Windows.Media.Imaging.BitmapSource.Create(1, 1, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, new byte[4], 4); img.Freeze();
            SpriteFrameData F1() => new SpriteFrameData { Image = img, FrameWidth = 1, FrameHeight = 1 };
            var basic = new List<SpriteFrameData?>(); for (int i = 0; i <= 12; i++) basic.Add(F1());
            int R(IReadOnlyList<SpriteFrameData?> l, int a) => PokemonState.ResolveMotion(l, a);
            Check("모션이 있으면 그대로", R(basic, PokemonState.ANIM_ATTACK) == PokemonState.ANIM_ATTACK, "");
            Check("먹기 → 연속", R(basic, PokemonState.ANIM_EAT) == PokemonState.ANIM_DOUBLE, "");
            Check("포즈 → 깡총", R(basic, PokemonState.ANIM_POSE) == PokemonState.ANIM_HOP, "");
            Check("심호흡 → 기 모으기", R(basic, PokemonState.ANIM_DEEPBREATH) == PokemonState.ANIM_CHARGE, "");
            Check("잠깐 나오는 아픔 모션 → 맞는 모션", R(basic, PokemonState.ANIM_PAIN) == PokemonState.ANIM_HURT && R(basic, PokemonState.ANIM_SINK) == PokemonState.ANIM_HURT, "");
            int RC(IReadOnlyList<SpriteFrameData?> l, int a) => PokemonState.ResolveMotion(l, a, continuous: true);
            Check("계속 유지되는 상태는 대기 (응가, 배고픔, 우울, 기운 없음)", RC(basic, PokemonState.ANIM_PAIN) == PokemonState.ANIM_IDLE && RC(basic, PokemonState.ANIM_CRINGE) == PokemonState.ANIM_IDLE && RC(basic, PokemonState.ANIM_SINK) == PokemonState.ANIM_IDLE && RC(basic, PokemonState.ANIM_EVENTSLEEP) == PokemonState.ANIM_IDLE, "");
            Check("다른 모션은 계속 재생이어도 대체 적용", RC(basic, PokemonState.ANIM_EAT) == PokemonState.ANIM_DOUBLE && RC(basic, PokemonState.ANIM_FLOAT) == PokemonState.ANIM_ROTATE, "");
            Check("기운 없음 → 잠", R(basic, PokemonState.ANIM_EVENTSLEEP) == PokemonState.ANIM_SLEEP, "");
            Check("대체가 없는 모션 → 대기", R(basic, PokemonState.ANIM_SIT) == PokemonState.ANIM_IDLE, "");
            var mid = new List<SpriteFrameData?>(basic); mid[PokemonState.ANIM_SWING] = null;
            Check("대체 모션도 없으면 그다음 (당기기 → 휘두르기 → 공격)", R(mid, PokemonState.ANIM_PULL) == PokemonState.ANIM_ATTACK, "");
            var only = new List<SpriteFrameData?> { null, null, null, F1() };
            Check("대기도 없으면 첫 번째 모션", R(only, PokemonState.ANIM_EAT) == 3, "");
            Check("아무것도 없으면 -1", R(new List<SpriteFrameData?> { null }, PokemonState.ANIM_EAT) == -1, "");
            var full = new List<SpriteFrameData?>(); for (int i = 0; i <= 34; i++) full.Add(F1());
            Check("전용 모션이 있으면 전용 모션", R(full, PokemonState.ANIM_EAT) == PokemonState.ANIM_EAT, "");
            Check("전용 모션이 있으면 계속 유지 상태도 전용 모션", RC(full, PokemonState.ANIM_PAIN) == PokemonState.ANIM_PAIN, "");
        }

        // ---- 작은 문제 수정 ----
        {
            var ds2 = SkillDex.GetSkill(3)!; var kick = SkillDex.GetSkill(24)!; var roll = SkillDex.GetSkill(205)!; var plainS = SkillDex.GetSkill(33)!;
            Check("AI 기대 위력: 일반 기술은 그대로", BattleCalculator.ExpectedPower(plainS) == plainS.Power, $"{plainS.Power}");
            Check("AI 기대 위력: 2~5회는 평균 3.1배", BattleCalculator.ExpectedPower(ds2) == (int)(ds2.Power * 3.1), $"{ds2.Power} → {BattleCalculator.ExpectedPower(ds2)}");
            Check("AI 기대 위력: 고정 2회는 2배", BattleCalculator.ExpectedPower(kick) == kick.Power * 2, $"{kick.Power} → {BattleCalculator.ExpectedPower(kick)}");
            Check("AI 기대 위력: 구르기는 3배", BattleCalculator.ExpectedPower(roll) == roll.Power * 3, $"{BattleCalculator.ExpectedPower(roll)}");
            int Motion(PokemonState q) => (int)typeof(PokemonState).GetField("_enemyMotion", F)!.GetValue(q)!;
            int Cur(PokemonState q) => (int)typeof(PokemonState).GetField("_currentActionId", F)!.GetValue(q)!;
            int EnemyTimer(PokemonState q) => (int)typeof(PokemonState).GetField("_enemyTempActionTimer", F)!.GetValue(q)!;
            var faintA = New(RATTATA, PIKACHU); await PlayerAct(faintA, Sure(33));
            Check("상대가 살아 있으면 맞는 모션", Motion(faintA) == PokemonState.ANIM_HURT, $"{Motion(faintA)}");
            var faintB = New(RATTATA, PIKACHU); faintB.EnemyHp = 1; await PlayerAct(faintB, Sure(33));
            Check("상대가 쓰러지면 기절 모션 유지", Motion(faintB) == PokemonState.ANIM_FAINT && EnemyTimer(faintB) == 0, $"{Motion(faintB)}, 타이머 {EnemyTimer(faintB)}");
            var faintC = New(RATTATA, PIKACHU); faintC.PlayerHp = 1; await EnemyAct(faintC, Sure(33));
            Check("내 포켓몬이 쓰러지면 기절 모션", Cur(faintC) == PokemonState.ANIM_FAINT, $"{Cur(faintC)}");
            faintC.CloseBattle();
            Check("배틀이 끝나면 기절 모션 해제", Cur(faintC) != PokemonState.ANIM_FAINT, $"{Cur(faintC)}");
            Check("버전 확인: 실제 서버 응답", (await AppVersionUpdater.CheckForUpdatesAsync()).Succeeded, "");
            var newer = AppVersionUpdater.ParseServerVersion("{\"Version\":\"9.0.0.0\",\"DownloadUrl\":\"u\"}", "1.0.0.0");
            Check("버전 확인: 새 버전 있음", newer.Succeeded && newer.NewVersion?.Version == "9.0.0.0", "");
            var sameVersion = AppVersionUpdater.ParseServerVersion("{\"Version\":\"1.0.0.0\"}", "1.0.0.0");
            Check("버전 확인: 최신 버전", sameVersion.Succeeded && sameVersion.NewVersion == null, "");
            var broken = AppVersionUpdater.ParseServerVersion("{\"Version\":\"abc\"}", "1.0.0.0");
            Check("버전 확인: 깨진 버전은 실패", !broken.Succeeded && broken.NewVersion == null, "");
            Check("버전 확인: 깨진 응답은 실패", !AppVersionUpdater.ParseServerVersion("not json", "1.0.0.0").Succeeded, "");

            Check("AI 확실한 위력: 구르기는 첫 타격만", BattleCalculator.SurePower(roll) == roll.Power, $"{BattleCalculator.SurePower(roll)}");
            Check("AI 확실한 위력: 2~5회는 2회만큼", BattleCalculator.SurePower(ds2) == ds2.Power * 2, $"{BattleCalculator.SurePower(ds2)}");
            Check("AI 확실한 위력: 고정 2회와 일반 기술", BattleCalculator.SurePower(kick) == kick.Power * 2 && BattleCalculator.SurePower(plainS) == plainS.Power, "");
            var koFoe = New(RATTATA, 74); koFoe.EnemySkills = new[] { 205, 33, 0, 0 }; koFoe.EnemyLevel = 50; koFoe.AgeMinutes = 60;
            int ChoosePick() => ((SkillInfo)typeof(PokemonState).GetMethod("ChooseEnemySkill", F)!.Invoke(koFoe, null)!).Id;
            koFoe.PlayerHp = 1; int rollAtOneHp = Count(() => ChoosePick() == 205 || ChoosePick() == 33, 50);
            Check("AI 선택이 예외 없이 동작", rollAtOneHp == 50, "");

            var faintTick = New(RATTATA, PIKACHU); faintTick.EnemyHp = 1; await PlayerAct(faintTick, Sure(33));
            typeof(PokemonState).GetMethod("MainLoopTimer_Tick", F)!.Invoke(faintTick, new object?[] { null, EventArgs.Empty });
            Check("쓰러진 상대는 타이머로 일어서지 않음", Motion(faintTick) == PokemonState.ANIM_FAINT, $"{Motion(faintTick)}");
        }

        // ---- 메가진화 상태로 패배 ----
        {
            var mg = New(RATTATA, PIKACHU); mg.PlayerHp = 1;
            typeof(PokemonState).GetProperty("ActiveMegaForm", F)!.SetValue(mg, new MegaFormInfo { SpeciesId = RATTATA, Form = "mega" });
            await EnemyAct(mg, Sure(33));
            int timerBefore = (int)typeof(PokemonState).GetField("_tempActionTimer", F)!.GetValue(mg)!;
            mg.CloseBattle();
            int timerAfter = (int)typeof(PokemonState).GetField("_tempActionTimer", F)!.GetValue(mg)!;
            int actionAfter = (int)typeof(PokemonState).GetField("_currentActionId", F)!.GetValue(mg)!;
            Check("메가진화로 져도 메가가 풀림", mg.ActiveMegaForm == null, "");
            Check("메가진화로 져도 기절 모션이 남지 않음", timerBefore > 1000 && timerAfter == 0 && actionAfter != PokemonState.ANIM_FAINT, $"타이머 {timerBefore} → {timerAfter}, 모션 {actionAfter}");
            var nm = New(RATTATA, PIKACHU); nm.PlayerHp = 1;
            await EnemyAct(nm, Sure(33)); nm.CloseBattle();
            Check("메가가 아니어도 기절 모션 해제", (int)typeof(PokemonState).GetField("_tempActionTimer", F)!.GetValue(nm)! == 0, "");
        }

        // ---- 기술 효과 6종 ----
        PokemonState p;
        var rnd = new Random(1);
        int Count(Func<bool> f, int n = 24000) { int c = 0; for (int i = 0; i < n; i++) if (f()) c++; return c; }
        double r0 = Count(() => BattleCalculator.RollCrit(new SkillInfo(), rnd)) / 24000.0, r1 = Count(() => BattleCalculator.RollCrit(new SkillInfo { CritRate = 1 }, rnd)) / 24000.0, r6 = Count(() => BattleCalculator.RollCrit(new SkillInfo { CritRate = 6 }, rnd)) / 24000.0;
        Check("급소 확률 (단계0 약 4.2%, 단계1 약 12.5%, 단계6 100%)", Math.Abs(r0 - 1 / 24.0) < 0.006 && Math.Abs(r1 - 0.125) < 0.01 && r6 == 1, $"{r0:P1}, {r1:P1}, {r6:P0}");
        var counts = new int[7]; var ds = new SkillInfo { MinHits = 2, MaxHits = 5 }; for (int i = 0; i < 20000; i++) counts[BattleCalculator.RollHitCount(ds, rnd)]++;
        Check("연속 횟수 분포 35/35/15/15", counts[1] == 0 && counts[6] == 0 && Math.Abs(counts[2] / 200.0 - 35) < 2 && Math.Abs(counts[3] / 200.0 - 35) < 2 && Math.Abs(counts[4] / 200.0 - 15) < 2 && Math.Abs(counts[5] / 200.0 - 15) < 2, $"2:{counts[2]} 3:{counts[3]} 4:{counts[4]} 5:{counts[5]}");
        Check("고정 2회/단일 기술", BattleCalculator.RollHitCount(SkillDex.GetSkill(24)!, rnd) == 2 && BattleCalculator.RollHitCount(SkillDex.GetSkill(33)!, rnd) == 1, $"두번차기 {SkillDex.GetSkill(24)!.MaxHits}");

        // 연속 공격: 실제 턴
        p = New(RATTATA, PIKACHU); await PlayerAct(p, Sure(3));
        Check("연속뺨치기: 2~5번 맞힘", System.Text.RegularExpressions.Regex.IsMatch(p.BattleMessage, "^[2-5]번 맞혔다") && p.EnemyHp < 500, $"\"{p.BattleMessage}\", HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); p.EnemyHp = 1; await PlayerAct(p, Sure(3));
        Check("연속 공격 중 쓰러지면 멈춤", p.EnemyHp == 0 && p.BattleMessage.StartsWith("1번"), $"\"{p.BattleMessage}\"");

        // 흡수 / 반동
        p = New(RATTATA, PIKACHU); p.PlayerHp = 100; int e0 = p.EnemyHp; await PlayerAct(p, Sure(72));
        int dmg = e0 - p.EnemyHp; Check("메가드레인: 입힌 만큼의 50% 회복", p.PlayerHp == 100 + Math.Max(1, dmg / 2), $"데미지 {dmg}, HP 100 → {p.PlayerHp}");
        p = New(RATTATA, PIKACHU); e0 = p.EnemyHp; await PlayerAct(p, Sure(38));
        dmg = e0 - p.EnemyHp; Check("이판사판태클: 33% 반동", p.PlayerHp == 500 - Math.Max(1, dmg * 33 / 100), $"데미지 {dmg}, HP 500 → {p.PlayerHp}, \"{p.BattleMessage}\"");
        p = New(PIKACHU, RATTATA); p.EnemyHp = 100; int m0 = p.PlayerHp; await EnemyAct(p, Sure(72));
        dmg = m0 - p.PlayerHp; Check("상대 메가드레인도 회복", p.EnemyHp == 100 + Math.Max(1, dmg / 2), $"데미지 {dmg}, 상대 HP 100 → {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); p.PlayerHp = 1; await PlayerAct(p, Sure(38));
        Check("반동으로 내가 쓰러질 수 있음", p.PlayerHp == 0, $"HP {p.PlayerHp}");

        // 풀죽음
        var bite = Sure(44); bite.FlinchChance = 100;
        p = New(RATTATA, PIKACHU); await PlayerAct(p, bite); int hp0 = p.PlayerHp; await EnemyAct(p, Sure(33));
        Check("먼저 맞은 상대는 풀죽어 못 움직임", p.PlayerHp == hp0 && p.BattleMessage.Contains("풀이 죽어"), $"\"{p.BattleMessage}\"");
        await (Task)typeof(PokemonState).GetMethod("FinishTurnAsync", F)!.Invoke(p, null)!; await EnemyAct(p, Sure(33));
        Check("다음 턴에는 다시 움직임", p.PlayerHp < hp0, $"HP {hp0} → {p.PlayerHp}");
        p = New(PIKACHU, RATTATA); await EnemyAct(p, bite); int eh0 = p.EnemyHp; await PlayerAct(p, Sure(33));
        Check("내 포켓몬도 풀죽음", p.EnemyHp == eh0 && p.BattleMessage.Contains("풀이 죽어"), $"\"{p.BattleMessage}\"");

        // 우선도
        bool First(PokemonState q, SkillInfo a, SkillInfo b) => (bool)typeof(PokemonState).GetMethod("DecidePlayerFirst", F)!.Invoke(q, new object[] { a, b, rnd })!;
        p = New(RATTATA, PIKACHU); var tackle = SkillDex.GetSkill(33)!; var quick = SkillDex.GetSkill(98)!; var focus = SkillDex.GetSkill(264)!;
        Check("우선도 높으면 항상 먼저 (전광석화)", Count(() => First(p, quick, tackle), 300) == 300 && Count(() => First(p, tackle, quick), 300) == 0, $"우선도 {quick.Priority}");
        Check("우선도 낮으면 항상 나중 (힘껏펀치)", Count(() => First(p, focus, tackle), 300) == 0, $"{focus.NameKo} 우선도 {focus.Priority}");
        int same = Count(() => First(p, tackle, tackle), 3000); Check("같은 우선도는 스피드 + 20% 규칙", same > 0 && same < 3000, $"{same}/3000");

        // 속이기: 첫 행동에만 성공
        var fake = Sure(252); Check("속이기 데이터", fake.Priority == 3 && fake.FlinchChance == 100 && fake.IsFirstTurnOnly && SkillDex.GetSkill(660)!.Priority == 2, $"{fake.NameKo}, {SkillDex.GetSkill(660)!.NameKo}");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, fake); int fh = p.EnemyHp; bool ok1 = fh < 500;
        await (Task)typeof(PokemonState).GetMethod("FinishTurnAsync", F)!.Invoke(p, null)!; await PlayerAct(p, fake);
        Check("속이기: 첫 번째 성공, 두 번째 실패", ok1 && p.EnemyHp == fh && p.BattleMessage.Contains("실패"), $"HP 500 → {fh} → {p.EnemyHp}, \"{p.BattleMessage}\"");
        p = New(RATTATA, PIKACHU); p.EnemySkills = new[] { 252, 33, 0, 0 }; typeof(PokemonState).GetField("_enemyHasMoved", F)!.SetValue(p, true);
        var choose = typeof(PokemonState).GetMethod("ChooseEnemySkill", F)!;
        Check("상대 AI는 첫 턴 뒤 속이기를 안 고름", Count(() => ((SkillInfo)choose.Invoke(p, null)!).Id == 252, 200) == 0, "200회");

        // ---- 조건이 있는 기술 ----
        void SetF(PokemonState q, string n, object? v) => typeof(PokemonState).GetField(n, F)!.SetValue(q, v);
        Task Finish(PokemonState q) => (Task)typeof(PokemonState).GetMethod("FinishTurnAsync", F)!.Invoke(q, null)!;
        var dream = Sure(138); var snore = Sure(173); var focusP = Sure(264); var trap = Sure(704); var sucker = Sure(389); var clap = Sure(909);
        // 꿈먹기
        p = New(RATTATA, PIKACHU); await PlayerAct(p, dream);
        Check("꿈먹기: 깨어 있으면 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); p.EnemyAilment = SkillAilment.Sleep; p.PlayerHp = 100; await PlayerAct(p, dream);
        Check("꿈먹기: 잠들어 있으면 데미지+회복", p.EnemyHp < 500 && p.PlayerHp > 100, $"상대 {p.EnemyHp}, 나 {p.PlayerHp}");
        // 코골기
        p = New(RATTATA, PIKACHU); await PlayerAct(p, snore);
        Check("코골기: 깨어 있으면 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); p.PlayerAilment = SkillAilment.Sleep; SetF(p, "_playerAilmentTurns", 5); await PlayerAct(p, snore);
        Check("코골기: 잠든 채로 공격", p.EnemyHp < 500 && p.PlayerAilment == SkillAilment.Sleep, $"HP {p.EnemyHp}, {p.PlayerAilment}");
        p = New(RATTATA, PIKACHU); p.PlayerAilment = SkillAilment.Sleep; SetF(p, "_playerAilmentTurns", 5); await PlayerAct(p, Sure(33));
        Check("대조: 잠들면 다른 기술은 못 씀", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        p = New(PIKACHU, RATTATA); p.EnemyAilment = SkillAilment.Sleep; SetF(p, "_enemyAilmentTurns", 5); await EnemyAct(p, snore);
        Check("상대 코골기: 잠든 채로 공격", p.PlayerHp < 500, $"HP {p.PlayerHp}");
        // 힘껏펀치 / 트랩셸
        p = New(RATTATA, PIKACHU); await EnemyAct(p, Sure(33)); await PlayerAct(p, focusP);
        Check("힘껏펀치: 먼저 맞으면 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("집중"), $"\"{p.BattleMessage}\"");
        p = New(RATTATA, PIKACHU); await EnemyAct(p, Sure(45)); await PlayerAct(p, focusP);
        Check("힘껏펀치: 변화 기술만 받으면 성공", p.EnemyHp < 500, $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, trap);
        Check("트랩셸: 안 맞으면 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); await EnemyAct(p, Sure(55)); await PlayerAct(p, trap);
        Check("트랩셸: 특수 공격을 맞아도 실패", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); await EnemyAct(p, Sure(33)); await PlayerAct(p, trap);
        Check("트랩셸: 물리 공격을 맞으면 성공", p.EnemyHp < 500, $"HP {p.EnemyHp}");
        await Finish(p); int th = p.EnemyHp; await PlayerAct(p, trap);
        Check("트랩셸: 다음 턴에는 기록이 지워짐", p.EnemyHp == th, $"HP {th} → {p.EnemyHp}");
        // 기습 / 질풍신뢰
        p = New(RATTATA, PIKACHU); SetF(p, "_enemyChoice", SkillDex.GetSkill(45)); await PlayerAct(p, sucker);
        Check("기습: 상대가 변화 기술이면 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); SetF(p, "_enemyChoice", SkillDex.GetSkill(33)); await PlayerAct(p, sucker);
        Check("기습: 상대가 공격 기술이면 성공", p.EnemyHp < 500, $"HP {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, clap);
        Check("질풍신뢰: 상대 선택이 없으면 실패", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        p = New(PIKACHU, RATTATA); await EnemyAct(p, sucker);
        Check("상대 기습: 내가 회피/아이템이면 실패", p.PlayerHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.PlayerHp}");
        // 상대 AI
        var pick = typeof(PokemonState).GetMethod("ChooseEnemySkill", F)!;
        p = New(RATTATA, PIKACHU); p.EnemySkills = new[] { 138, 173, 33, 0 };
        Check("상대 AI: 조건 안 맞으면 꿈먹기/코골기 안 고름", Count(() => ((SkillInfo)pick.Invoke(p, null)!).Id != 33, 200) == 0, "200회");
        p = New(RATTATA, PIKACHU); p.EnemySkills = new[] { 138, 0, 0, 0 }; p.PlayerAilment = SkillAilment.Sleep;
        Check("상대 AI: 내가 잠들면 꿈먹기 사용", ((SkillInfo)pick.Invoke(p, null)!).Id == 138, "");

        // ---- 여러 턴 기술과 남은 조건 ----
        object? Lk(PokemonState q, string side) => typeof(PokemonState).GetField(side, F)!.GetValue(q);
        SkillInfo? Forced(object lk) => (SkillInfo?)lk.GetType().GetField("Forced")!.GetValue(lk);
        var tackleS = Sure(33); var solar = Sure(76); var fly = Sure(19); var beam = Sure(63); var outrage = Sure(200);

        p = New(RATTATA, PIKACHU); await PlayerAct(p, solar);
        Check("솔라빔 1턴: 모으기만", p.EnemyHp == 500 && p.BattleMessage.Contains("모으") && Forced(Lk(p, "_playerLock")!)?.Id == 76, $"HP {p.EnemyHp}, {p.BattleMessage}");
        await PlayerAct(p, solar);
        Check("솔라빔 2턴: 공격 후 해제", p.EnemyHp < 500 && Forced(Lk(p, "_playerLock")!) == null, $"HP {p.EnemyHp}");

        p = New(RATTATA, PIKACHU); await PlayerAct(p, fly); int fh0 = p.PlayerHp;
        Check("공중날기 1턴: 숨음", !p.IsPlayerVisible && p.BattleMessage.Contains("숨"), $"보임 {p.IsPlayerVisible}");
        await EnemyAct(p, tackleS);
        Check("숨은 동안 공격이 빗나감", p.PlayerHp == fh0 && p.BattleMessage.Contains("빗나"), p.BattleMessage);
        await PlayerAct(p, fly);
        Check("공중날기 2턴: 나와서 공격", p.IsPlayerVisible && p.EnemyHp < 500, $"HP {p.EnemyHp}");
        await EnemyAct(p, tackleS);
        Check("나온 뒤에는 맞음", p.PlayerHp < fh0, $"HP {p.PlayerHp}");
        p = New(RATTATA, PIKACHU); await EnemyAct(p, fly);
        Check("상대도 숨음", !p.IsEnemyVisible, "");
        await PlayerAct(p, tackleS); Check("숨은 상대에게 빗나감", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        await PlayerAct(p, Sure(14)); Check("숨은 상대가 있어도 칼춤은 성공", Stages(p, "_playerStages")[0] == 2, $"공격 단계 {Stages(p, "_playerStages")[0]}");

        p = New(RATTATA, PIKACHU); await PlayerAct(p, beam); int bh = p.EnemyHp;
        Check("파괴광선: 맞히면 재충전 예약", bh < 500 && Forced(Lk(p, "_playerLock")!)?.Id == 63, $"HP {bh}");
        await PlayerAct(p, beam);
        Check("다음 턴은 쉼", p.EnemyHp == bh && p.BattleMessage.Contains("반동") && Forced(Lk(p, "_playerLock")!) == null, p.BattleMessage);
        await PlayerAct(p, beam);
        Check("그다음 턴은 다시 사용 가능", p.EnemyHp < bh, $"HP {p.EnemyHp}");

        p = New(RATTATA, GASTLY); await PlayerAct(p, beam);
        Check("0배로 안 맞으면 재충전 없음", Forced(Lk(p, "_playerLock")!) == null, "");

        var locks = new List<int>();
        for (int i = 0; i < 12; i++)
        {
            p = New(RATTATA, PIKACHU); p.EnemyMaxHp = 99999; p.EnemyHp = 99999;
            int turns = 0; do { await PlayerAct(p, outrage); turns++; } while (Forced(Lk(p, "_playerLock")!) != null && turns < 9);
            locks.Add(turns);
        }
        Check("역린: 2~3턴 고정 후 풀림", locks.All(t => t is 2 or 3), string.Join(",", locks));
        p = New(RATTATA, PIKACHU); await PlayerAct(p, outrage); p.PlayerAilment = SkillAilment.Sleep; SetF(p, "_playerAilmentTurns", 5); await PlayerAct(p, outrage);
        Check("역린 중 잠들면 끊김", Forced(Lk(p, "_playerLock")!) == null, "");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, fly); p.PlayerAilment = SkillAilment.Sleep; SetF(p, "_playerAilmentTurns", 5); await PlayerAct(p, fly);
        Check("숨은 뒤 잠들면 나타남", p.IsPlayerVisible && Forced(Lk(p, "_playerLock")!) == null, "");

        // 턴 흐름 전체: 메뉴 없이 자동 진행
        p = New(RATTATA, PIKACHU); p.EnemySkills = new[] { 33, 0, 0, 0 }; p.IsPlayerTurn = true;
        await p.ExecuteSkillTurnAsync(Sure(76));
        Check("전체 턴: 솔라빔이 자동으로 2턴째까지 진행", p.EnemyHp < 500 && p.IsPlayerTurn && Forced(Lk(p, "_playerLock")!) == null && p.BattleMessage == Loc.T("battle.choose"), $"HP {p.EnemyHp}, 메뉴 {p.IsPlayerTurn}");
        p = New(RATTATA, PIKACHU); p.EnemySkills = new[] { 63, 0, 0, 0 };
        var ch = (SkillInfo)pick.Invoke(p, null)!;
        await EnemyAct(p, Sure(63)); var ch2 = (SkillInfo)pick.Invoke(p, null)!;
        Check("상대 AI: 재충전 턴은 그 기술로 고정", ch.Id == 63 && ch2.Id == 63 && Forced(Lk(p, "_enemyLock")!) != null, "");

        // 싱크로노이즈
        p = New(RATTATA, PIKACHU); await PlayerAct(p, Sure(485));
        Check("싱크로노이즈: 타입 다르면 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.EnemyHp}");
        p = New(RATTATA, RATTATA); await PlayerAct(p, Sure(485));
        Check("싱크로노이즈: 타입 같으면 성공", p.EnemyHp < 500, $"HP {p.EnemyHp}");
        // 불사르기
        const int CHARMANDER = 4;
        p = New(RATTATA, PIKACHU); await PlayerAct(p, Sure(682));
        Check("불사르기: 불꽃 타입 아니면 실패", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        p = New(CHARMANDER, PIKACHU); await PlayerAct(p, Sure(682)); int bu = p.EnemyHp;
        await PlayerAct(p, Sure(682));
        Check("불사르기: 맞히면 불꽃을 잃어 다시 못 씀", bu < 500 && p.EnemyHp == bu && p.BattleMessage.Contains("실패"), $"HP 500 → {bu} → {p.EnemyHp}");
        var info = (PokemonInfo)typeof(PokemonState).GetProperty("MyBattleInfo", F)!.GetValue(p)!;
        Check("잃은 타입이 상성 계산에 반영", info.Type1 == PokemonType.None && BattleCalculator.TypeMultiplier(PokemonType.Water, info) == 1.0, $"물 → {BattleCalculator.TypeMultiplier(PokemonType.Water, info)}배");
        // 비장의무기
        p = New(RATTATA, PIKACHU); p.Skills = new[] { 387, 33, 45, 0 }; await PlayerAct(p, Sure(387));
        Check("비장의무기: 다른 기술을 안 썼으면 실패", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        await PlayerAct(p, tackleS); await PlayerAct(p, Sure(45)); int lr = p.EnemyHp; await PlayerAct(p, Sure(387));
        Check("비장의무기: 다 쓰면 성공", p.EnemyHp < lr, $"HP {lr} → {p.EnemyHp}");
        p = New(RATTATA, PIKACHU); p.Skills = new[] { 387, 0, 0, 0 }; await PlayerAct(p, Sure(387));
        Check("비장의무기: 다른 기술이 없으면 실패", p.EnemyHp == 500, $"HP {p.EnemyHp}");
        // 트림, 아이언롤러
        Check("트림/아이언롤러는 후보에서 제외", !SkillDex.GetSkill(562)!.IsSupported && !SkillDex.GetSkill(798)!.IsSupported, "");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, Sure(562));
        Check("이미 배운 트림은 실패", p.EnemyHp == 500 && p.BattleMessage.Contains("실패"), $"HP {p.EnemyHp}");

        // ---- 구르기, 소란피기, 묶기 ----
        int Rolls(PokemonState q) { var l = Lk(q, "_playerLock")!; return (int)l.GetType().GetField("RollCount")!.GetValue(l)!; }
        var rollout = Sure(205); var uproar = Sure(253); var bind = Sure(20);
        p = New(RATTATA, PIKACHU); p.EnemyMaxHp = 999999; p.EnemyHp = 999999;
        var rollDmg = new List<int>(); int rt = 0;
        do { int before = p.EnemyHp; await PlayerAct(p, rollout); rollDmg.Add(before - p.EnemyHp); rt++; } while (Forced(Lk(p, "_playerLock")!) != null && rt < 9);
        Check("구르기: 5턴 고정, 위력이 계속 커짐", rt == 5 && Rolls(p) == 5 && rollDmg[4] > rollDmg[0] * 4, string.Join(" → ", rollDmg));
        p = New(RATTATA, PIKACHU); await PlayerAct(p, rollout); await EnemyAct(p, fly); await PlayerAct(p, rollout);
        Check("구르기: 빗나가면 끊기고 위력 초기화", Forced(Lk(p, "_playerLock")!) == null && Rolls(p) == 0, p.BattleMessage);

        p = New(RATTATA, PIKACHU); rt = 0;
        do { await PlayerAct(p, uproar); rt++; } while (Forced(Lk(p, "_playerLock")!) != null && rt < 9);
        Check("소란피기: 3턴 고정", rt == 3, $"{rt}턴");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, uproar); await EnemyAct(p, Sure(47));
        Check("소란피기 중에는 잠들지 않음", p.PlayerAilment == SkillAilment.None, $"{p.PlayerAilment}, {p.BattleMessage}");
        p = New(RATTATA, PIKACHU); p.EnemyAilment = SkillAilment.Sleep; await PlayerAct(p, uproar);
        Check("소란피기: 잠든 상대를 깨움", p.EnemyAilment == SkillAilment.None, $"{p.EnemyAilment}");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, uproar); await PlayerAct(p, uproar); await PlayerAct(p, uproar); await Finish(p); await EnemyAct(p, Sure(47));
        Check("소란피기가 끝나면 다시 잠듦", p.PlayerAilment == SkillAilment.Sleep, $"{p.PlayerAilment}");

        p = New(RATTATA, PIKACHU); await PlayerAct(p, bind); int bh0 = p.EnemyHp;
        int trapTurns = (int)typeof(PokemonState).GetField("_enemyTrapTurns", F)!.GetValue(p)!;
        Check("조이기: 4~5턴 묶임", trapTurns is 4 or 5 && p.BattleMessage.Contains("갇혔"), $"{trapTurns}턴, {p.BattleMessage}");
        await Finish(p);
        Check("조이기: 턴이 끝나면 최대 체력 1/8 데미지", p.EnemyHp == bh0 - 62, $"HP {bh0} → {p.EnemyHp}");
        for (int i = 1; i < trapTurns; i++) await Finish(p);
        int afterAll = p.EnemyHp; await Finish(p);
        Check("조이기: 턴이 다 되면 풀림", afterAll == bh0 - 62 * trapTurns && p.EnemyHp == afterAll, $"HP {bh0} → {afterAll} → {p.EnemyHp}");
        p = New(GASTLY, RATTATA); await EnemyAct(p, bind);
        Check("0배면 묶이지 않음", (int)typeof(PokemonState).GetField("_playerTrapTurns", F)!.GetValue(p)! == 0, "");
        p = New(RATTATA, PIKACHU); await EnemyAct(p, bind); p.IsPlayerTurn = true;
        await p.ExecuteTurnAsync(BattleAction.Run);
        Check("묶이면 도망칠 수 없고 턴도 안 씀", p.IsBattleOpen && p.IsPlayerTurn && p.BattleMessage.Contains("도망칠 수 없"), p.BattleMessage);
        p = New(RATTATA, PIKACHU); p.EnemyHp = 1; await PlayerAct(p, bind);
        Check("쓰러뜨리면 묶지 않음", (int)typeof(PokemonState).GetField("_enemyTrapTurns", F)!.GetValue(p)! == 0, "");
        Check("묶기 기술 번호 확인", new[] { 20, 35, 83, 128, 250, 328, 463 }.All(i => SkillDex.GetSkill(i)?.IsTrapping == true), string.Join(",", new[] { 20, 35, 83, 128, 250, 328, 463 }.Select(i => SkillDex.GetSkill(i)?.NameKo)));

        // 1, 2: 내 공격 0배 → 데미지 0, 추가 효과 없음
        p = New(PIKACHU, SANDSHREW);
        await PlayerAct(p, Sure(85)); // 10만볼트 → 땅
        Check("내 공격 0배 (10만볼트→모래두지)", p.EnemyHp == 500 && p.EnemyAilment == SkillAilment.None, $"HP {p.EnemyHp}, {p.EnemyAilment}, \"{p.BattleMessage}\"");
        p = New(RATTATA, GASTLY);
        await PlayerAct(p, Sure(33)); // 몸통박치기 → 고스트
        Check("내 공격 0배 (몸통박치기→고오스)", p.EnemyHp == 500, $"HP {p.EnemyHp}, \"{p.BattleMessage}\"");
        // 상대 공격 0배
        p = New(SANDSHREW, PIKACHU);
        await EnemyAct(p, Sure(85));
        Check("상대 공격 0배 (10만볼트→내 모래두지)", p.PlayerHp == 500 && p.PlayerAilment == SkillAilment.None, $"HP {p.PlayerHp}, {p.PlayerAilment}, \"{p.BattleMessage}\"");
        // 대조군: 일반 공격은 그대로
        p = New(PIKACHU, RATTATA);
        await PlayerAct(p, Sure(85));
        Check("대조: 10만볼트→꼬렛은 데미지+마비", p.EnemyHp < 500 && p.EnemyAilment == SkillAilment.Paralysis, $"HP {p.EnemyHp}, {p.EnemyAilment}");
        // 3: 전기자석파 → 땅 무효, 다른 타입은 걸림
        p = New(PIKACHU, SANDSHREW);
        await PlayerAct(p, Sure(86));
        Check("전기자석파→땅 무효", p.EnemyAilment == SkillAilment.None, $"{p.EnemyAilment}, \"{p.BattleMessage}\"");
        p = New(SANDSHREW, PIKACHU);
        await EnemyAct(p, Sure(86));
        Check("상대 전기자석파→내 땅 무효", p.PlayerAilment == SkillAilment.None, $"{p.PlayerAilment}, \"{p.BattleMessage}\"");
        p = New(PIKACHU, RATTATA);
        await PlayerAct(p, Sure(86));
        Check("대조: 전기자석파→꼬렛 마비", p.EnemyAilment == SkillAilment.Paralysis, $"{p.EnemyAilment}");
        // 다른 변화 기술은 원작대로 0배 타입에도 통함
        p = New(RATTATA, GASTLY);
        await PlayerAct(p, Sure(47));
        Check("노래하기→고스트는 통함", p.EnemyAilment == SkillAilment.Sleep, $"{p.EnemyAilment}");
        p = New(RATTATA, GASTLY);
        await PlayerAct(p, Sure(45));
        Check("울음소리→고스트는 통함", Stages(p, "_enemyStages")[(int)BattleStat.Attack] == -1, $"공격 단계 {Stages(p, "_enemyStages")[0]}");
        // 4: 쓰러진 상대에게 상태이상 안 걸림
        p = New(PIKACHU, RATTATA); p.EnemyHp = 1;
        await PlayerAct(p, Sure(85));
        Check("쓰러진 상대에게 안 걸림", p.EnemyHp == 0 && p.EnemyAilment == SkillAilment.None, $"HP {p.EnemyHp}, {p.EnemyAilment}");
        p = New(RATTATA, PIKACHU); p.PlayerHp = 1;
        await EnemyAct(p, Sure(85));
        Check("쓰러진 내 포켓몬에게 안 걸림", p.PlayerHp == 0 && p.PlayerAilment == SkillAilment.None, $"HP {p.PlayerHp}, {p.PlayerAilment}");
    }

    // 클라우드 세이브: PC ↔ 웹 세이브 변환 (네트워크 없이)
    static void CloudTests()
    {
        // 모습 이름
        Check("모습: 파일 → 폼", WebSaveConverter.FormFromFile("p0025_Shiny_Female.bin", 25) == "Shiny_Female" && WebSaveConverter.FormFromFile("p0025.bin", 25) == "" && WebSaveConverter.FormFromFile("p0000.bin", -1) == "", "");
        Check("모습: 폼 → 파일", WebSaveConverter.FileFromForm(19, "Alola") == "p0019_Alola.bin" && WebSaveConverter.FileFromForm(19, "") == "p0019.bin" && WebSaveConverter.FileFromForm(-1, "Shiny") == "p0000.bin", "");

        // PC 세이브에 실제로 있는 이름인지 (이름이 다르면 조용히 안 옮겨지므로)
        var real = new PokemonState { SpeciesId = 25, AgeMinutes = 600, Fullness = 55, Bond = 70, IsShiny = true, MistakeCooldown = 12 };
        real.Daily = new DailyRewards { Date = new DateOnly(2026, 12, 26), Counts = { ["gym"] = 2, ["game.Ball"] = 1 } };
        var realNode = System.Text.Json.Nodes.JsonNode.Parse(real.SerializeForCloud())!.AsObject();
        var missing = WebSaveConverter.SharedKeys.Where(k => !realNode.ContainsKey(k)).ToList();
        Check("공유 항목이 모두 PC 세이브에 있음", missing.Count == 0, string.Join(",", missing));

        // PC → 웹: 대표는 파티에서 빠지고, 웹 전용 값은 바탕에서 지킴
        string pcJson = """
        { "SpeciesId": 25, "SpriteFileName": "p0025_Shiny.bin", "AgeMinutes": 125, "Fullness": 40, "IsShiny": true,
          "Genes": { "HpGene": 101, "AtkGene": 102, "DefGene": 103, "SpeGene": 104 }, "Skills": [85, 0, 0, 0],
          "GymBadges": 3, "MegaShards": { "venusaurite": 2 }, "UnlockedPokemon": [1, 25], "LastPlayedDate": "2026-12-17T00:00:00+09:00",
          "Party": [
            { "SpeciesId": 25, "SpriteFileName": "p0025_Shiny.bin", "Level": 3, "AgeMinutes": 125, "Genes": { "HpGene": 101, "AtkGene": 102, "DefGene": 103, "SpeGene": 104 } },
            { "SpeciesId": 19, "Name": "꼬렛", "SpriteFileName": "p0019_Alola.bin", "Level": 5, "AgeMinutes": 250, "Skills": [33, 0, 0, 0], "Genes": { "HpGene": 90, "AtkGene": 90, "DefGene": 90, "SpeGene": 90 } }
          ],
          "Inventory": [ { "ItemId": "monsterball", "Quantity": 4 }, { "ItemId": "potion", "Quantity": 2 } ],
          "IsMuted": true }
        """;
        string baseWeb = """
        { "SaveVersion": 1, "SpeciesId": 1, "SpriteForm": "", "AgeMinutes": 60, "AgeSeconds": 30, "EvolvedFromSpeciesId": 7, "IsMuted": false,
          "SurvivalBestScore": 999, "ArenaNickname": "Ash", "Settings": { "FarewellAgeDays": 5 }, "Party": [], "Items": { "potion": 9 } }
        """;
        var web = System.Text.Json.Nodes.JsonNode.Parse(WebSaveConverter.ToWeb(pcJson, baseWeb))!;
        Check("PC→웹: 대표 값과 모습", (int)web["SpeciesId"]! == 25 && (string)web["SpriteForm"]! == "Shiny" && (int)web["Fullness"]! == 40 && (int)web["GymBadges"]! == 3, web.ToJsonString()[..120]);
        Check("PC→웹: 파티에 대표가 빠짐", web["Party"]!.AsArray().Count == 1 && (int)web["Party"]![0]!["SpeciesId"]! == 19 && (string)web["Party"]![0]!["SpriteForm"]! == "Alola" && web["Party"]![0]!["Level"] == null, web["Party"]!.ToJsonString());
        Check("PC→웹: 가방", (int)web["Items"]!["monsterball"]! == 4 && (int)web["Items"]!["potion"]! == 2, web["Items"]!.ToJsonString());
        Check("PC→웹: 웹 전용 값은 그대로", (int)web["SurvivalBestScore"]! == 999 && (string)web["ArenaNickname"]! == "Ash" && (int)web["Settings"]!["FarewellAgeDays"]! == 5 && (bool)web["IsMuted"]! == false, "");
        Check("PC→웹: 포켓몬이 바뀌면 진화 전 번호/초 초기화", (int)web["EvolvedFromSpeciesId"]! == 0 && (int)web["AgeSeconds"]! == 0, "");

        // 웹 → PC: 대표를 Party[0]에 넣고, PC 전용 값은 바탕에서 지킴
        var pc = System.Text.Json.Nodes.JsonNode.Parse(WebSaveConverter.ToPc(web.ToJsonString(), """{ "IsMuted": true, "PcOnly": 7 }"""))!;
        Check("웹→PC: 대표가 Party[0]", pc["Party"]!.AsArray().Count == 2 && (int)pc["Party"]![0]!["SpeciesId"]! == 25 && (string)pc["Party"]![0]!["SpriteFileName"]! == "p0025_Shiny.bin" && (int)pc["Party"]![0]!["Level"]! == 3, pc["Party"]!.ToJsonString());
        Check("웹→PC: 멤버 모습과 레벨", (string)pc["Party"]![1]!["SpriteFileName"]! == "p0019_Alola.bin" && (int)pc["Party"]![1]!["Level"]! == 5, "");
        Check("웹→PC: 가방", pc["Inventory"]!.AsArray().Any(i => (string)i!["ItemId"]! == "monsterball" && (int)i["Quantity"]! == 4), pc["Inventory"]!.ToJsonString());
        Check("웹→PC: PC 전용 값은 그대로", (bool)pc["IsMuted"]! && (int)pc["PcOnly"]! == 7 && (string)pc["SpriteFileName"]! == "p0025_Shiny.bin", "");

        // 알: 파티에 대표를 넣지 않음
        string eggWeb = """{ "SpeciesId": -1, "SpriteForm": "", "Party": [ { "SpeciesId": 4, "SpriteForm": "", "AgeMinutes": 60 } ], "Items": {} }""";
        var eggPc = System.Text.Json.Nodes.JsonNode.Parse(WebSaveConverter.ToPc(eggWeb, null))!;
        Check("웹→PC: 알이면 파티 그대로", eggPc["Party"]!.AsArray().Count == 1 && (int)eggPc["Party"]![0]!["SpeciesId"]! == 4 && (string)eggPc["SpriteFileName"]! == "p0000.bin", eggPc["Party"]!.ToJsonString());
        var eggBack = System.Text.Json.Nodes.JsonNode.Parse(WebSaveConverter.ToWeb(eggPc.ToJsonString(), eggWeb))!;
        Check("알 세이브 왕복: 파티 멤버가 빠지지 않음", eggBack["Party"]!.AsArray().Count == 1, eggBack["Party"]!.ToJsonString());
        Check("진행 없음 판정", WebSaveConverter.HasNoProgress("""{ "SpeciesId": -1, "UnlockedPokemon": [], "Party": [] }""") && !WebSaveConverter.HasNoProgress(eggWeb), "");

        // 실제 PC 상태로 왕복: 다시 불러올 수 있고, 다시 웹으로 바꾸면 같은 결과 (동기화의 "안 바뀜" 판단이 흔들리지 않음)
        real.Party.Add(new PartyMember { SpeciesId = 19, SpriteFileName = "p0019.bin", AgeMinutes = 120, Level = 3 });
        string realPc = real.SerializeForCloud();
        string web1 = WebSaveConverter.ToWeb(realPc, null);
        string pcBack = WebSaveConverter.ToPc(web1, realPc);
        var loaded = System.Text.Json.JsonSerializer.Deserialize<PokemonState>(pcBack)!;
        Check("왕복: PC가 다시 읽음", loaded.SpeciesId == 25 && loaded.AgeMinutes == 600 && loaded.Fullness == 55 && loaded.Bond == 70 && loaded.IsShiny && loaded.Party.Count == real.Party.Count, $"party {loaded.Party.Count}/{real.Party.Count}");
        Check("왕복: 하루 횟수와 케어 실수 대기", loaded.Daily.Date == real.Daily.Date && loaded.Daily.Counts["gym"] == 2 && loaded.Daily.Counts["game.Ball"] == 1 && loaded.MistakeCooldown == 12, "");
        string web2 = WebSaveConverter.ToWeb(pcBack, web1);
        Check("왕복: 웹 세이브가 그대로", web1 == web2, web1.Length + " / " + web2.Length);

        // 하루 보상 횟수: 날짜가 늦은 쪽, 같은 날이면 항목마다 큰 값
        string Merged(string? pcDaily, string? webDaily)
        {
            string With(string? daily) => daily == null ? """{ "SpeciesId": 25 }""" : $$"""{ "SpeciesId": 25, "Daily": {{daily}} }""";
            return System.Text.Json.Nodes.JsonNode.Parse(WebSaveConverter.ToWeb(With(pcDaily), With(webDaily)))!["Daily"]?.ToJsonString() ?? "없음";
        }
        const string WEB_TODAY = """{"Date":"2026-12-26","Counts":{"gym":3,"shard.wild":1}}""";
        Check("하루 횟수: 같은 날은 큰 값으로 합침", Merged("""{"Date":"2026-12-26","Counts":{"shard.wild":2,"gym":1,"game.Ball":1}}""", WEB_TODAY) == """{"Date":"2026-12-26","Counts":{"gym":3,"shard.wild":2,"game.Ball":1}}""", "");
        Check("하루 횟수: PC가 어제 것이면 서버 것", Merged("""{"Date":"2026-12-25","Counts":{"gym":1}}""", WEB_TODAY) == WEB_TODAY && Merged("""{"Date":"0001-01-01","Counts":{}}""", WEB_TODAY) == WEB_TODAY, "");
        Check("하루 횟수: 서버가 어제 것이면 PC 것", Merged(WEB_TODAY, """{"Date":"2026-12-25","Counts":{"gym":2}}""") == WEB_TODAY, "");
        Check("하루 횟수: 한쪽에만 있으면 그대로", Merged(null, WEB_TODAY) == WEB_TODAY && Merged(WEB_TODAY, null) == WEB_TODAY && Merged(null, null) == "없음", "");
    }

    // 웹판과 맞춘 규칙 (데미지 공식, 관장, 하루 보상, 미니게임, 놔주기 등)
    static async Task RuleTests()
    {
        object? Get(PokemonState q, string name) => typeof(PokemonState).GetField(name, F)?.GetValue(q) ?? typeof(PokemonState).GetProperty(name, F)?.GetValue(q);
        void Set(PokemonState q, string name, object? value) => typeof(PokemonState).GetField(name, F)!.SetValue(q, value);
        object? Call(PokemonState q, string name, params object?[] args) => typeof(PokemonState).GetMethod(name, F)!.Invoke(q, args);
        int Have(PokemonState q, string item) => q.Inventory.FirstOrDefault(i => i.ItemId == item)?.Quantity ?? 0;
        var today = DateOnly.FromDateTime(DateTime.Now);
        PokemonState p;

        // 원작 데미지 공식: (레벨×2÷5+2) × 위력 × 공격 ÷ 방어 ÷ 50 + 2
        Check("데미지 공식과 급소 1.5배", BattleCalculator.RawDamage(50, 100, 50, 1, 1, 1, false, 100) == 90 && BattleCalculator.RawDamage(50, 100, 50, 1, 1, 1, true, 100) == 135, "90 → 135");
        Check("레벨이 높으면 데미지가 커짐", BattleCalculator.RawDamage(5, 50, 50, 1, 1, 1, false, 40) < BattleCalculator.RawDamage(50, 50, 50, 1, 1, 1, false, 40), $"{BattleCalculator.RawDamage(5, 50, 50, 1, 1, 1, false, 40)} < {BattleCalculator.RawDamage(50, 50, 50, 1, 1, 1, false, 40)}");
        Check("효과 없음은 0", BattleCalculator.RawDamage(50, 100, 50, 0, 1, 1, false, 100) == 0, "");

        // 관장: 유전자 31, 문구에 "야생"이 없음
        p = New(PIKACHU, RATTATA); int wildStat = (int)Call(p, "WildStat", 60)!; string wildName = (string)Get(p, "EnemyBattleName")!;
        p.IsGymBattle = true; int gymStat = (int)Call(p, "WildStat", 60)!; string gymName = (string)Get(p, "EnemyBattleName")!;
        Check("관장 능력치는 유전자 31", gymStat == BattleCalculator.Stat(60, BattleCalculator.GYM_GENE, 35) && wildStat == BattleCalculator.Stat(60, BattleCalculator.WILD_GENE, 35) && gymStat > wildStat, $"야생 {wildStat}, 관장 {gymStat}");
        Check("관장 포켓몬 이름에 '야생'이 없음", wildName == Loc.F("battle.wildName", p.EnemyName) && gymName == p.EnemyName, $"{wildName} / {gymName}");

        // 같은 편을 돕는 기술은 자신에게
        Check("일구기·아로마미스트는 자신에게", SkillDex.GetSkill(563)!.StatTarget == StatTarget.User && SkillDex.GetSkill(597)!.StatTarget == StatTarget.User, "");
        p = New(RATTATA, PIKACHU); await PlayerAct(p, Sure(563));
        Check("일구기: 내 공격이 오르고 상대는 그대로", Stages(p, "_playerStages")[(int)BattleStat.Attack] == 1 && Stages(p, "_enemyStages")[(int)BattleStat.Attack] == 0, "");

        // 하루 보상: 상한, 날짜 바뀜, 시계 되돌리기
        // 조각은 이미지가 있는 메가스톤만 나오므로 테스트용 빈 파일을 둡니다. 여러 상태가 동시에 저장하지 않게 저장도 멈춥니다.
        MegaDex.LoadMegaData();
        var stoneForm = MegaDex.AllForms.First(f => !string.IsNullOrEmpty(f.StoneId));
        System.IO.Directory.CreateDirectory(AppPaths.SpriteFolder);
        System.IO.File.WriteAllBytes(AppPaths.SpritePath(stoneForm.SpriteFileName), Array.Empty<byte>());
        PokemonState.IsSavingSuspended = true;
        p = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600, HasMegaRing = true };
        var rand = new Random();
        var shards = Enumerable.Range(0, 5).Select(_ => (string?)Call(p, "GiveDailyShard", "wild", rand)).ToList();
        Check("놀이 조각은 하루 3개까지", shards.Take(3).All(s => s != null) && shards.Skip(3).All(s => s == null) && p.MegaShards.Values.Sum() == 3, $"조각 {p.MegaShards.Values.Sum()}개");
        p.Daily = new DailyRewards { Date = today.AddDays(-1), Counts = { ["gym"] = 3, ["shard.wild"] = 3 } };
        Check("날짜가 바뀌면 다시 받음", p.GymRewardsLeft == 3 && p.Daily.Date == today && p.Daily.Counts.Count == 0, $"{p.Daily.Date}");
        p.Daily = new DailyRewards { Date = today.AddDays(1), Counts = { ["gym"] = 3 } };
        Check("시계를 하루 되돌려도 다시 못 받음", p.GymRewardsLeft == 0 && p.Daily.Date == today.AddDays(1), "");
        p.Daily = new DailyRewards { Date = today.AddDays(30), Counts = { ["gym"] = 2 } };
        Check("날짜가 크게 앞서 있으면 횟수를 둔 채 오늘로", p.GymRewardsLeft == 1 && p.Daily.Date == today, $"{p.Daily.Date}");
        var ringless = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600 };
        Check("메가링이 없으면 횟수를 쓰지 않음", Call(ringless, "GiveDailyShard", "wild", rand) == null && ringless.DailyLeft("shard.wild", 3) == 3, "");

        // 체육관 보상: 첫 승은 그대로, 재도전은 하루 3번까지 고급상처약과 조각
        // 오늘 재도전 보상을 used번 받은 상태에서 이기고, 받은 물건(고급상처약, 상처약, 몬스터볼, 조각)과 배틀 문구를 돌려줍니다.
        async Task<(int[] Got, int Left, List<string> Messages)> Win(bool rematch, int used)
        {
            var q = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600, HasMegaRing = true, IsBattleOpen = true, IsGymBattle = true };
            q.Daily = new DailyRewards { Date = today, Counts = { ["gym"] = used } };
            Set(q, "_isGymRematch", rematch);
            int[] Bag() => new[] { Have(q, ItemDex.HyperPotion), Have(q, ItemDex.Potion), Have(q, ItemDex.MonsterBall), q.MegaShards.Values.Sum() };
            var before = Bag(); var messages = new List<string>();
            q.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(PokemonState.BattleMessage)) messages.Add(q.BattleMessage); };
            await (Task)Call(q, "ProcessGymBattleRewardsAsync")!;
            return (Bag().Zip(before, (now, old) => now - old).ToArray(), q.GymRewardsLeft, messages);
        }
        string Prize(string potion, int potions, int balls) => Loc.F("battle.gym.prizeItems", ItemDex.Get(potion).Name, potions, ItemDex.Get(ItemDex.MonsterBall).Name, balls);
        var wins = await Task.WhenAll(Win(false, 3), Win(true, 0), Win(true, 2), Win(true, 3)); // 서로 다른 세이브라 동시에
        string Got(int i) => $"고급상처약 {wins[i].Got[0]}, 상처약 {wins[i].Got[1]}, 몬스터볼 {wins[i].Got[2]}, 조각 {wins[i].Got[3]}, 남은 횟수 {wins[i].Left}";
        Check("관장 첫 승: 하루 횟수와 상관없이 고급상처약 2, 몬스터볼 3, 조각 3", wins[0].Got.SequenceEqual(new[] { 2, 0, 3, 3 }) && wins[0].Left == 0 && wins[0].Messages.Contains(Prize(ItemDex.HyperPotion, 2, 3)), Got(0));
        Check("재도전 첫 번째: 고급상처약 1, 몬스터볼 1, 조각 1", wins[1].Got.SequenceEqual(new[] { 1, 0, 1, 1 }) && wins[1].Left == 2 && wins[1].Messages.Contains(Prize(ItemDex.HyperPotion, 1, 1)), Got(1));
        Check("재도전 세 번째까지 같은 보상", wins[2].Got.SequenceEqual(new[] { 1, 0, 1, 1 }) && wins[2].Left == 0, Got(2));
        Check("재도전 네 번째부터는 상처약 1, 몬스터볼 1", wins[3].Got.SequenceEqual(new[] { 0, 1, 1, 0 }) && wins[3].Left == 0 && wins[3].Messages.Contains(Prize(ItemDex.Potion, 1, 1)), Got(3));
        System.IO.File.Delete(AppPaths.SpritePath(stoneForm.SpriteFileName));

        // 재도전 안내 문구
        p = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600, GymBadges = 1 };
        p.PromptGymChallenge(0); string rematchNote = p.GymRewardNote;
        p.PromptGymChallenge(1);
        Check("도전 확인: 이긴 체육관만 남은 보상 안내", rematchNote == Loc.F("gym.rematch", 3) && !p.IsGymRematchPrompt && p.GymRewardNote == "", rematchNote);
        p.Daily = new DailyRewards { Date = today, Counts = { ["gym"] = 3 } };
        p.PromptGymChallenge(0);
        Check("도전 확인: 다 받았으면 상처약 안내", p.IsGymRematchPrompt && p.GymRewardNote == Loc.T("gym.rematchDone"), p.GymRewardNote);

        // 미니게임: 게임마다 하루 첫 판 선물
        int Items(PokemonState q) => q.Inventory.Sum(i => i.Quantity);
        p = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600 };
        int had = Items(p);
        Call(p, "EndMiniGameRoutine", MiniGame.Ball, 0, 17, 90); int zero = Items(p) - had; bool stillThere = p.HasBallGift;
        Call(p, "EndMiniGameRoutine", MiniGame.Ball, 3, 17, 90); int one = Items(p) - had; string giftText = p.MoodText;
        Call(p, "EndMiniGameRoutine", MiniGame.Ball, 9, 17, 90); int same = Items(p) - had;
        Call(p, "EndMiniGameRoutine", MiniGame.Memo, 1, 17, 90); int other = Items(p) - had;
        Check("첫 판 선물: 0점은 안 세고, 게임마다 하루 한 번", zero == 0 && stillThere && one == 1 && same == 1 && other == 2, $"{zero}, {one}, {same}, {other}");
        Check("선물 표시: 받은 게임만 꺼짐", !p.HasBallGift && p.HasCatchGift && !p.HasMemoGift && p.HasCleanGift, "");
        Check("첫 판 선물 문구", giftText.StartsWith(Loc.F("reward.firstGame", "|").Split('|')[0]), giftText.Replace("\n", " "));
        var boxes = (ValueTuple<string, int>[])typeof(PokemonState).GetField("PotionBox", F | BindingFlags.Static)!.GetValue(null)!;
        var pick = typeof(PokemonState).GetMethod("PickItem", F | BindingFlags.Static)!;
        var drawn = Enumerable.Range(0, 20000).Select(_ => (string)pick.Invoke(null, new object[] { boxes })!).GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count() / 200.0);
        Check("선물 상자 확률 55/25/15/5", boxes.All(b => Math.Abs(drawn.GetValueOrDefault(b.Item1) - b.Item2) < 2), string.Join(", ", drawn.Select(d => $"{d.Key} {d.Value:0.0}%")));

        // 리듬 메모리: 빠른 입력, 방어 훈련, 그만두기
        PokemonState Memo(params int[] sequence)
        {
            var q = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600, Bond = 10 };
            q.IsMemoGameOpen = true; q.MemoScore = 0;
            Set(q, "_memoSequence", new List<int>(sequence)); Set(q, "_isMemoShowingSequence", false); Set(q, "_memoInputIndex", 0);
            return q;
        }
        p = Memo(0, 1, 2); foreach (int b in new[] { 0, 1, 2 }) p.SubmitMemoInput(b);
        await Task.Delay(400);
        Check("리듬 메모리: 빠르게 눌러도 빠지지 않음", p.MemoScore == 1 && p.IsMemoGameOpen && !p.IsMemoBtn0Lit && !p.IsMemoBtn1Lit && !p.IsMemoBtn2Lit, $"점수 {p.MemoScore}");
        p = Memo(0, 1, 2); p.SubmitMemoInput(0); await Task.Delay(400); int midScore = p.MemoScore; p.SubmitMemoInput(1); await Task.Delay(400); p.SubmitMemoInput(2); await Task.Delay(400);
        Check("리듬 메모리: 천천히 눌러도 그대로", midScore == 0 && p.MemoScore == 1 && p.IsMemoGameOpen, $"점수 {p.MemoScore}");
        p = Memo(0, 1); p.MemoScore = 8; p.SubmitMemoInput(0); p.SubmitMemoInput(3); await Task.Delay(400);
        Check("리듬 메모리: 틀리면 끝나고 방어 훈련 최대 6", !p.IsMemoGameOpen && p.TrDef == 6 && p.Bond == 31 && !p.HasMemoGift, $"방어 {p.TrDef}, 유대 {p.Bond}");
        p = Memo(0, 1); p.MemoScore = 2; p.SubmitMemoInput(3); await Task.Delay(400);
        Check("리듬 메모리: 방어 훈련은 점수만큼", p.TrDef == 2, $"방어 {p.TrDef}");
        p = Memo(0, 1); p.MemoScore = 8; p.SubmitMemoInput(3); p.IsMemoGameOpen = false; await Task.Delay(400);
        Check("리듬 메모리: 반짝이는 중 그만두면 보상 없음", p.TrDef == 0 && p.Bond == 10 && p.HasMemoGift, $"방어 {p.TrDef}, 유대 {p.Bond}");

        // 놔주기, 산책, 메뉴 조건
        p = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600, IsSleeping = true };
        Check("자는 중에도 놔줄 수 있음", p.CanRelease, "");
        p.IsBattleOpen = true; p.StartRelease();
        Check("배틀 중에는 놔줄 수 없음", !p.CanRelease && p.Ceremony == 0, ""); p.IsBattleOpen = false;
        p.IsSwapMode = true;
        Check("교체를 고르는 중에는 놔주기·산책·미니게임·메뉴가 막힘", !p.CanRelease && !p.CanStartWalk && !p.CanStartActivity && !p.CanOpenPanels, ""); p.IsSwapMode = false;
        var egg = new PokemonState();
        bool eggAlone = egg.IsEgg && !egg.CanStartWalk; egg.Party.Add(new PartyMember { SpeciesId = RATTATA });
        Check("알 혼자는 산책을 못 가고, 파티가 있으면 감", eggAlone && egg.CanStartWalk && !egg.CanRelease, "");

        // 파티에서 불러오기: 응가와 케어 실수 대기는 처음부터, 기술이 없으면 배움
        p = new PokemonState { SpeciesId = PIKACHU, AgeMinutes = 600, Poops = 3, MistakeCooldown = 20 };
        p.SyncMainToLeader(); p.Party.Add(new PartyMember { SpeciesId = RATTATA, SpriteFileName = "p0019.bin", AgeMinutes = 1200, Level = 21 });
        p.IsBattleOpen = true; p.SwapMainWithParty(p.Party[1]); bool blocked = p.SpeciesId == PIKACHU; p.IsBattleOpen = false;
        p.SwapMainWithParty(p.Party[1]);
        Check("배틀 중에는 대표를 바꿀 수 없음", blocked, "");
        Check("대표를 바꾸면 응가 0, 기술이 채워짐", p.SpeciesId == RATTATA && p.Poops == 0 && p.MistakeCooldown == 0 && p.SkillCount > 0, $"기술 {p.SkillCount}개");
        p.MistakeCooldown = 17;
        Check("케어 실수 대기 시간이 저장됨", System.Text.Json.JsonSerializer.Deserialize<PokemonState>(p.SerializeForCloud())!.MistakeCooldown == 17, "");

        // 기술을 배운 뒤 안내는 배틀 문구 자리에
        p = New(RATTATA, PIKACHU); p.SkipSkillLearning();
        Check("기술 안내가 배틀 문구에 보임", p.BattleMessage == Loc.T("skill.gaveUp"), p.BattleMessage);
        PokemonState.IsSavingSuspended = false;
    }

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        Loc.Instance.SetLanguage(Loc.Korean);
        PokemonDex.LoadPokemonData(); SkillDex.LoadSkillData();
        Console.WriteLine($"moves {SkillDex.MoveDatabase.Count}, pikachu {PokemonDex.Get(PIKACHU)?.Type1}, sandshrew {PokemonDex.Get(SANDSHREW)?.Type1}, gastly {PokemonDex.Get(GASTLY)?.Type1}/{PokemonDex.Get(GASTLY)?.Type2}");
        try { CloudTests(); }
        catch (Exception ex) { Console.WriteLine(ex); fails++; }
        try { ScreenTests.Run(Check); }
        catch (Exception ex) { Console.WriteLine(ex); fails++; }
        // --cloud: 클라우드 세이브 변환과 게임 화면 연결 테스트만 빠르게 돌립니다.
        if (args.Contains("--cloud")) { Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails; }
        try { Task.Run(RuleTests).GetAwaiter().GetResult(); }
        catch (Exception ex) { Console.WriteLine(ex); fails++; }
        // --rules: 웹판과 맞춘 규칙 테스트까지만 돌립니다. (약 20초)
        if (args.Contains("--rules")) { Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED"); return fails; }
        try { Task.Run(Run).GetAwaiter().GetResult(); }
        catch (Exception ex) { Console.WriteLine(ex); fails++; }
        Console.WriteLine(fails == 0 ? "ALL PASS" : $"{fails} FAILED");
        return fails;
    }
}
