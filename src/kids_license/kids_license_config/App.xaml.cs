using System.Threading;
using System.Windows;
using kids_license.Core.Interop;

namespace kids_license_config;

/// <summary>
/// 시작 순서(FLOWLAB-175 §5):
///   1) 설정 프로그램이 이미 떠 있으면 조용히 종료(중복 실행 방지).
///   2) 키오스크가 떠 있으면 확인창(Topmost) → "종료하고 열기" 선택 시 WM_CLOSE 요청,
///      "취소" 선택 시 설정 프로그램째 종료.
/// </summary>
public partial class App : Application
{
    private Mutex? _configMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 기본값(OnLastWindowClose)이면 확인창(ConfirmCloseKioskWindow)을 닫는 순간 "마지막
        // 창이 닫혔다"고 판단해 MainWindow를 띄우기도 전에 앱이 조용히 종료돼 버린다(실제로
        // 겪은 버그 — 확인창에서 "종료하고 열기"를 눌렀는데 설정 프로그램 자체가 꺼짐).
        // MainWindow를 띄운 뒤에야 평소 동작(OnMainWindowClose)으로 되돌린다.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        _configMutex = SingleInstanceGuard.TryAcquire(SingleInstanceGuard.ConfigMutexName);
        if (_configMutex == null)
        {
            MessageBox.Show("설정 프로그램이 이미 실행 중입니다.", "어린이 운전면허발급기 설정",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        if (SingleInstanceGuard.IsRunning(SingleInstanceGuard.KioskMutexName))
        {
            var confirm = new ConfirmCloseKioskWindow();
            var proceed = confirm.ShowDialog();
            if (proceed != true)
            {
                _configMutex.Dispose();
                _configMutex = null;
                Shutdown();
                return;
            }
        }

        var window = new MainWindow();
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _configMutex?.Dispose();
        base.OnExit(e);
    }
}
