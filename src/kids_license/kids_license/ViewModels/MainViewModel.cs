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
    // 실제 USB 웹캠 연동(FLOWLAB-138). 카메라 없는 개발 PC에서 테스트하려면 이 한 줄만
    // new MockCameraService()로 되돌리면 된다 — WebcamCameraService 자체도 장치가 없으면
    // 내부적으로 Mock에 위임해 똑같이 동작하지만(차이는 PhotoShootView에 빈 미리보기만
    // 보임), 진짜 카메라도 없는데 그 탐색 과정을 매번 거치는 게 싫으면 이쪽이 더 빠르다.
    private readonly ICameraService _camera = new WebcamCameraService();
    private readonly ICardPrinterService _printer = new MockCardPrinterService();
    private readonly IssueSession _session = new();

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
        KioskState.Waiting => CreateWaitingViewModel(),
        KioskState.CouponInsert => new CouponInsertViewModel(
            _couponAcceptor,
            // 쿠폰이 인식된 시점 = 발급 시작. 여기서 발급일을 한 번 정해 두고
            // 이후 화면·인쇄가 모두 그 값을 쓴다(IssueSession.Start 주석 참고).
            onAccepted: () =>
            {
                _session.Start();
                CurrentState = KioskState.CouponAccepted;
            },
            onRejected: () => CurrentState = KioskState.CouponFail,
            onGoHome: () => CurrentState = KioskState.Waiting),
        KioskState.CouponFail => new CouponFailViewModel(
            onGoHome: () => CurrentState = KioskState.Waiting,
            onRetry: () => CurrentState = KioskState.CouponInsert),
        KioskState.CouponAccepted => new CouponAcceptedViewModel(
            onAutoAdvance: () => CurrentState = KioskState.PhotoCapture),
        KioskState.PhotoCapture => new PhotoCaptureViewModel(
            _camera,
            _session,
            onNameInput: () => CurrentState = KioskState.NameInput,
            onGoHome: () => CurrentState = KioskState.Waiting),
        KioskState.NameInput => new NameInputViewModel(
            _session,
            onComplete: () => CurrentState = KioskState.PhotoSelect,
            onGoHome: () => CurrentState = KioskState.Waiting),
        KioskState.PhotoSelect => new PhotoSelectViewModel(
            _session,
            onSelected: () => CurrentState = KioskState.Issuing,
            onGoBack: () => CurrentState = KioskState.NameInput,
            onGoHome: () => CurrentState = KioskState.Waiting),
        KioskState.Issuing => new IssuingViewModel(
            _printer,
            _session,
            onPrinted: () => CurrentState = KioskState.Complete,
            onFailed: () => CurrentState = KioskState.PrintError),
        KioskState.PrintError => new PrintErrorViewModel(
            onReturnHome: () => CurrentState = KioskState.Waiting),
        KioskState.Complete => new CompleteViewModel(
            onAutoAdvance: () => CurrentState = KioskState.Waiting),
        _ => state,
    };

    // 대기 화면으로 돌아간다 = 한 사람의 발급이 끝났거나 중단됐다는 뜻 — 다음 관람객에게
    // 이전 사진·이름이 남지 않도록 여기서 세션을 비운다.
    private WaitingViewModel CreateWaitingViewModel()
    {
        _session.Reset();
        return new WaitingViewModel(() => CurrentState = KioskState.CouponInsert);
    }
}
