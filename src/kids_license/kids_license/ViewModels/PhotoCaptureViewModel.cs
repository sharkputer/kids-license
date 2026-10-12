using System.Diagnostics;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using kids_license.Core.Services;
using kids_license.Models;

namespace kids_license.ViewModels;

/// <summary>
/// KioskState.PhotoCapture 하나를 "준비"(m04_ready) → "촬영"(m05_photo) 두 내부 단계로 나눠
/// 관리한다(Figma 프레임도 2개 — 05_Figma기준_통합개발계획.md §1-1). MainViewModel의 상태
/// 머신 밖에서 로컬로 처리 — KioskState에 하위 상태를 추가하지 않음.
///
/// 카메라 열기/닫기도 여기서 맡는다(FLOWLAB-138) — 준비 단계(5.88초) 동안 미리 열어 둬서
/// 촬영 화면에 들어서기 전에 콜드 스타트가 끝나 있게 하고, 이 화면을 떠나면(다음 화면이든
/// 홈 버튼이든, 준비/촬영 어느 단계에서 떠나든) Dispose에서 한 곳에만 닫는 코드를 둔다.
/// </summary>
public partial class PhotoCaptureViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan ReadyDelay = TimeSpan.FromSeconds(5.88);

    private readonly ICameraService _camera;
    private readonly IssueSession _session;
    private readonly bool _mirrorPreview;
    private readonly PhotoCountdownProfile _countdown;
    private readonly Action _onNameInput;
    private readonly Action _onGoHome;
    private readonly DispatcherTimer _readyTimer;

    // 카메라가 열리는 도중에 화면을 떠나면(OpenCameraAsync의 await 창) 열림이 끝나는 대로
    // 바로 닫아야 한다 — 안 그러면 다음 사람 세션의 PhotoCaptureViewModel이 새로 열 때
    // 장치를 아직 붙잡고 있는 상태와 겹칠 수 있다.
    private bool _isDisposed;

    [ObservableProperty]
    private object currentPhaseViewModel = new PhotoReadyViewModel();

    public PhotoCaptureViewModel(ICameraService camera, IssueSession session, bool mirrorPreview,
        PhotoCountdownProfile countdown, Action onNameInput, Action onGoHome)
    {
        _camera = camera;
        _session = session;
        _mirrorPreview = mirrorPreview;
        _countdown = countdown;
        _onNameInput = onNameInput;
        _onGoHome = onGoHome;

        _ = OpenCameraAsync();

        _readyTimer = new DispatcherTimer { Interval = ReadyDelay };
        _readyTimer.Tick += (_, _) =>
        {
            _readyTimer.Stop();
            EnterShootPhase();
        };
        _readyTimer.Start();
    }

    private async Task OpenCameraAsync()
    {
        // ICameraService.OpenAsync는 실패해도 예외를 던지지 않는 계약이라(인터페이스 문서
        // 참고) 여기서 따로 try/catch할 필요가 없다 — 실패하면 CapturePhotoAsync가 알아서
        // 대체 이미지를 돌려준다.
        await _camera.OpenAsync();

        if (_isDisposed)
        {
            // 열리는 동안 이미 화면을 떠났다 — 다음 세션이 다시 열 때까지 불필요하게
            // 장치를 붙잡고 있지 않도록 바로 닫는다.
            await _camera.CloseAsync();
        }
    }

    private void EnterShootPhase()
    {
        CurrentPhaseViewModel = new PhotoShootViewModel(
            _camera, _session, _mirrorPreview, _countdown, onComplete: _onNameInput, onGoHome: _onGoHome);
    }

    public void Dispose()
    {
        _isDisposed = true;
        _readyTimer.Stop();
        if (CurrentPhaseViewModel is IDisposable disposable) disposable.Dispose();

        _camera.CloseAsync().ContinueWith(t =>
        {
            if (t.Exception != null) Debug.WriteLine($"[PhotoCaptureViewModel] 카메라 닫기 실패(무시) - {t.Exception}");
        });
    }
}
