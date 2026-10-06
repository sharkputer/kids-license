using System.Windows;
using kids_license.Core.Interop;

namespace kids_license_config;

/// <summary>
/// 키오스크가 실행 중일 때 뜨는 확인창(FLOWLAB-175 §5). ShowDialog() 결과가 true면
/// 키오스크를 정상 종료(또는 시간 초과 시 강제 종료)시켰다는 뜻 — 호출자는 그 다음 설정
/// 프로그램의 MainWindow를 띄우면 된다. false/null이면 사용자가 취소한 것.
/// </summary>
public partial class ConfirmCloseKioskWindow : Window
{
    public ConfirmCloseKioskWindow()
    {
        InitializeComponent();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private async void CloseAndOpenButton_Click(object sender, RoutedEventArgs e)
    {
        CloseAndOpenButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        MessageText.Text = "어린이 운전면허발급기를 종료하는 중입니다...";

        // RequestKioskClose는 최대 몇 초(정상 종료 대기 + 강제 종료 시도) 블로킹될 수 있어
        // UI 스레드를 막지 않게 Task.Run으로 돌린다 — 안 그러면 "종료하는 중..." 문구조차
        // 못 그리고 창이 멈춘 것처럼 보인다.
        var closed = await Task.Run(() => SingleInstanceGuard.RequestKioskClose(TimeSpan.FromSeconds(5)));

        if (closed)
        {
            DialogResult = true;
        }
        else
        {
            MessageText.Text = "어린이 운전면허발급기를 종료하지 못했습니다. 작업 관리자에서 직접 종료한 뒤 다시 실행하세요.";
            CancelButton.Content = "닫기";
            CancelButton.IsEnabled = true;
        }
    }
}
