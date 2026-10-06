namespace kids_license.Core.Settings;

public class ScreenSettings
{
    public const int MinCompleteScreenSeconds = 1;
    public const int MaxCompleteScreenSeconds = 30;

    /// <summary>완료 화면(m09_end)에 머무는 시간(초). 범위 1~30 — CompleteViewModel 참고.</summary>
    public int CompleteScreenSeconds { get; set; } = 3;

    public ScreenMode Mode { get; set; } = ScreenMode.Windowed;
}
