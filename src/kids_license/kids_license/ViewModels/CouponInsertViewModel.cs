using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Services;

namespace kids_license.ViewModels;

public partial class CouponInsertViewModel : ObservableObject, IDisposable
{
    private readonly ICouponAcceptorService _couponAcceptor;
    private readonly EventHandler _acceptedHandler;
    private readonly EventHandler _rejectedHandler;
    private readonly Action _onGoHome;

    public CouponInsertViewModel(ICouponAcceptorService couponAcceptor, Action onAccepted, Action onRejected, Action onGoHome)
    {
        _couponAcceptor = couponAcceptor;
        _onGoHome = onGoHome;
        _acceptedHandler = (_, _) => onAccepted();
        _rejectedHandler = (_, _) => onRejected();
        _couponAcceptor.CouponAccepted += _acceptedHandler;
        _couponAcceptor.CouponRejected += _rejectedHandler;
        _couponAcceptor.StartListening();
    }

    // 화면을 벗어날 때(MainViewModel이 다음 상태로 전이하며 이 ViewModel을 버릴 때) 반드시 호출.
    // _couponAcceptor는 MainViewModel이 계속 들고 있는 공유 인스턴스라, 해제 안 하면
    // CouponFail→다시 넣기→CouponInsert 재진입마다 핸들러가 계속 쌓인다.
    public void Dispose()
    {
        _couponAcceptor.CouponAccepted -= _acceptedHandler;
        _couponAcceptor.CouponRejected -= _rejectedHandler;
        _couponAcceptor.StopListening();
    }

    [RelayCommand]
    private void GoHome() => _onGoHome();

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
