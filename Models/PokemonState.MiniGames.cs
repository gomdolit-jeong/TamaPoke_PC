using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using TamaPoke.Utils.Service;
using TamaPoke.Utils;

namespace TamaPoke.Models
{
    public partial class PokemonState
    {
        public class DirtItem
        {
            public int Id { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
        }

        #region 미니게임 상태 관리 (Mini Games)

        // 🌟 [리팩토링 핵심 2] 모든 미니게임의 진입 불가 조건을 단 하나로 통일했습니다!
        [JsonIgnore]
        public bool CanStartActivity => !(IsEgg || IsSleeping || IsCeremony || IsAnyMiniGameOpen || IsProfileOpen || IsBattleOpen || IsSwapMode);


        private bool _isBallGameOpen = false;
        [JsonIgnore] public bool IsBallGameOpen { get => _isBallGameOpen; set { if (SetProperty(ref _isBallGameOpen, value)) { if (!value) ResetPosition(); OnPropertyChanged(nameof(IsAliveAndNotEgg)); OnPropertyChanged(nameof(MoodText)); } } }

        private bool _isCatchGameOpen = false;
        [JsonIgnore] public bool IsCatchGameOpen { get => _isCatchGameOpen; set { if (SetProperty(ref _isCatchGameOpen, value)) { if (!value) ResetPosition(); OnPropertyChanged(nameof(IsAliveAndNotEgg)); OnPropertyChanged(nameof(MoodText)); } } }

        private bool _isMemoGameOpen = false;
        [JsonIgnore] public bool IsMemoGameOpen { get => _isMemoGameOpen; set { if (SetProperty(ref _isMemoGameOpen, value)) { if (!value) ResetPosition(); OnPropertyChanged(nameof(IsAliveAndNotEgg)); OnPropertyChanged(nameof(MoodText)); } } }

        private bool _isCleanGameOpen = false;
        [JsonIgnore] public bool IsCleanGameOpen { get => _isCleanGameOpen; set { if (SetProperty(ref _isCleanGameOpen, value)) { if (!value) ResetPosition(); OnPropertyChanged(nameof(IsAliveAndNotEgg)); OnPropertyChanged(nameof(MoodText)); } } }

        [JsonIgnore]
        public bool IsAnyMiniGameOpen => IsBallGameOpen || IsCatchGameOpen || IsMemoGameOpen || IsCleanGameOpen;

        // --- 1. Ball Game ---
        private int _gameScore = 0;
        [JsonIgnore] public int GameScore { get => _gameScore; set => SetProperty(ref _gameScore, value); }
        private int _gameHighScore = 0;
        public int GameHighScore { get => _gameHighScore; set => SetProperty(ref _gameHighScore, value); }
        private int _gameMisses = 0;
        [JsonIgnore] public int GameMisses { get => _gameMisses; set => SetProperty(ref _gameMisses, value); }
        private double _ballX = 144;
        [JsonIgnore] public double BallX { get => _ballX; set => SetProperty(ref _ballX, value); }
        private double _ballY = 60;
        [JsonIgnore] public double BallY { get => _ballY; set => SetProperty(ref _ballY, value); }
        private double _ballVelX = 0;
        private double _ballVelY = 0;

        // --- 2. Catch Game ---
        private int _catchScore;
        [JsonIgnore] public int CatchScore { get => _catchScore; set { _catchScore = value; OnPropertyChanged(); } }
        private int _catchHighScore;
        public int CatchHighScore { get => _catchHighScore; set { _catchHighScore = value; OnPropertyChanged(); } }
        private double _catchTimeLeft;
        [JsonIgnore] public double CatchTimeLeft { get => _catchTimeLeft; set { _catchTimeLeft = value; OnPropertyChanged(); } }
        private string _currentFruitIcon = "🍎";
        [JsonIgnore] public string CurrentFruitIcon { get => _currentFruitIcon; set { _currentFruitIcon = value; OnPropertyChanged(); OnPropertyChanged(nameof(CurrentFruitImage)); } }

