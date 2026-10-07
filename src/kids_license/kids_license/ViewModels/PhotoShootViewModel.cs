using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Core.Services;
using kids_license.Core.Storage;
using kids_license.Models;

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

    // 화면을 떠난(홈 버튼 등) 뒤에 OnTickAsync의 await가 뒤늦게 돌아오면 그 결과를 버리기 위한
    // 깃발. Mock 카메라는 즉시 끝나서(Task.FromResult) await가 실제로 멈추지 않아 이 경쟁이
    // 드러나지 않았지만, 실제 카메라는 진짜 비동기라 떠난 뒤 결과가 돌아올 수 있다 — 그대로
    // 두면 다음 사람 세션에 사진이 섞이거나 이름 입력 화면으로 튀어버린다
    // (09_결정필요사항.md §3-1, FLOWLAB-138에서 같이 고침).
    private bool _isDisposed;

    // 미리보기만 좌우를 뒤집어 보여준다(거울 모드). 저장되는 사진 반전은 별개 설정
    // (WebcamCameraService의 mirrorCapturedPhoto). 설정 프로그램에서 바꿀 수 있는 값이라
    // (FLOWLAB-175, kids_license.Core.Settings.CameraSettings.MirrorPreview) 더는 상수가
    // 아니라 생성자로 받는다 — 기본값 true는 설정 항목의 기본값과 같다(09_결정필요사항.md
    // §4-8: "화면은 거울, 인쇄는 반전 없이"가 처음 정한 기본값이었음).
    private readonly bool _mirrorPreview;

    // ScaleTransform(RenderTransform)으로 구현했다가 Image의 Stretch=UniformToFill 계산이
    // 깨지는 걸 실제 카메라로 확인했다(박스를 거의 못 채우고 한쪽에 가느다란 띠만 보임 —
    // 2026-10-06 FLOWLAB-138 검증 중 발견). FlowDirection은 Arrange 이후 렌더링만 뒤집어서
    // Stretch 계산과 섞이지 않는 WPF의 표준적인 "이미지만 거울 반전" 방법이라 이걸로 바꿨다.
    public FlowDirection PreviewFlowDirection => _mirrorPreview ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    // FlashCap은 배경 스레드에서 프레임마다(보통 15~30fps) 이벤트를 울린다. UI 스레드가
    // 이전 프레임 반영을 끝내기 전에 또 쌓이면 Dispatcher 큐가 밀릴 수 있어(배경 GIF 재생만으로도
    // CPU 한 코어를 거의 썼다는 기존 실측치 있음 — 09_결정필요사항.md §3-5) "처리 중이면 이번
    // 프레임은 버린다" 방식으로 최신 프레임만 반영한다.
    private volatile bool _frameDispatchPending;

    [ObservableProperty]
    private BitmapSource? previewFrame;

    [ObservableProperty]
    private int currentShot = 1;

    [ObservableProperty]
    private bool isCount1Active = true;

    [ObservableProperty]
    private bool isCount2Active;

    [ObservableProperty]
    private bool isCount3Active;

    public PhotoShootViewModel(ICameraService camera, IssueSession session, bool mirrorPreview, Action onComplete, Action onGoHome)
    {
        _camera = camera;
        _session = session;
        _mirrorPreview = mirrorPreview;
        _onComplete = onComplete;
        _onGoHome = onGoHome;

        _timer = new DispatcherTimer { Interval = ShutterAt };
        _timer.Tick += async (_, _) => await OnTickAsync();
        _timer.Start();

        _camera.FrameArrived += OnFrameArrived;
    }

    [RelayCommand]
    private void GoHome() => _onGoHome();

    private async Task OnTickAsync()
    {
        _timer.Stop();

        if (_nextTickIsShutter)
        {
            var captured = await _camera.CapturePhotoAsync();
            if (_isDisposed) return; // 화면을 떠난 뒤 돌아온 결과는 버린다 — 위 _isDisposed 설명 참고

            _session.Photos.Add(captured.DisplayPng);

            // 원본(자르기 전, 거울 반전 없음)은 뒤에서 저장한다(FLOWLAB-179) — 파일 이름은
            // 지금 정해서 발급 요약 줄에 바로 쓸 수 있게 하고, 실제 디스크 쓰기(BMP 기준 장당
            // 6MB대)는 백그라운드 Task가 맡아 셔터 간격(7.23초)을 밀어내지 않는다.
            var fileName = PhotoArchiveService.ArchiveInBackground(
                captured.RawFrame, _session.IssueNumber, CurrentShot, _session.IssuedAt ?? DateTime.Now);
            _session.PhotoFileNames.Add(fileName);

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

        if (!_isDisposed) _timer.Start();
    }

    partial void OnCurrentShotChanged(int value)
    {
        IsCount1Active = value == 1;
        IsCount2Active = value == 2;
        IsCount3Active = value == 3;
    }

    // 카메라 쪽 배경 스레드에서 호출된다(ICameraService.FrameArrived 문서 참고).
    private void OnFrameArrived(object? sender, BitmapSource frame)
    {
        if (_frameDispatchPending) return; // 이전 프레임이 아직 UI에 반영되지 않았으면 이번 건 버림
        _frameDispatchPending = true;

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            if (!_isDisposed) PreviewFrame = frame;
            _frameDispatchPending = false;
        });
    }

    public void Dispose()
    {
        _isDisposed = true;
        _timer.Stop();
        _camera.FrameArrived -= OnFrameArrived;
    }
}
