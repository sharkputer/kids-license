using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using kids_license.Core.Logging;
using kids_license.Core.Services;
using kids_license.Core.Settings;
using kids_license.Core.Storage;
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
    // 문서(14_로그와_데이터보관.md §4)에 못박힌 값은 없음 — 종일 켜 둘 키오스크라 디스크
    // 상태를 과하지 않게 자주 보는 정도로 정함. 대기 화면일 때만 실제로 정리를 돈다.
    private static readonly TimeSpan RetentionCheckInterval = TimeSpan.FromMinutes(10);

    private readonly ICouponAcceptorService _couponAcceptor = new MockCouponAcceptorService();
    // 실제 USB 웹캠 연동(FLOWLAB-138), 장치·거울 설정은 settings.json에서 옴(FLOWLAB-175).
    // 카메라 없는 개발 PC에서 테스트하려면 이 한 줄만 new MockCameraService()로 되돌리면 된다
    // — WebcamCameraService 자체도 장치가 없으면 내부적으로 Mock에 위임해 똑같이 동작하지만
    // (차이는 PhotoShootView에 빈 미리보기만 보임), 진짜 카메라도 없는데 그 탐색 과정을 매번
    // 거치는 게 싫으면 이쪽이 더 빠르다.
    private readonly ICameraService _camera;
    private readonly ICardPrinterService _printer = new MockCardPrinterService();
    private readonly IssueSession _session = new();
    private readonly KioskSettings _settings;
    private readonly DispatcherTimer _retentionTimer;

    // 화면 전환 로그·발급 요약 줄을 남기려면 "어디서 왔는지"가 필요한데 CommunityToolkit의
    // On<Prop>Changed(value)는 새 값만 준다 — 직접 이전 상태를 들고 있는다.
    private KioskState _previousState = KioskState.Waiting;

    [ObservableProperty]
    private KioskState currentState = KioskState.Waiting;

    [ObservableProperty]
    private object currentPageViewModel;

    public MainViewModel(KioskSettings settings)
    {
        _settings = settings;
        _camera = new WebcamCameraService(settings.Camera.DeviceName, settings.Camera.MirrorCapturedPhoto);
        currentPageViewModel = CreatePageViewModel(CurrentState);

        _retentionTimer = new DispatcherTimer { Interval = RetentionCheckInterval };
        _retentionTimer.Tick += (_, _) =>
        {
            // 손님이 쓰는 중에는 정리를 돌리지 않는다(14_로그와_데이터보관.md §4).
            if (CurrentState == KioskState.Waiting) RetentionRunner.RunInBackground();
        };
        _retentionTimer.Start();
    }

    /// <summary>
    /// 앱이 종료될 때(정상이든, 설정 프로그램의 WM_CLOSE 요청이든) 카메라를 확실히 닫는다.
    /// 지금 어느 화면에 있든(카메라를 쓰는 화면이 아니라도) 그냥 호출해도 안전하다 —
    /// WebcamCameraService.CloseAsync는 열려 있지 않으면 아무 일도 안 한다.
    /// App.xaml.cs의 OnExit에서 부른다(SingleInstanceGuard 문서의 "정상 종료 경로" 참고).
    /// </summary>
    public Task ShutdownAsync() => _camera.CloseAsync();

    partial void OnCurrentStateChanged(KioskState value)
    {
        // 화면을 벗어나며 버리는 이전 ViewModel이 이벤트 구독 등을 갖고 있으면 여기서 해제한다
        // (CouponInsertViewModel 참고) — 화면 재진입마다 핸들러가 쌓이는 걸 막기 위함.
        if (CurrentPageViewModel is IDisposable disposable) disposable.Dispose();

        KioskLog.Info($"화면 전환 {_previousState} -> {value}", _session.IssueNumber);

        // 발급 한 건이 끝날 때(완료·중단·인쇄 실패) 요약 줄을 남긴다 — CreatePageViewModel이
        // Waiting으로 들어가며 _session.Reset()을 부르기 전에 먼저 기록해야 한다.
        if (value == KioskState.Waiting && _previousState != KioskState.Waiting)
        {
            RecordIssueSummaryIfNeeded(_previousState);
        }

        CurrentPageViewModel = CreatePageViewModel(value);
        _previousState = value;
    }

    private void RecordIssueSummaryIfNeeded(KioskState fromState)
    {
        if (_session.IssueNumber is not { } issueNumber) return; // 쿠폰 인식 전에 중단된 경우 — 발급이 시작되지 않음

        var result = fromState switch
        {
            KioskState.Complete => IssueResult.Completed,
            KioskState.PrintError => IssueResult.PrintFailed,
            _ => IssueResult.Aborted,
        };

        var issuedAt = _session.IssuedAt ?? DateTime.Now;
        var photoFolder = StoragePaths.ResolvePhotoDirectory(issuedAt, out _);

        IssueRecorder.Record(new IssueRecord(
            issueNumber,
            issuedAt,
            _session.Name,
            _session.PhotoFileNames,
            _session.SelectedPhotoIndex >= 0 ? _session.SelectedPhotoIndex + 1 : null,
            photoFolder,
            result));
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
                _session.IssueNumber = IssueNumberGenerator.Next();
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
            _settings.Camera.MirrorPreview,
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
            TimeSpan.FromSeconds(_settings.Screen.CompleteScreenSeconds),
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