        // 과일 받기 화면의 픽셀 과일 그림 (Assets/UI/fruit_*.png, 실행 파일에 포함)
        private static readonly Dictionary<string, string> FruitImages = new()
        {
            ["🍎"] = "fruit_apple", ["🍌"] = "fruit_banana", ["🍇"] = "fruit_grapes", ["🍓"] = "fruit_strawberry",
            ["🍊"] = "fruit_orange", ["🍉"] = "fruit_watermelon", ["🍒"] = "fruit_cherry", ["🍑"] = "fruit_peach",
        };
        [JsonIgnore] public string CurrentFruitImage => $"pack://application:,,,/TamaPoke;component/Assets/UI/{(FruitImages.TryGetValue(_currentFruitIcon, out var f) ? f : "fruit_apple")}.png";
        private double _fruitX;
        [JsonIgnore] public double FruitX { get => _fruitX; set { _fruitX = value; OnPropertyChanged(); } }
        private double _fruitY;
        [JsonIgnore] public double FruitY { get => _fruitY; set { _fruitY = value; OnPropertyChanged(); } }

        // --- 3. Memo Game ---
        private int _memoScore;
        [JsonIgnore] public int MemoScore { get => _memoScore; set { _memoScore = value; OnPropertyChanged(); } }
        private int _memoHighScore;
        public int MemoHighScore { get => _memoHighScore; set { _memoHighScore = value; OnPropertyChanged(); } }
        private string _memoStatusText = "";
        [JsonIgnore] public string MemoStatusText { get => _memoStatusText; set { _memoStatusText = value; OnPropertyChanged(); } }
        private bool _isMemoBtn0Lit; [JsonIgnore] public bool IsMemoBtn0Lit { get => _isMemoBtn0Lit; set { _isMemoBtn0Lit = value; OnPropertyChanged(); } }
        private bool _isMemoBtn1Lit; [JsonIgnore] public bool IsMemoBtn1Lit { get => _isMemoBtn1Lit; set { _isMemoBtn1Lit = value; OnPropertyChanged(); } }
        private bool _isMemoBtn2Lit; [JsonIgnore] public bool IsMemoBtn2Lit { get => _isMemoBtn2Lit; set { _isMemoBtn2Lit = value; OnPropertyChanged(); } }
        private bool _isMemoBtn3Lit; [JsonIgnore] public bool IsMemoBtn3Lit { get => _isMemoBtn3Lit; set { _isMemoBtn3Lit = value; OnPropertyChanged(); } }
        private const int MEMO_MAX_TRAINING = 6; // 리듬 메모리 한 판에 오르는 방어 훈련치 (점수만큼, 최대)
        private List<int> _memoSequence = new List<int>();
        private int _memoInputIndex = 0;
        private int _memoPendingInput = -1; // 눌러서 반짝이는 중이고 아직 판정하지 않은 칸 (없으면 -1)
        private int _memoInputSerial;       // 누를 때마다 바뀌는 번호 (먼저 누른 칸의 대기가 나중에 누른 칸을 판정하지 않게)
        private bool _isMemoShowingSequence = false;

        // --- 4. Clean Game ---
        private int _cleanScore;
        [JsonIgnore] public int CleanScore { get => _cleanScore; set { _cleanScore = value; OnPropertyChanged(); } }
        private int _cleanHighScore;
        public int CleanHighScore { get => _cleanHighScore; set { _cleanHighScore = value; OnPropertyChanged(); } }
        private string _cleanStatusText = "";
        [JsonIgnore] public string CleanStatusText { get => _cleanStatusText; set { _cleanStatusText = value; OnPropertyChanged(); } }
        [JsonIgnore] public ObservableCollection<DirtItem> DirtItems { get; } = new();
        private double _dirtSpawnTimer = 0;
        private int _dirtIdCounter = 0;
        #endregion

        #region 미니게임 세부 로직 (Mini Game Details)

        private const int GAME_GIFT_MESSAGE_SECONDS = 6; // 게임 화면이 2초 뒤에 닫히므로, 대기 화면에서 4초쯤 보이게

        // 🌟 [리팩토링 핵심 3] 미니게임 종료 시 반복되던 애니메이션 초기화 로직을 하나로 통합했습니다!
        private void EndMiniGameRoutine(MiniGame game, int score, int actionId = 17, int timer = 90)
        {
            // 게임마다 하루 첫 판은 상자를 하나 줍니다. (한 번도 못 맞힌 판은 세지 않음)
            if (score > 0 && TakeDaily($"game.{game}", 1))
                _ = ShowEventMessageAsync(Loc.F("reward.firstGame", OpenBoxes(1, PotionBox)), GAME_GIFT_MESSAGE_SECONDS);

            ResetPosition();
            PlayTempAction(actionId, timer);
            OnPropertyChanged(nameof(IsPlaying));
            CheckStateAndAnimate();
        }

