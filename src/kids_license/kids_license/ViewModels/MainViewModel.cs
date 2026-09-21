using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Models;

namespace kids_license.ViewModels;

/// <summary>
/// 정상 발급 플로우(B안 기준)의 상태 전이만 담당.
/// 예외 플로우(쿠폰 인식 실패 등)는 하드웨어 인터페이스 연동 시 추가.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private static readonly Dictionary<KioskState, KioskState> NormalFlow = new()
    {
        [KioskState.Waiting] = KioskState.CouponInsert,
        [KioskState.CouponInsert] = KioskState.CouponAccepted,
        [KioskState.CouponAccepted] = KioskState.PhotoCapture,
        [KioskState.PhotoCapture] = KioskState.NameInput,
        [KioskState.NameInput] = KioskState.PhotoSelect,
        [KioskState.PhotoSelect] = KioskState.Issuing,
        [KioskState.Issuing] = KioskState.Waiting,
    };

    [ObservableProperty]
    private KioskState currentState = KioskState.Waiting;

    [RelayCommand]
    private void Next()
    {
        CurrentState = NormalFlow[CurrentState];
    }
}
