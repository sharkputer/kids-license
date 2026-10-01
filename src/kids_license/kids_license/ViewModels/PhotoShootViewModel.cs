using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Models;
using kids_license.Services;

namespace kids_license.ViewModels;

/// <summary>
/// 카운트다운을 그리지 않고 "촬영 타이밍"만 맡는다. 숫자 5→4→3→2→1은 배경 GIF(m05_photo.gif)가
/// 이미 그리고 있어서, 코드로 또 그리면 숫자가 두 개 보인다(2026-10-01 Figma 대조에서 발견).
///
/// GIF 실측(ffmpeg로 241프레임 전부 훑어 초록 원 안 흰 픽셀이 있는 구간을 뽑음, 총 7.23초):
///   5: 0.21~0.78s / 4: 1.56~2.13s / 3: 2.91~3.48s / 2: 4.26~4.83s / 1: 5.64~6.18s
/// 요건이 "숫자 1이 지나간 직후 촬영"이라 셔터는 1이 사라지는 6.18초에 누르고,
/// 다음 회차는 GIF가 한 바퀴 다 도는 7.23초에 시작한다(= 셔터 후 1.05초 더).
/// 그래서 타이머 간격이 6.18초 → 1.05초 → 6.18초 ... 로 번갈아 바뀐다.
///
/// GIF를 회차마다 처음으로 되감지 않는 이유: XamlAnimatedGif는 알아서 무한 반복하고 우리 주기도
/// 루프 길이와 똑같은 7.23초라, 화면 진입 시점만 맞으면 3회(21.69초) 동안 어긋나지 않는다.
/// 되감기 API를 쓰려면 애니메이터 객체를 View에서 ViewModel로 넘겨야 해서 결합만 늘어난다.
/// </summary>
public partial class PhotoShootViewModel : ObservableObject, IDisposable
{
    private const int TotalShots = 3;

    private static readonly TimeSpan GifLoop = TimeSpan.FromSeconds(7.23);
    private static readonly TimeSpan ShutterAt = TimeSpan.FromSeconds(6.18);

    private readonly ICameraService _camera;
    private readonly IssueSession _session;
    private readonly Action _onComplete;
    private readonly Action _onGoHome;

    private readonly DispatcherTimer _timer;

    // 타이머가 셔터와 "다음 회차 시작" 두 가지 일을 번갈아 맡는다.
    private bool _nextTickIsShutter = true;

    [ObservableProperty]
    private int currentShot = 1;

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
        _onGoHome = onGoHome;

        _timer = new DispatcherTimer { Interval = ShutterAt };
        _timer.Tick += async (_, _) => await OnTickAsync();
        _timer.Start();
    }

    [RelayCommand]
    private void GoHome() => _onGoHome();

    private async Task OnTickAsync()
    {
        _timer.Stop();

        if (_nextTickIsShutter)
        {
            _session.Photos.Add(await _camera.CapturePhotoAsync());

            if (CurrentShot >= TotalShots)
            {
                _onComplete();
                return;
            }

            // 아직 GIF 루프가 1.05초 남았다 — 다 돌고 나서 다음 회차로 넘어간다.
            _nextTickIsShutter = false;
            _timer.Interval = GifLoop - ShutterAt;
        }
        else
        {
            CurrentShot++;
            _nextTickIsShutter = true;
            _timer.Interval = ShutterAt;
        }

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
