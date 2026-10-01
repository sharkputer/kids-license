using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Models;
using kids_license.Services;

namespace kids_license.ViewModels;

/// <summary>
/// 카운트다운(5→1, 1.5초 간격 실측 — 05_Figma기준_통합개발계획.md §2)을 3회 반복하며
/// 매번 카메라로 촬영, 3회 끝나면 NameInput으로 전환.
/// </summary>
public partial class PhotoShootViewModel : ObservableObject, IDisposable
{
    private const int TotalShots = 3;
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1.5);

    private readonly ICameraService _camera;
    private readonly IssueSession _session;
    private readonly Action _onComplete;

    private readonly DispatcherTimer _timer;

    [ObservableProperty]
    private int currentShot = 1;

    [ObservableProperty]
    private int countdownValue = 5;

    [ObservableProperty]
    private bool isCount1Active = true;

    [ObservableProperty]
    private bool isCount2Active;

    [ObservableProperty]
    private bool isCount3Active;

    public PhotoShootViewModel(ICameraService camera, IssueSession session, Action onComplete, Action onGoHome)
    {
        _camera = camera;
        _session = session;
        _onComplete = onComplete;
        GoHomeCallback = onGoHome;

        _timer = new DispatcherTimer { Interval = TickInterval };
        _timer.Tick += async (_, _) => await OnTickAsync();
        _timer.Start();
    }

    private Action GoHomeCallback { get; }

    [RelayCommand]
    private void GoHome() => GoHomeCallback();

    private async Task OnTickAsync()
    {
        CountdownValue--;
        if (CountdownValue > 0) return;

        _timer.Stop();
        _session.Photos.Add(await _camera.CapturePhotoAsync());

        if (CurrentShot >= TotalShots)
        {
            _onComplete();
            return;
        }

        CurrentShot++;
        CountdownValue = 5;
        _timer.Start();
    }

    partial void OnCurrentShotChanged(int value)
    {
        IsCount1Active = value == 1;
        IsCount2Active = value == 2;
        IsCount3Active = value == 3;
    }

    public void Dispose() => _timer.Stop();
}
