using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace kids_license.ViewModels;

/// <summary>
/// 버튼 없이 GIF만 보여주다 일정 시간 후 자동전환하는 화면 공통 패턴.
/// 시간 값은 05_Figma기준_통합개발계획.md §2 "1회 루프 후 자동전환" 주석을 GIF 실측(ffprobe)
/// 재생시간으로 구체화한 것 — 확정치 아니라 placeholder(하드웨어 실사·UX 테스트 후 재확정 예정).
/// </summary>
public partial class CouponAcceptedViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan AutoAdvanceDelay = TimeSpan.FromSeconds(2.76);

    private readonly DispatcherTimer _timer;

    public CouponAcceptedViewModel(Action onAutoAdvance)
    {
        _timer = new DispatcherTimer { Interval = AutoAdvanceDelay };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            onAutoAdvance();
        };
        _timer.Start();
    }

    public void Dispose() => _timer.Stop();
}
