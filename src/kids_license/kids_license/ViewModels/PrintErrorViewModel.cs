using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace kids_license.ViewModels;

/// <summary>
/// "면허증을 만들지 못했어요! 직원을 불러주세요" 화면. Figma에 버튼도 자동전환 주석도 없어서
/// 정식 복귀 방법이 아직 미정이다(직원이 처리한 뒤 어떻게 돌아갈지 사용자 확인 대기 중).
/// </summary>
public partial class PrintErrorViewModel : ObservableObject
{
    private readonly Action _onReturnHome;

    public PrintErrorViewModel(Action onReturnHome)
    {
        _onReturnHome = onReturnHome;
    }

    // ⚠️ 임시: 복귀 수단이 정해지기 전까지 테스트용으로만 쓰는 키(Enter) 처리.
    // 정식 방법(직원용 키 조작, 관리자 메뉴 등)이 정해지면 이 커맨드는 교체·삭제한다.
    [RelayCommand]
    private void TempReturnHome() => _onReturnHome();
}
