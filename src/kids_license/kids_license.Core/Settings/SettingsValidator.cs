using System.Globalization;
using kids_license.Core.Storage;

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

    /// <summary>무입력 타임아웃(초) — 쿠폰 넣기 전·후 두 값에 같은 범위를 쓴다(FLOWLAB-137).</summary>
    public static string? ValidateIdleTimeoutSeconds(int seconds)
    {
        if (seconds < ScreenSettings.MinIdleTimeoutSeconds || seconds > ScreenSettings.MaxIdleTimeoutSeconds)
            return $"{ScreenSettings.MinIdleTimeoutSeconds}~{ScreenSettings.MaxIdleTimeoutSeconds} 사이여야 합니다";
        return null;
    }

    public static string? ValidateMaxNameLength(int length)
    {
        if (length < ScreenSettings.MinMaxNameLength || length > ScreenSettings.MaxMaxNameLength)
            return $"{ScreenSettings.MinMaxNameLength}~{ScreenSettings.MaxMaxNameLength} 사이여야 합니다";
        return null;
    }

    /// <summary>
    /// 발급일 표기 형식(.NET 날짜 서식 문자열)이 실제로 쓸 수 있는 값인지 검사한다.
    /// 설정 화면의 미리보기와 키오스크의 실제 출력이 어긋나지 않도록 양쪽 다
    /// InvariantCulture로 포맷한다(FormatIssuedDate).
    /// </summary>
    public static string? ValidateIssuedDateFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format)) return "형식을 입력하세요";

        try
        {
            var sample = FormatIssuedDate(DateTime.Now, format);
            if (string.IsNullOrEmpty(sample)) return "날짜 형식이 올바르지 않습니다";
            return null;
        }
        catch (FormatException)
        {
            return "날짜 형식이 올바르지 않습니다";
        }
    }

    /// <summary>발급일 문자열을 만드는 단 하나의 경로 — 설정 미리보기와 카드 표시가 같은 값을 쓰게.</summary>
    public static string FormatIssuedDate(DateTime date, string format) =>
        date.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>
    /// 사진 선택 화면 제한 시간(초). 범위 5~120 — 5초보다 짧으면 손님이 사진을 볼 틈이
    /// 없고, 2분을 넘기면 "대기 줄을 줄인다"는 목적에서 벗어난다(FLOWLAB-192).
    /// </summary>
    public static string? ValidatePhotoSelectTimeoutSeconds(int seconds)
    {
        if (seconds < ScreenSettings.MinPhotoSelectTimeoutSeconds || seconds > ScreenSettings.MaxPhotoSelectTimeoutSeconds)
            return $"{ScreenSettings.MinPhotoSelectTimeoutSeconds}~{ScreenSettings.MaxPhotoSelectTimeoutSeconds} 사이여야 합니다";
        return null;
    }

    /// <summary>
    /// 촬영 카운트다운 시작 숫자. 아무 숫자나 되는 게 아니라 그 숫자부터 세는 배경 GIF가
    /// 있는 것만 고를 수 있다(FLOWLAB-192).
    /// </summary>
    public static string? ValidatePhotoCountdownStart(int start)
    {
        if (Array.IndexOf(ScreenSettings.AllowedPhotoCountdownStarts, start) < 0)
            return $"{string.Join(" 또는 ", ScreenSettings.AllowedPhotoCountdownStarts)} 중에서 고를 수 있습니다";
        return null;
    }

    public static string? ValidateJpegQuality(int quality)
    {
        if (quality < PhotoStorageSettings.MinJpegQuality || quality > PhotoStorageSettings.MaxJpegQuality)
            return $"{PhotoStorageSettings.MinJpegQuality}~{PhotoStorageSettings.MaxJpegQuality} 사이여야 합니다";
        return null;
    }

    /// <summary>날짜 폴더 형식 문자열 검사 — 통과하면 정규화된 값을 normalized에 담는다.</summary>
    public static string? ValidateDateFolderFormat(string? format, out string normalized)
    {
        if (DateFolderFormatter.TryNormalize(format, out normalized, out var error)) return null;
        return error;
    }

    public static string? ValidateRetentionThresholdPercent(int percent)
    {
        if (percent < RetentionSettings.MinThresholdPercent || percent > RetentionSettings.MaxThresholdPercent)
            return $"{RetentionSettings.MinThresholdPercent}~{RetentionSettings.MaxThresholdPercent} 사이여야 합니다";
        return null;
    }

    public static string? ValidateRetentionCleanupUnitDays(int days)
    {
        if (days < RetentionSettings.MinCleanupUnitDays || days > RetentionSettings.MaxCleanupUnitDays)
            return $"{RetentionSettings.MinCleanupUnitDays}~{RetentionSettings.MaxCleanupUnitDays} 사이여야 합니다";
        return null;
    }
}