        public async void TriggerAttackMotion()
        {
            if (!IsCleanGameOpen) return;
            PlaySound(SoundManager.N_TAP);
            UpdateAnimation(6);
            await Task.Delay(500);
            if (IsCleanGameOpen) CheckStateAndAnimate();
        }

        // --- 1. Ball Game ---
        public void StartBallGame()
        {
            if (!CanStartActivity) return; // 🌟 코드가 아주 깔끔해졌습니다!
            IsPlayMenuOpen = false; IsBallGameOpen = true; GameScore = 0; GameMisses = 0; TargetPosX = 0; PosX = 0; RespawnBall(); CheckStateAndAnimate();
        }
        private void RespawnBall() { Random rand = new Random(); BallX = 50 + rand.Next(80); BallY = 40; double sp = 1.2 + GameScore * 0.04; if (sp > 3.0) sp = 3.0; _ballVelX = (rand.Next(2) == 0) ? sp : -sp; _ballVelY = 0; }
        private void StepBallGame()
        {
            double grav = 0.35 + GameScore * 0.01; if (grav > 0.7) grav = 0.7; _ballVelY += grav;
            BallX += _ballVelX; BallY += _ballVelY;

            double dx = BallX - 144; double dy = BallY - 144; double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist > 130)
            {
                double nx = dx / dist; double ny = dy / dist; double dot = _ballVelX * nx + _ballVelY * ny;
                if (dot > 0) { _ballVelX = (_ballVelX - 2 * dot * nx) * 0.85; _ballVelY = (_ballVelY - 2 * dot * ny) * 0.85; }
                BallX = 144 + nx * 130; BallY = 144 + ny * 130;
            }

            if (BallY > 260) { GameMisses++; if (GameMisses >= 3) { EndBallGame(); } else { RespawnBall(); } }

            double chase = (TargetPosX - PosX) * 0.35; if (chase > 12) chase = 12; if (chase < -12) chase = -12;
            PosX += chase; if (chase > 1.0) FlipX = 1; else if (chase < -1.0) FlipX = -1;
        }

        public void TapBall()
        {
            if (!IsBallGameOpen) return;

            double ballCenterX = BallX + 16;
            double ballCenterY = BallY + 16;
            double pokeCenterX = 144 + PosX;
            double pokeCenterY = 160;

            double dx = ballCenterX - pokeCenterX;
            double dy = ballCenterY - pokeCenterY;
            double distance = Math.Sqrt(dx * dx + dy * dy);

            if (distance <= 70)
            {
                GameScore++; double lift = 5.0 + (GameScore > 16 ? 2.5 : GameScore * 0.15); _ballVelY = -lift;
                _ballVelX += dx * 0.05;
                if (_ballVelX > 5.0) _ballVelX = 5.0; if (_ballVelX < -5.0) _ballVelX = -5.0;

                PlayTempAction(10, 15);
                CheckStateAndAnimate();
            }
        }

        private void EndBallGame()
        {
            IsBallGameOpen = false; if (GameScore > GameHighScore) GameHighScore = GameScore;
            int v = TrSpeed + GameScore / 5; TrSpeed = v > 100 ? 100 : v;
            Joy = Clamp100(Joy + 5 + (GameScore > 15 ? 30 : GameScore * 2)); Energy = Math.Max(Energy - (10 + GameScore / 2), 5); Fullness = Math.Max(Fullness - 5, 5);
            int burn = Weight - GameScore * 2; Weight = Math.Max(burn, 0); Bond = Clamp100(Bond + 2);

            EndMiniGameRoutine(MiniGame.Ball, GameScore, 17, 90); // 🌟 5줄이 1줄로 단축!
        }

