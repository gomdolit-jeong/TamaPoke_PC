using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using TamaPoke.Models;
using TamaPoke.Utils;
using TamaPoke.Utils.Cloud;
using TamaPoke.Utils.Web;
using TamaPoke.Views.Web;

namespace TamaPoke
{
    public partial class App : System.Windows.Application
    {
        private EventWaitHandle? _showSignal; // 같은 폴더에서 또 켰을 때, 먼저 켜 둔 창을 부르는 신호

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 앱이 시작될 때 포켓몬/기술 데이터를 가장 먼저 메모리에 로드합니다.
            TamaPoke.Utils.Loc.Instance.SetLanguage(TamaPoke.Utils.Loc.ResolveLanguage(TamaPoke.Utils.SettingsManager.Current.Language));
            PokemonDex.LoadPokemonData();
            TamaPoke.Utils.SkillDex.LoadSkillData();
            MegaDex.LoadMegaData();

            if (!WebFiles.Exist) OpenOldScreen(Loc.T("game.noFiles"));
            else if (!WebFiles.HasRuntime()) OpenOldScreen(Loc.T("game.noRuntime"), WebFiles.RUNTIME_URL);
            else OpenGame();
        }

        // 웹판과 같은 게임 화면
        private void OpenGame()
        {
            if (IsAlreadyOpen())
            {
                Shutdown();
                return;
            }

            GameWindow window;
            try
            {
                var account = new CloudAccount();
                window = new GameWindow(WebSaveStore.Open(account), new WebCloud(account));
            }
            catch (Exception ex) // 예전 세이브를 새 화면으로 옮기지 못한 경우
            {
                Console.WriteLine($"세이브 옮기기 실패: {ex}");
                OpenOldScreen(ex.Message);
                return;
            }
            window.PageFailed += ex =>
            {
                OpenOldScreen(ex.Message);
                window.Abandon();
            };
            ThreadPool.RegisterWaitForSingleObject(_showSignal!, (_, _) => Dispatcher.BeginInvoke(window.BringBack), null, Timeout.Infinite, false);
            MainWindow = window;
            window.Open();
        }

        // 예전 WPF 화면. 새 화면에서 키우던 세이브가 이미 있으면, 예전 세이브로 따로 키우게 되지 않도록 까닭만 알리고 끝냅니다.
        private void OpenOldScreen(string reason, string? helpUrl = null)
        {
            Action? openHelp = helpUrl == null ? null : () => Process.Start(new ProcessStartInfo(helpUrl) { UseShellExecute = true });
            if (WebSaveStore.Exists)
            {
                System.Windows.MessageBox.Show(Loc.F("game.cannotOpen", reason), Loc.T("app.name"), MessageBoxButton.OK, MessageBoxImage.Warning);
                openHelp?.Invoke();
                Shutdown();
                return;
            }

            PokemonState.IsSavingSuspended = false;
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
            window.ShowActionBalloon(Loc.T("game.oldScreen.title"), reason, openHelp);
        }

        // 같은 폴더에서 두 번 켜면 같은 세이브를 서로 덮어쓰므로, 먼저 켜 둔 창을 부르고 끝냅니다.
        private bool IsAlreadyOpen()
        {
            string name = "TamaPoke-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(AppPaths.BaseDir.ToLowerInvariant())))[..16];
            for (int i = 0; i < 30; i++) // 업데이트한 뒤처럼 앞의 것이 꺼지는 중일 수 있어서 3초까지 기다려 봅니다.
            {
                _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, name, out bool isFirst);
                if (isFirst) return false;
                if (i == 0)
                {
                    WindowNative.AllowOthersToFront();
                    _showSignal.Set();
                }
                _showSignal.Dispose();
                Thread.Sleep(100);
            }
            return true;
        }
    }
}
