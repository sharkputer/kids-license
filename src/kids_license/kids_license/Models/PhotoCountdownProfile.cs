using kids_license.Core.Settings;

namespace kids_license.Models;

/// <summary>
/// 촬영 카운트다운 한 벌 — 배경 GIF 파일과 그 그림에 맞춘 시간 값을 묶어 둔다(FLOWLAB-192).
///
/// 숫자(5→4→3→2→1 / 3→2→1)는 코드가 아니라 배경 GIF 안에 그려져 있다. 그래서 "몇부터
/// 세는가"를 바꾸면 그림 파일과 셔터 타이밍이 함께 바뀌어야 하는데, 두 값을 따로 들고 있으면
/// 한쪽만 고쳐 어긋나기 쉽다 — 그림과 시간을 늘 같이 꺼내 쓰게 한 곳에 묶었다.
///
/// 3부터 세는 그림(m05_photo_count3.gif)은 원본에서 숫자 3이 나오기 직전부터 잘라 만든 것이다
/// (tools/make_count3_gif.py, 원본 프레임을 바이트 그대로 옮겨 색은 완전히 같다).
/// **알려진 한계**: 잘라 낸 그림은 한 바퀴가 끝나고 처음으로 돌아갈 때 배경 장식이 한 번
/// 튄다 — 원본은 0번 프레임으로 이어지도록 그려졌는데 이 그림은 중간 지점으로 돌아가기
/// 때문이다. 디자이너가 3카운트 그림을 새로 주면 사라진다.
/// </summary>
public sealed record PhotoCountdownProfile(
    int StartNumber,
    string GifFileName,
    TimeSpan GifLoop,
    TimeSpan ShutterAt)
{
    /// <summary>
    /// 원본 그림. ffmpeg로 241프레임을 전부 훑어 초록 원 안 흰 픽셀이 있는 구간을 뽑은 값
    /// (2026-10-01): 5: 0.21~0.78s / 4: 1.56~2.13s / 3: 2.91~3.48s / 2: 4.26~4.83s /
    /// 1: 5.64~6.18s. 요건이 "숫자 1이 지나간 직후 촬영"이라 셔터는 1이 사라지는 6.18초.
    /// </summary>
    public static readonly PhotoCountdownProfile From5 = new(
        5, "m05_photo.gif", TimeSpan.FromSeconds(7.23), TimeSpan.FromSeconds(6.18));

    /// <summary>
    /// 3부터 세는 그림. 원본 프레임 94~240(숫자 3이 나오기 직전부터 끝까지)을 그대로 쓰고,
    /// 앞에 "잘라 낸 시점의 화면" 3장을 쌓아 150프레임 4.50초로 만들었다. 원본 셔터
    /// 프레임(206)이 새 그림의 115번이라 셔터는 3.45초.
    /// </summary>
    public static readonly PhotoCountdownProfile From3 = new(
        3, "m05_photo_count3.gif", TimeSpan.FromSeconds(4.50), TimeSpan.FromSeconds(3.45));

    /// <summary>
    /// 설정값(Screen.PhotoCountdownStart)으로 고른다. 모르는 값이면 기본값(3부터)을 쓴다 —
    /// SettingsStore가 이미 범위를 고쳐 주지만 이 메서드만 보고도 안전하게.
    /// </summary>
    public static PhotoCountdownProfile For(int startNumber) => startNumber switch
    {
        5 => From5,
        _ => From3,
    };

    public static PhotoCountdownProfile For(ScreenSettings screen) => For(screen.PhotoCountdownStart);

    /// <summary>배경 GIF 주소. XAML의 SourceUri에 그대로 바인딩한다.</summary>
    public Uri GifUri => new($"pack://siteoforigin:,,,/Assets/{GifFileName}", UriKind.Absolute);

    /// <summary>셔터를 누른 뒤 다음 회차가 시작될 때까지 남은 시간(그림 한 바퀴를 다 돌리기 위함).</summary>
    public TimeSpan AfterShutter => GifLoop - ShutterAt;
}