        // --- 2. Catch Game ---
        public void StartCatchGame()
        {
            if (!CanStartActivity) return; // 🌟 통일된 조건문 적용
            IsPlayMenuOpen = false; IsCatchGameOpen = true; CatchScore = 0; CatchTimeLeft = 10.0; TargetPosX = 0; PosX = 0; FlipX = 1; SpawnFruit(); CheckStateAndAnimate();
        }
        private void SpawnFruit() { FruitY = -30; Random rand = new Random(); FruitX = rand.Next(30, 250); string[] fruits = { "🍎", "🍌", "🍇", "🍓", "🍊", "🍉", "🍒", "🍑" }; CurrentFruitIcon = fruits[rand.Next(fruits.Length)]; }
        private void StepCatchGame()
        {
            CatchTimeLeft -= 0.033; if (CatchTimeLeft <= 0) { CatchTimeLeft = 0; EndCatchGame(); return; }
            double chase = (TargetPosX - PosX) * 0.25; if (chase > 12) chase = 12; if (chase < -12) chase = -12;
            PosX += chase; if (chase > 0.5) FlipX = 1; else if (chase < -0.5) FlipX = -1;
            FruitY += 3.5 + (CatchScore * 0.15);
            double pokeAbsoluteX = 144 + PosX; double pokeAbsoluteY = 170;
            if (FruitY > pokeAbsoluteY - 30 && FruitY < pokeAbsoluteY + 30) { if (Math.Abs(pokeAbsoluteX - FruitX) < 45) { CatchScore++; SpawnFruit(); } }
            if (FruitY > 288) SpawnFruit();
        }
        private void EndCatchGame()
        {
            IsCatchGameOpen = false; if (CatchScore > CatchHighScore) CatchHighScore = CatchScore; TrSpeed = Math.Min(100, TrSpeed + CatchScore / 5); Fullness = Clamp100(Fullness + 10 + CatchScore); Energy = Math.Max(Energy - 10, 5);

            EndMiniGameRoutine(MiniGame.Catch, CatchScore, 17, 90); // 🌟 통합 초기화 로직 적용
        }

        // --- 3. Memo Game ---
        public async void StartMemoGame()
        {
            if (!CanStartActivity) return; // 🌟 통일된 조건문 적용
            IsPlayMenuOpen = false; IsMemoGameOpen = true; MemoScore = 0; _memoSequence.Clear(); _memoSequence.Add(new Random().Next(4)); _isMemoShowingSequence = true; _memoInputIndex = 0; _memoPendingInput = -1; TargetPosX = 0; PosX = 0; FlipX = 1; MemoStatusText = Loc.T("memo.start"); CheckStateAndAnimate(); await Task.Delay(2000); await PlayMemoSequence();
        }
        private async Task PlayMemoSequence()
        {
            _isMemoShowingSequence = true; MemoStatusText = Loc.T("memo.watch"); await Task.Delay(500);
            foreach (int btnIndex in _memoSequence) { if (!IsMemoGameOpen) return; SetMemoBtnState(btnIndex, true); await Task.Delay(400); SetMemoBtnState(btnIndex, false); await Task.Delay(200); }
            _memoInputIndex = 0; _isMemoShowingSequence = false; MemoStatusText = Loc.T("memo.yourTurn");
        }
        private void SetMemoBtnState(int index, bool isLit) { if (index == 0) IsMemoBtn0Lit = isLit; else if (index == 1) IsMemoBtn1Lit = isLit; else if (index == 2) IsMemoBtn2Lit = isLit; else if (index == 3) IsMemoBtn3Lit = isLit; }
        public async void SubmitMemoInput(int btnIndex)
        {
            if (!IsMemoGameOpen) return;
            // 앞에 누른 칸이 아직 반짝이는 중이면 바로 판정하고 다음 칸을 받습니다. (빠르게 눌러도 빠지지 않게)
            if (_memoPendingInput >= 0) ResolveMemoInput();
            if (_isMemoShowingSequence || !IsMemoGameOpen) return;

            PlaySound(SoundManager.N_TAP);
            _memoPendingInput = btnIndex;
            int serial = ++_memoInputSerial;
            SetMemoBtnState(btnIndex, true);
            await Task.Delay(200);
            if (serial == _memoInputSerial && _memoPendingInput >= 0) ResolveMemoInput();
        }

