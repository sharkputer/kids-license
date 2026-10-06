namespace kids_license.Core.Settings;

/// <summary>
/// 필드 하나짜리 범위 검사. SettingsStore.Load()가 파일에서 읽은 값을 "고치는" 데 쓰고,
/// 설정 프로그램이 사용자가 입력 중인 값을 "막는"(저장 거부 + 메시지 표시) 데도 같은 걸 쓴다
/// — 두 곳이 서로 다른 기준을 쓰면 설정 프로그램에서는 통과했는데 키오스크에서 고쳐지는
/// (또는 그 반대) 상황이 생긴다.
/// </summary>
public static class SettingsValidator
{
    /// <summary>문제 없으면 null, 있으면 사람이 읽을 사유.</summary>
    public static string? ValidateCompleteScreenSeconds(int seconds)
    {
        if (seconds < ScreenSettings.MinCompleteScreenSeconds || seconds > ScreenSettings.MaxCompleteScreenSeconds)
            return $"{ScreenSettings.MinCompleteScreenSeconds}~{ScreenSettings.MaxCompleteScreenSeconds} 사이여야 합니다";
        return null;
    }
}
