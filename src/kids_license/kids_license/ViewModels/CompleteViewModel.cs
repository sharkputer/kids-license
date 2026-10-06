using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace kids_license.ViewModels;

/// <summary>
/// 발급 완료 인사(m09_end). 버튼 없이 GIF만 보여주다 대기 화면으로 돌아간다.
///
/// 3초(기본값)의 근거가 다른 화면들과 다르다 — 앞선 자동전환 화면들은 GIF 재생시간을 실측해
/// 썼지만 이 화면만 Figma "최종본"에 전환 주석이 없다. 그래서 기존 발급기의 종료 인사 화면
/// 대기값을 그대로 따랐다(07_디컴파일소스분석.md §6.3 "ENDING 상태 하드코딩 3f" = 3초 뒤
/// 자동으로 Process_HomeKey(), §6.9에서도 "그대로 참고 가능한 값"으로 정리). GIF 자체는
/// 1.86초라 한 바퀴 다 돌고 1.14초쯤 더 머문다(기본값 기준).
///
/// 값을 설정 항목으로 뺐다(FLOWLAB-175, 범위 1~30초 — kids_license.Core.Settings.ScreenSettings).
///
/// 세션(사진·이름) 비우기는 여기서 하지 않는다 — MainViewModel이 Waiting으로 돌아갈 때
/// 한 군데서 처리한다(중단으로 돌아오는 경로까지 같이 덮으려고).
/// </summary>
public partial class CompleteViewModel : ObservableObject, IDisposable
{
    private readonly DispatcherTimer _timer;

    public CompleteViewModel(TimeSpan autoAdvanceDelay, Action onAutoAdvance)
    {
        _timer = new DispatcherTimer { Interval = autoAdvanceDelay };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            onAutoAdvance();
        };
        _timer.Start();
    }

    public void Dispose() => _timer.Stop();
}
