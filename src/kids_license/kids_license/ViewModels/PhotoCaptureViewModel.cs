using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using kids_license.Models;
using kids_license.Services;

namespace kids_license.ViewModels;

/// <summary>
/// KioskState.PhotoCapture 하나를 "준비"(m04_ready) → "촬영"(m05_photo) 두 내부 단계로 나눠
/// 관리한다(Figma 프레임도 2개 — 05_Figma기준_통합개발계획.md §1-1). MainViewModel의 상태
/// 머신 밖에서 로컬로 처리 — KioskState에 하위 상태를 추가하지 않음.
/// </summary>
public partial class PhotoCaptureViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan ReadyDelay = TimeSpan.FromSeconds(5.88);

    private readonly ICameraService _camera;
    private readonly IssueSession _session;
    private readonly Action _onNameInput;
    private readonly Action _onGoHome;
    private readonly DispatcherTimer _readyTimer;

    [ObservableProperty]
    private object currentPhaseViewModel = new PhotoReadyViewModel();

    public PhotoCaptureViewModel(ICameraService camera, IssueSession session, Action onNameInput, Action onGoHome)
    {
        _camera = camera;
        _session = session;
        _onNameInput = onNameInput;
        _onGoHome = onGoHome;

        _readyTimer = new DispatcherTimer { Interval = ReadyDelay };
        _readyTimer.Tick += (_, _) =>
        {
            _readyTimer.Stop();
            EnterShootPhase();
        };
        _readyTimer.Start();
    }

    private void EnterShootPhase()
    {
        CurrentPhaseViewModel = new PhotoShootViewModel(_camera, _session, onComplete: _onNameInput, onGoHome: _onGoHome);
    }

    public void Dispose()
    {
        _readyTimer.Stop();
        if (CurrentPhaseViewModel is IDisposable disposable) disposable.Dispose();
    }
}
