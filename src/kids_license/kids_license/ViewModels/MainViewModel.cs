using CommunityToolkit.Mvvm.ComponentModel;
using kids_license.Models;
using kids_license.Services;

namespace kids_license.ViewModels;

/// <summary>
/// 상태(KioskState)에 따라 현재 화면 ViewModel(CurrentPageViewModel)을 만들어 갈아끼운다.
/// 아직 화면(View)이 없는 상태로 전이되면 CurrentPageViewModel이 KioskState 자체가 되고,
/// MainWindow.xaml의 fallback DataTemplate이 "미구현" placeholder를 보여준다.
/// </summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ICouponAcceptorService _couponAcceptor = new MockCouponAcceptorService();
    private readonly ICameraService _camera = new MockCameraService();

    [ObservableProperty]
    private KioskState currentState = KioskState.Waiting;

    [ObservableProperty]
    private object currentPageViewModel;

    public MainViewModel()
    {
        currentPageViewModel = CreatePageViewModel(CurrentState);
    }

    partial void OnCurrentStateChanged(KioskState value)
    {
        // 화면을 벗어나며 버리는 이전 ViewModel이 이벤트 구독 등을 갖고 있으면 여기서 해제한다
        // (CouponInsertViewModel 참고) — 화면 재진입마다 핸들러가 쌓이는 걸 막기 위함.
        if (CurrentPageViewModel is IDisposable disposable) disposable.Dispose();
        CurrentPageViewModel = CreatePageViewModel(value);
    }

    private object CreatePageViewModel(KioskState state) => state switch
    {
        KioskState.Waiting => new WaitingViewModel(() => CurrentState = KioskState.CouponInsert),
        KioskState.CouponInsert => new CouponInsertViewModel(
            _couponAcceptor,
            onAccepted: () => CurrentState = KioskState.CouponAccepted,
            onRejected: () => CurrentState = KioskState.CouponFail),
        KioskState.CouponFail => new CouponFailViewModel(
            onGoHome: () => CurrentState = KioskState.Waiting,
            onRetry: () => CurrentState = KioskState.CouponInsert),
        KioskState.CouponAccepted => new CouponAcceptedViewModel(
            onAutoAdvance: () => CurrentState = KioskState.PhotoCapture),
        KioskState.PhotoCapture => new PhotoCaptureViewModel(
            _camera,
            onNameInput: () => CurrentState = KioskState.NameInput,
            onGoHome: () => CurrentState = KioskState.Waiting),
        KioskState.NameInput => new NameInputViewModel(
            onComplete: () => CurrentState = KioskState.PhotoSelect,
            onGoHome: () => CurrentState = KioskState.Waiting),
        _ => state,
    };
}
