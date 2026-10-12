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
    private readonly IssueSession _session;
    private readonly KioskSettings _settings;
    private readonly DispatcherTimer _retentionTimer;

    // 무입력 타임아웃(FLOWLAB-137). 화면마다 타이머를 복붙하지 않고 여기 하나만 둔다 —
    // 상태가 바뀔 때 그 화면의 제한 시간으로 다시 걸고(ResetIdleTimer), 입력은 창 수준에서
    // 받아(MainWindow의 Preview 이벤트 -> NotifyUserInput) 처음부터 다시 센다. 화면 쪽
    // ViewModel이 타이머를 들고 있으면 "떠난 화면의 타이머가 뒤늦게 터져 시작 화면으로 한 번
    // 더 가는" 사고를 화면 수가 늘어날 때마다 다시 막아야 한다.
    private readonly DispatcherTimer _idleTimer;

    // 화면 전환 로그·발급 요약 줄을 남기려면 "어디서 왔는지"가 필요한데 CommunityToolkit의
    // On<Prop>Changed(value)는 새 값만 준다 — 직접 이전 상태를 들고 있는다.
    private KioskState _previousState = KioskState.Waiting;

    // 이번 전환이 무입력 타임아웃 때문인지. 발급 기록의 결과를 "중단"과 "시간 초과"로 나눠
    // 적으려면 "어느 화면에서 왔는지"만으로는 모자라서(둘 다 같은 화면에서 Waiting으로 간다)
    // 전이를 일으킨 쪽이 이 깃발을 세워 준다.
    private bool _lastTransitionWasTimeout;

    [ObservableProperty]
    private KioskState currentState = KioskState.Waiting;

    [ObservableProperty]
    private object currentPageViewModel;

    /// <summary>
    /// 홈 단추 확인 창(FLOWLAB-137). null이면 안 떠 있는 상태 — 현재 화면 위에 겹쳐 그린다
    /// (HomeConfirmViewModel 주석 참고). 설정에서 끌 수 있고(Screen.ConfirmBeforeGoHome),
    /// 꺼 두면 홈 단추가 예전처럼 바로 시작 화면으로 간다.
    /// </summary>
    [ObservableProperty]
    private HomeConfirmViewModel? homeConfirmation;

    public bool IsHomeConfirmationOpen => HomeConfirmation != null;

    partial void OnHomeConfirmationChanged(HomeConfirmViewModel? value) =>
        OnPropertyChanged(nameof(IsHomeConfirmationOpen));

    public MainViewModel(KioskSettings settings)
    {
        _settings = settings;
        _session = new IssueSession(settings.Screen.IssuedDateFormat);
        _camera = new WebcamCameraService(
            settings.Camera.DeviceName, settings.Camera.MirrorCapturedPhoto, settings.Camera.Resolution);
        currentPageViewModel = CreatePageViewModel(CurrentState);

        _idleTimer = new DispatcherTimer();
        _idleTimer.Tick += (_, _) =>
        {
            _idleTimer.Stop();
            _lastTransitionWasTimeout = true;
            CurrentState = KioskState.Waiting;
        };
        ResetIdleTimer(CurrentState);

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

        // 화면이 바뀌면 떠 있던 확인 창은 무조건 닫는다 — 촬영 중 확인 창을 띄워 둔 채 3장이
        // 다 찍혀 이름 입력으로 넘어가는 경우, 무입력 타임아웃으로 시작 화면에 가는 경우가
        // 모두 여기로 들어온다(닫는 코드를 경로마다 따로 두면 빠뜨리기 쉽다).
        HomeConfirmation = null;

        var timeoutNote = _lastTransitionWasTimeout ? " (무입력 시간 초과)" : string.Empty;
        KioskLog.Info($"화면 전환 {_previousState} -> {value}{timeoutNote}", _session.IssueNumber);

        // 발급 한 건이 끝날 때(완료·중단·인쇄 실패·시간 초과) 요약 줄을 남긴다 —
        // CreatePageViewModel이 Waiting으로 들어가며 _session.Reset()을 부르기 전에 먼저 기록해야 한다.
        if (value == KioskState.Waiting && _previousState != KioskState.Waiting)
        {
            RecordIssueSummaryIfNeeded(_previousState);
        }

        CurrentPageViewModel = CreatePageViewModel(value);
        _previousState = value;
        _lastTransitionWasTimeout = false;

        ResetIdleTimer(value);
    }

    /// <summary>
    /// 지금 화면의 무입력 제한 시간으로 타이머를 다시 건다. 대상이 아닌 화면(시작·자동으로
    /// 넘어가는 화면·인쇄 실패)에서는 타이머를 멈춘다 — 인쇄 실패는 직원이 처리할 때까지
    /// 기다려야 하는 화면이라 일부러 뺐다(14_로그와_데이터보관.md와 같은 결정, FLOWLAB-137).
    /// </summary>
    private void ResetIdleTimer(KioskState state)
    {
        _idleTimer.Stop();

        var seconds = state switch
        {
            KioskState.CouponInsert or KioskState.CouponFail => _settings.Screen.IdleTimeoutBeforeCouponSeconds,
            KioskState.NameInput or KioskState.PhotoSelect => _settings.Screen.IdleTimeoutAfterCouponSeconds,
            _ => 0,
        };

        // 사진 선택 화면에 제한 시간을 켜 두면(기본) 그쪽이 늘 더 짧아서 무입력 타이머는
        // 터질 일이 없다. 그래도 걸어 두면 "입력이 있었는데도 돌아가는" 경로가 둘이 되므로
        // 아예 끈다 — 그 화면의 시간 관리는 PhotoSelectCountdownViewModel 한 곳에서만
        // 한다(FLOWLAB-192).
        if (state == KioskState.PhotoSelect && _settings.Screen.PhotoSelectTimeoutEnabled) seconds = 0;

        if (seconds <= 0) return;

        _idleTimer.Interval = TimeSpan.FromSeconds(seconds);
        _idleTimer.Start();
    }

    /// <summary>
    /// 손님이 뭔가 눌렀다 — 제한 시간을 처음부터 다시 센다. MainWindow가 창 수준의 Preview
    /// 입력 이벤트에서 부른다(어느 화면의 어떤 요소를 눌렀든 한 경로로 모이도록).
    /// </summary>
    public void NotifyUserInput()
    {
        if (!_idleTimer.IsEnabled) return; // 타임아웃 대상 화면이 아니면 할 일 없음

        _idleTimer.Stop();
        _idleTimer.Start();
    }

    /// <summary>
    /// 홈 단추를 눌렀을 때 — 설정이 켜져 있으면 확인 창을 띄우고, 꺼져 있으면 예전처럼 바로
    /// 시작 화면으로 간다. 촬영·이름 입력·사진 선택 세 화면만 이 경로를 쓴다(쿠폰 넣기·쿠폰
    /// 실패는 아직 쿠폰을 쓰기 전이라 확인 없이 바로 돌아간다).
    /// </summary>
    private void RequestGoHome()
    {
        if (!_settings.Screen.ConfirmBeforeGoHome)
        {
            CurrentState = KioskState.Waiting;
            return;
        }

        HomeConfirmation = new HomeConfirmViewModel(
            onContinue: () => HomeConfirmation = null,
            onGoHome: () =>
            {
                HomeConfirmation = null;
                CurrentState = KioskState.Waiting;
            });
    }

    private void RecordIssueSummaryIfNeeded(KioskState fromState)
    {
        if (_session.IssueNumber is not { } issueNumber) return; // 쿠폰 인식 전에 중단된 경우 — 발급이 시작되지 않음

        var result = _lastTransitionWasTimeout
            ? IssueResult.TimedOut
            : fromState switch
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
        // 아래 세 화면의 홈 단추만 확인 창을 거친다(RequestGoHome) — 쿠폰을 이미 쓰고 사진도
        // 찍은 뒤라 실수로 누르면 잃는 게 있기 때문. 쿠폰 넣기·쿠폰 실패 화면은 그대로 즉시 복귀.
        KioskState.PhotoCapture => new PhotoCaptureViewModel(
            _camera,
            _session,
            _settings.Camera.MirrorPreview,
            PhotoCountdownProfile.For(_settings.Screen),
            onNameInput: () => CurrentState = KioskState.NameInput,
            onGoHome: RequestGoHome),
        KioskState.NameInput => new NameInputViewModel(
            _session,
            _settings.Screen.MaxNameLength,
            onComplete: () => CurrentState = KioskState.PhotoSelect,
            onGoHome: RequestGoHome),
        KioskState.PhotoSelect => new PhotoSelectViewModel(
            _session,
            _settings.Screen,
            onSelected: () => CurrentState = KioskState.Issuing,
            onGoBack: () => CurrentState = KioskState.NameInput,
            onGoHome: RequestGoHome,
            // 제한 시간이 다 됐는데 설정이 "시작 화면으로 돌아가기"인 경우 — 무입력 시간이
            // 다 된 것과 똑같이 다룬다(발급 기록에도 "시간 초과"로 남는다, FLOWLAB-192).
            onTimedOut: () =>
            {
                _lastTransitionWasTimeout = true;
                CurrentState = KioskState.Waiting;
            }),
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
