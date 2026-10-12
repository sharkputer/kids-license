using CommunityToolkit.Mvvm.ComponentModel;
using System.Diagnostics;
using System.Windows.Threading;
using kids_license.Core.Settings;

namespace kids_license.ViewModels;

/// <summary>
/// 사진 선택 화면의 제한 시간(FLOWLAB-192). 남은 초를 세어 화면에 보여 주고, 다 되면
/// 한 번만 알려 준다.
///
/// 사진 선택 화면 ViewModel에 타이머 코드를 직접 넣지 않고 따로 뺀 이유는 디자인 시안이
/// 아직 없어서다 — 표시 모양(PhotoSelectCountdownView)과 이 셈 로직만 통째로 갈아 끼우면
/// 되게 해 뒀다(홈 단추 확인 창을 뺀 것과 같은 이유).
///
/// 남은 시간을 "1초 타이머로 1씩 빼기"가 아니라 흐른 시간에서 매번 계산하는 이유: 타이머
/// 틱이 밀리면(촬영 원본 저장 같은 무거운 작업이 끼면) 1씩 빼는 방식은 실제 시간보다 느리게
/// 줄어 제한 시간이 늘어난다.
///
/// 그 "흐른 시간"을 DateTime.Now가 아니라 Stopwatch로 재는 이유: 세는 20초 사이에 PC 시계가
/// 맞춰지면(부팅 직후 시간 동기화 등) 끝나는 시각 기준으로는 갑자기 넘어가거나 한참 안
/// 넘어간다. Stopwatch는 시계와 무관하게 흐른 시간만 센다.
/// </summary>
public partial class PhotoSelectCountdownViewModel : ObservableObject, IDisposable
{
    /// <summary>이 초가 남으면 눈에 띄는 색으로 바뀐다.</summary>
    public const int HurrySeconds = 5;

    private readonly DispatcherTimer _timer;
    private readonly Action _onElapsed;
    private readonly Stopwatch _elapsed = Stopwatch.StartNew();
    private readonly TimeSpan _limit;

    /// <summary>
    /// 숫자 오른쪽 한국어 안내. 시간이 다 됐을 때 무엇을 하는지가 설정에 따라 달라지므로
    /// 문구도 같이 바뀌어야 한다 — "자동으로 넘어가요"라고 해 놓고 시작 화면으로 돌려보내면
    /// 손님에게 거짓말이 된다(실기 확인 중 발견).
    /// </summary>
    public string MessageKo { get; }

    /// <summary>영어·중국어 줄. 이 화면의 기존 안내가 세 언어라서 맞췄다.</summary>
    public string MessageEnZh { get; }

    private bool _isDisposed;
    private bool _fired;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHurry))]
    private int remainingSeconds;

    /// <summary>마지막 몇 초인지 — 화면에서 색을 바꾸는 데 쓴다.</summary>
    public bool IsHurry => RemainingSeconds <= HurrySeconds;

    public PhotoSelectCountdownViewModel(int totalSeconds, PhotoSelectTimeoutAction action, Action onElapsed)
    {
        _onElapsed = onElapsed;

        (MessageKo, MessageEnZh) = action == PhotoSelectTimeoutAction.GoHome
            ? ("초 뒤에 처음으로 돌아가요", "Returning to the start  ·  即将返回首页")
            : ("초 뒤에 자동으로 넘어가요", "Moving on automatically  ·  即将自动继续");
        _limit = TimeSpan.FromSeconds(totalSeconds);
        RemainingSeconds = totalSeconds;

        // 1초가 아니라 200ms마다 보는 이유: 남은 초가 바뀌는 순간과 화면이 바뀌는 순간의
        // 차이를 0.2초 안으로 줄여 "19초인데 아직 20으로 보이는" 구간을 짧게 한다.
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (_, _) => Update();
        _timer.Start();
    }

    private void Update()
    {
        if (_isDisposed) return;

        var remain = _limit - _elapsed.Elapsed;
        RemainingSeconds = Math.Max(0, (int)Math.Ceiling(remain.TotalSeconds));

        if (remain > TimeSpan.Zero || _fired) return;

        _fired = true;
        _timer.Stop();
        _onElapsed();
    }

    public void Dispose()
    {
        _isDisposed = true;
        _timer.Stop();
        _elapsed.Stop();
    }
}
