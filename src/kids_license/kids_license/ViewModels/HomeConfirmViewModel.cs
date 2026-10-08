using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace kids_license.ViewModels;

/// <summary>
/// 홈 단추를 눌렀을 때 현재 화면 위에 겹쳐 뜨는 "처음으로 돌아갈까요?" 확인 창(FLOWLAB-137).
/// 이미 쓴 쿠폰과 찍은 사진이 실수로 날아가는 것을 막는 것이 목적이다.
///
/// 별도 Window(모달 대화상자)가 아니라 MainWindow 안에 겹쳐 그리는 오버레이로 만든 이유:
///   - 촬영 화면에서는 확인 창이 떠 있어도 카운트다운·셔터가 그대로 돌아야 한다(배경 GIF와
///     타이머를 맞춰 둔 구조라 멈추면 어긋남). 모달 창은 그 사이 상태 전이를 가리기 쉽다.
///   - 전체화면·항상 위로 뜨는 키오스크라 새 Window를 띄우면 z-order·작업표시줄 문제가 생긴다.
///   - 화면 전환(3장 촬영 완료, 무입력 타임아웃)으로 확인 창을 닫아야 하는데, MainViewModel이
///     상태 전이 한 곳에서 같이 닫을 수 있어 "닫는 걸 깜빡하는" 경로가 안 생긴다.
/// </summary>
public partial class HomeConfirmViewModel : ObservableObject
{
    private readonly Action _onContinue;
    private readonly Action _onGoHome;

    public HomeConfirmViewModel(Action onContinue, Action onGoHome)
    {
        _onContinue = onContinue;
        _onGoHome = onGoHome;
    }

    /// <summary>계속하기 — 확인 창만 닫고 하던 화면을 그대로 이어간다.</summary>
    [RelayCommand]
    private void Continue() => _onContinue();

    /// <summary>처음으로 — 쿠폰·사진을 버리고 시작 화면으로 돌아간다(발급 기록에는 "중단").</summary>
    [RelayCommand]
    private void GoHome() => _onGoHome();
}