        private async void ResolveMemoInput()
        {
            int btnIndex = _memoPendingInput;
            _memoPendingInput = -1;
            SetMemoBtnState(btnIndex, false);
            if (!IsMemoGameOpen) return; // 반짝이는 동안 그만뒀으면 판정하지 않음

            if (_memoSequence[_memoInputIndex] != btnIndex) { EndMemoGame(); return; }
            if (++_memoInputIndex < _memoSequence.Count) return;

            _isMemoShowingSequence = true; // 다음 순서를 다 보여 줄 때까지 입력을 받지 않음
            MemoScore++;
            _memoSequence.Add(new Random().Next(4));
            MemoStatusText = Loc.T("memo.correct");
            await Task.Delay(1000);
            await PlayMemoSequence();
        }
        private void EndMemoGame()
        {
            MemoStatusText = Loc.T("memo.wrong"); IsMemoGameOpen = false; if (MemoScore > MemoHighScore) MemoHighScore = MemoScore; TrDef = Math.Min(100, TrDef + Math.Min(MemoScore, MEMO_MAX_TRAINING)); Bond = Clamp100(Bond + 5 + (MemoScore * 2)); Energy = Math.Max(Energy - 5, 5); Fullness = Math.Max(Fullness - 2, 5);

            EndMiniGameRoutine(MiniGame.Memo, MemoScore, 17, 90); // 🌟 통합 초기화 로직 적용
        }

        // --- 4. Clean Game ---
        public void StartCleanGame()
        {
            if (!CanStartActivity) return; // 🌟 통일된 조건문 적용
            IsPlayMenuOpen = false; IsCleanGameOpen = true; CleanScore = 0; DirtItems.Clear(); _dirtIdCounter = 0; _dirtSpawnTimer = 0; TargetPosX = 0; TargetPosY = 0; PosX = 0; PosY = 0; FlipX = 1; CleanStatusText = Loc.T("clean.start"); CheckStateAndAnimate();
        }
        private void StepCleanGame()
        {
            double chaseX = (TargetPosX - PosX) * 0.25; if (chaseX > 12) chaseX = 12; if (chaseX < -12) chaseX = -12; PosX += chaseX;
            double chaseY = (TargetPosY - PosY) * 0.25; if (chaseY > 12) chaseY = 12; if (chaseY < -12) chaseY = -12; PosY += chaseY;

            if (chaseX > 0.5) FlipX = 1; else if (chaseX < -0.5) FlipX = -1;

            _dirtSpawnTimer += 0.033; double spawnInterval = Math.Max(0.3, 1.5 - (CleanScore * 0.05));
            if (_dirtSpawnTimer >= spawnInterval) { _dirtSpawnTimer = 0; SpawnDirt(); }
        }
        private void SpawnDirt()
        {
            Random rand = new Random(); double spawnX, spawnY; bool isOverlappingButton;
            do { double angle = rand.NextDouble() * Math.PI * 2; double radius = rand.NextDouble() * 110; spawnX = 144 + Math.Cos(angle) * radius - 15; spawnY = 144 + Math.Sin(angle) * radius - 15; isOverlappingButton = (spawnX > 90 && spawnX < 190 && spawnY > 230); } while (isOverlappingButton);
            DirtItems.Add(new DirtItem { Id = ++_dirtIdCounter, X = spawnX, Y = spawnY });
            if (DirtItems.Count >= 3) EndCleanGame();
        }

        public void TapDirt(int id)
        {
            if (!IsCleanGameOpen) return;
            var dirt = DirtItems.FirstOrDefault(d => d.Id == id);
            if (dirt != null)
            {
                DirtItems.Remove(dirt);
                CleanScore++;
                TriggerAttackMotion();
            }
        }

        private void EndCleanGame()
        {
            if (DirtItems.Count >= 3)
            {
                CleanStatusText = Loc.T("clean.tooMany");
            }
            else
            {
                CleanStatusText = Loc.T("clean.done");
            }

            IsCleanGameOpen = false;

            if (CleanScore > CleanHighScore) CleanHighScore = CleanScore;
            Hygiene = Clamp100(Hygiene + 10 + CleanScore);
            Bond = Clamp100(Bond + 2 + (CleanScore / 5));
            Energy = Math.Max(Energy - 5, 5);

            EndMiniGameRoutine(MiniGame.Clean, CleanScore, 17, 30); // 🌟 통합 초기화 로직 적용 (타이머는 30으로 설정)
        }
        #endregion
    }
}