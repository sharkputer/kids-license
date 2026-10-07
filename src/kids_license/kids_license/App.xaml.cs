using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using kids_license.Core.Interop;
using kids_license.Core.Logging;
using kids_license.Core.Settings;
using kids_license.Core.Storage;
using kids_license.ViewModels;

namespace kids_license
{
    /// <summary>
    /// 시작 순서를 여기서 관리한다(FLOWLAB-175, FLOWLAB-179) — 창을 띄우기 전에:
    ///   1) 이미 키오스크가 떠 있으면(중복 실행) 조용히 종료.
    ///   2) 설정 프로그램이 떠 있으면 안내 후 종료("설정 중엔 켜지지 않음" — 동시에 카메라를
    ///      두 프로그램이 잡는 사고 방지).
    ///   3) 설정 파일이 아예 없으면(첫 설치 직후) 키오스크를 켜지 않고 설정 프로그램을 대신
    ///      연다 — 저장을 한 번 해야 쓸 수 있다(14_로그와_데이터보관.md §5). 파일이 있는데
    ///      깨진 경우는 막지 않는다(SettingsStore.Load가 기본값으로 메꿔 줌 — 기존 규칙 그대로).
    ///   4) 설정 파일을 읽어 StorageContext에 꽂는다 — 로그·사진 저장 위치가 여기서 정해진다.
    /// 종료할 때(OnExit)는 열려 있을 수 있는 카메라를 반드시 닫는다 — 설정 프로그램이
    /// WM_CLOSE로 보낸 "정상 종료 요청"이 실제로 이 경로를 타는지가 SingleInstanceGuard의
    /// 핵심 전제라서, 여기서 끊기면 그 설계 전체가 무너진다.
    /// </summary>
    public partial class App : Application
    {
        private Mutex? _kioskMutex;

        // 중복 실행·설정 프로그램 실행 중·첫 실행 차단처럼 MainWindow를 띄우기 전에
        // Shutdown()하는 경로에서도 WPF는 OnExit을 호출한다 — 그때마다 "프로그램 종료"를
        // 남기면 짝이 되는 "프로그램 시작" 로그 없이 종료 줄만 남아 로그를 읽는 사람이
        // 헷갈린다. 실제로 시작까지 마쳤을 때만 종료 로그를 남기도록 구분한다.
        private bool _startedSuccessfully;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 전역 예외 처리기 — 갑자기 꺼질 때 원인을 로그에 남긴다(14_로그와_데이터보관.md §3).
            // UI 스레드 예외(DispatcherUnhandledException)를 Handled=true로 삼켜 계속 띄워 둘
            // 수도 있지만, 어떤 화면 상태에서 멈췄는지 모르는 채로 "떠 있기만 한" 상태가 더
            // 위험할 수 있어 기본 동작(종료)은 막지 않는다 — 무인 운영 중에는 꺼져서 알아챌 수
            // 있는 쪽을 택함(판단 갈리는 지점이라 core-fe에 보고).
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

            // 기본값(OnLastWindowClose)이면 MessageBox를 닫는 순간(그게 "마지막 창"으로
            // 잡혀서) MainWindow를 띄우기도 전에 앱이 조용히 종료될 수 있다 — 설정
            // 프로그램에서 똑같은 패턴으로 실제로 겪은 버그라 여기도 방어적으로 맞춘다.
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            _kioskMutex = SingleInstanceGuard.TryAcquire(SingleInstanceGuard.KioskMutexName);
            if (_kioskMutex == null)
            {
                MessageBox.Show("어린이 운전면허발급기가 이미 실행 중입니다.", "어린이 운전면허발급기",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }

            if (SingleInstanceGuard.IsRunning(SingleInstanceGuard.ConfigMutexName))
            {
                MessageBox.Show("설정 프로그램이 실행 중입니다. 설정을 마친 뒤 다시 실행하세요.", "어린이 운전면허발급기",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                _kioskMutex.Dispose();
                _kioskMutex = null;
                Shutdown();
                return;
            }

            if (!File.Exists(SettingsStore.SettingsPath))
            {
                MessageBox.Show(
                    "처음 실행하는 것 같습니다. 설정 프로그램에서 저장을 한 번 해야 어린이 운전면허발급기를 쓸 수 있습니다.",
                    "어린이 운전면허발급기", MessageBoxButton.OK, MessageBoxImage.Information);
                LaunchConfigProgramOrShowHelp();
                _kioskMutex.Dispose();
                _kioskMutex = null;
                Shutdown();
                return;
            }

            var settings = SettingsStore.Load(out var warnings, out _);
            StorageContext.Configure(settings);

            var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            KioskLog.Info($"프로그램 시작 (버전 {version}, 설정 경고 {warnings.Count}건)");
            foreach (var w in warnings) KioskLog.Warn(w);

            RetentionRunner.RunInBackground();

            var window = new MainWindow(settings);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            _startedSuccessfully = true;
            window.Show();
        }

        // 개발 중(Visual Studio F5/dotnet run)에는 두 프로젝트의 빌드 출력 폴더가 달라
        // kids_license_config.exe를 못 찾는 게 정상이다(13_설정프로그램.md와 같은 제약).
        // 그 경우 조용히 실패하지 않고 무엇을 해야 하는지 알려준다 — 실제 설치 환경(두 exe가
        // 같은 폴더)에서는 정상적으로 열린다.
        private static void LaunchConfigProgramOrShowHelp()
        {
            try
            {
                var exeDir = AppContext.BaseDirectory;
                var configExe = Path.Combine(exeDir, "kids_license_config.exe");
                Process.Start(new ProcessStartInfo(configExe) { WorkingDirectory = exeDir });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[App] 설정 프로그램 자동 실행 실패 - {ex}");
                MessageBox.Show(
                    "설정 프로그램을 자동으로 열지 못했습니다.\n개발 중이라면 kids_license_config를 직접 실행해(또는 시작 프로젝트로 지정해) 한 번 저장해 주세요.",
                    "어린이 운전면허발급기", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_startedSuccessfully) KioskLog.Info("프로그램 종료");

            // 카메라가 열려 있을 수 있는 유일한 소유자가 MainViewModel이다 — 정상 종료든
            // 설정 프로그램의 WM_CLOSE 요청으로 인한 종료든 전부 여기를 거친다(기본
            // ShutdownMode=OnMainWindowClose라 창이 닫히면 이 Exit이 뒤따라 불린다).
            // 몇 초 안에 안 끝나도 종료 자체는 막지 않는다 — 카메라 하나 때문에 키오스크
            // 재시작이 무한정 늦어지면 안 되므로.
            if (MainWindow?.DataContext is MainViewModel vm)
            {
                try
                {
                    vm.ShutdownAsync().Wait(TimeSpan.FromSeconds(3));
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[App] 종료 중 카메라 정리 실패(무시) - {ex}");
                }
            }

            _kioskMutex?.Dispose();
            base.OnExit(e);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            KioskLog.Error($"처리되지 않은 예외로 종료 가능성(AppDomain, IsTerminating={e.IsTerminating}) - {e.ExceptionObject}");
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            KioskLog.Error($"UI 스레드에서 처리되지 않은 예외 - {e.Exception}");
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            KioskLog.Error($"백그라운드 작업에서 처리되지 않은 예외(관찰됨 처리, 계속 진행) - {e.Exception}");
            e.SetObserved();
        }
    }
}
