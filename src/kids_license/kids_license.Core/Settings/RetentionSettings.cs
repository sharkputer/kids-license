namespace kids_license.Core.Settings;

/// <summary>오래된 로그·사진을 지우는 기준(FLOWLAB-179). 기준은 저장 드라이브 사용률 —
/// 최대 보관 일수는 두지 않는다(사용자 결정, 14_로그와_데이터보관.md §1).</summary>
public class RetentionSettings
{
    public const int MinThresholdPercent = 50;

    /// <summary>프로그램 차원의 상한. 설정값이 뭐든 이 값을 넘겨 쌓지 않는다.</summary>
    public const int MaxThresholdPercent = 90;

    public const int MinCleanupUnitDays = 1;
    public const int MaxCleanupUnitDays = 365;

    /// <summary>드라이브 사용률이 이 값(%)을 넘으면 정리한다.</summary>
    public int ThresholdPercent { get; set; } = 80;

    /// <summary>한계를 넘으면 가장 오래된 날짜부터 이 일수만큼 지운다.</summary>
    public int CleanupUnitDays { get; set; } = 10;
}
