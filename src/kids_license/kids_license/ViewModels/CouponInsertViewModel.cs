using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Services;

namespace kids_license.ViewModels;

public partial class CouponInsertViewModel : ObservableObject
{
    private readonly ICouponAcceptorService _couponAcceptor;

    public CouponInsertViewModel(ICouponAcceptorService couponAcceptor, Action onAccepted, Action onRejected)
    {
        _couponAcceptor = couponAcceptor;
        _couponAcceptor.CouponAccepted += (_, _) => onAccepted();
        _couponAcceptor.CouponRejected += (_, _) => onRejected();
        _couponAcceptor.StartListening();
    }

    // 실제 하드웨어 연동 전까지 키보드(Enter/Esc)로 인식 성공/실패를 흉내내기 위한 테스트용 커맨드.
    // 실제 SDK 구현체로 교체되면(MockCouponAcceptorService가 아니게 되면) 자연스럽게 아무 동작도 안 한다.
    [RelayCommand]
    private void SimulateAccept()
    {
        if (_couponAcceptor is MockCouponAcceptorService mock) mock.SimulateAccept();
    }

    [RelayCommand]
    private void SimulateReject()
    {
        if (_couponAcceptor is MockCouponAcceptorService mock) mock.SimulateReject();
    }
}
