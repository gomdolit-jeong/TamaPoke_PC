using System.Windows;
using TamaPoke.ViewModels;
using TamaPoke.Utils;
using TamaPoke.Utils.Cloud;

namespace TamaPoke.Views
{
    public partial class SettingsWindow : Window
    {
        public SettingsWindow()
        {
            InitializeComponent();
            if (DataContext is SettingsViewModel vm)
            {
                vm.RequestClose += () => this.Close();
            }

            // 클라우드 세이브 상태는 창이 열려 있는 동안 바뀔 수 있습니다. (로그인, 동기화 중)
            if (CloudSync.Instance is { } cloud)
            {
                cloud.Changed += RefreshCloud;
                Closed += (s, e) => cloud.Changed -= RefreshCloud;
            }
            RefreshCloud();
        }

        private void RefreshCloud()
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(RefreshCloud); return; }

            var cloud = CloudSync.Instance;
            var status = cloud?.Status ?? CloudStatus.NotConfigured;
            string lastSync = cloud?.LastSyncLocal?.ToString("MM-dd HH:mm") ?? "-";
            string text = status switch
            {
                CloudStatus.NotConfigured => Loc.T("cloud.status.notConfigured"),
                CloudStatus.SignedOut => Loc.T("cloud.status.signedOut"),
                CloudStatus.SigningIn => Loc.T("cloud.status.signingIn"),
                CloudStatus.Syncing => Loc.T("cloud.status.syncing"),
                CloudStatus.Saved => Loc.F("cloud.status.saved", lastSync),
                CloudStatus.Offline => Loc.F("cloud.status.offline", lastSync),
                CloudStatus.Conflict => Loc.T("cloud.status.conflict"),
                CloudStatus.NeedsSignIn => Loc.T("cloud.status.needsSignIn"),
                _ => "",
            };
            if (cloud?.IsSignedIn == true && !string.IsNullOrEmpty(cloud.Email)) text = $"{cloud.Email}\n{text}";
            CloudStatusText.Text = text;

            string? error = status is CloudStatus.Offline or CloudStatus.NeedsSignIn or CloudStatus.SignedOut ? cloud?.LastError : null;
            CloudErrorText.Text = error ?? "";
            CloudErrorText.Visibility = string.IsNullOrEmpty(error) ? Visibility.Collapsed : Visibility.Visible;

            bool busy = status is CloudStatus.SigningIn or CloudStatus.Syncing;
            bool signedIn = cloud?.IsSignedIn == true;
            bool configured = status != CloudStatus.NotConfigured;
            CloudSignInButton.Visibility = configured && (!signedIn || status == CloudStatus.NeedsSignIn) ? Visibility.Visible : Visibility.Collapsed;
            CloudSyncButton.Visibility = signedIn && status != CloudStatus.NeedsSignIn ? Visibility.Visible : Visibility.Collapsed;
            CloudSignOutButton.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
            CloudSignInButton.IsEnabled = CloudSyncButton.IsEnabled = CloudSignOutButton.IsEnabled = !busy;
        }

        private async void CloudSignIn_Click(object sender, RoutedEventArgs e)
        {
            if (CloudSync.Instance is { } cloud) await cloud.SignInAsync();
        }

        private async void CloudSync_Click(object sender, RoutedEventArgs e)
        {
            if (CloudSync.Instance is { } cloud) await cloud.SyncAsync(interactive: true);
        }

        private void CloudSignOut_Click(object sender, RoutedEventArgs e)
        {
            var result = System.Windows.MessageBox.Show(Loc.T("cloud.signOut.confirm"), Loc.T("cloud.title"), MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes) CloudSync.Instance?.SignOut();
        }

        // 🌟 XAML에서 연결한 버튼 클릭 이벤트
        private void FactoryReset_Click(object sender, RoutedEventArgs e)
        {
            MessageBoxResult result = System.Windows.MessageBox.Show(
                Loc.T("reset.confirm.message"),
                Loc.T("reset.confirm.title"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    // 메인 창이 가진 '진짜' 포켓몬 데이터를 직접 사용합니다.
                    // (화면 트리를 뒤지면 산책 모드의 펫 창 데이터를 잡을 수 있어 위험합니다)
                    if (System.Windows.Application.Current.MainWindow is not MainWindow mainWindow || mainWindow.MyPet == null)
                    {
                        System.Windows.MessageBox.Show(Loc.T("reset.notFound"), Loc.T("reset.failed.title"), MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    if (!mainWindow.TryFactoryReset())
                    {
                        System.Windows.MessageBox.Show(Loc.T("reset.blocked.message"), Loc.T("reset.blocked.title"), MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }

                    System.Windows.MessageBox.Show(Loc.T("reset.done.message"), Loc.T("reset.done.title"), MessageBoxButton.OK, MessageBoxImage.Information);

                    // 초기화가 끝난 후 설정 창을 닫아 깔끔하게 게임으로 복귀하게 만듭니다.
                    this.Close();
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show(Loc.F("reset.error", ex.Message), Loc.T("common.error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}