using System.Diagnostics;
using System.Threading;
using System.Windows;
using kids_license.Core.Interop;
using kids_license.Core.Settings;
using kids_license.ViewModels;

namespace kids_license
{
    /// <summary>
    /// 시작 순서를 여기서 관리한다(FLOWLAB-175) — 창을 띄우기 전에:
    ///   1) 이미 키오스크가 떠 있으면(중복 실행) 조용히 종료.
    ///   2) 설정 프로그램이 떠 있으면 안내 후 종료("설정 중엔 켜지지 않음" — 동시에 카메라를
    ///      두 프로그램이 잡는 사고 방지).
    ///   3) 설정 파일을 읽는다(깨졌거나 없어도 기본값으로 계속 — SettingsStore 문서 참고).
    /// 종료할 때(OnExit)는 열려 있을 수 있는 카메라를 반드시 닫는다 — 설정 프로그램이
    /// WM_CLOSE로 보낸 "정상 종료 요청"이 실제로 이 경로를 타는지가 SingleInstanceGuard의
    /// 핵심 전제라서, 여기서 끊기면 그 설계 전체가 무너진다.
    /// </summary>
    public partial class App : Application
    {
        private Mutex? _kioskMutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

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

            var settings = SettingsStore.Load(out var warnings, out _);
            foreach (var w in warnings) Debug.WriteLine($"[Settings] {w}");

            var window = new MainWindow(settings);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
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
    }
}
