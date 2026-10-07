using System.Globalization;
using System.Text.RegularExpressions;

namespace kids_license.Core.Storage;

/// <summary>
/// 우리가 만드는 파일 세 가지의 이름 규칙을 한 곳에 모은다 — 파일을 만드는 쪽(KioskLog,
/// IssueRecorder, PhotoArchiveService)과 정리 대상을 판단하는 쪽(RetentionService)이 반드시
/// 같은 정의를 써야 한다. 기본 폴더에 날짜가 든 남의 파일이 섞여 있어도 **정확히 이 이름과
/// 일치하는 파일만** 우리 데이터로 취급한다 — 예전엔 파일 이름 어디든 yyyy-MM-dd가 있으면
/// 날짜로 읽어서, 사용자가 기본 폴더를 다른 파일이 있는 곳으로 잡으면 `2024-05-01_보고서.pdf`
/// 같은 남의 파일까지 정리·용량 계산 대상이 됐었다(core-fe 지적으로 고침).
/// </summary>
public static partial class DatedFileNaming
{
    public static string LogFileName(DateTime date) => $"kids_license_{date:yyyy-MM-dd}.log";

    public static string IssuesCsvFileName(DateTime date) => $"issues_{date:yyyy-MM-dd}.csv";

    public static string PhotoFileName(string? issueNumber, int shotNumber, DateTime timestamp, string extension) =>
        $"{timestamp:yyyy-MM-dd_HHmmss}_{issueNumber ?? "S0000"}_{shotNumber}.{extension}";

    [GeneratedRegex(@"^kids_license_(\d{4}-\d{2}-\d{2})\.log$", RegexOptions.IgnoreCase)]
    private static partial Regex LogPattern();

    [GeneratedRegex(@"^issues_(\d{4}-\d{2}-\d{2})\.csv$", RegexOptions.IgnoreCase)]
    private static partial Regex IssuesCsvPattern();

    [GeneratedRegex(@"^(\d{4}-\d{2}-\d{2})_\d{6}_S\d+_\d+\.(bmp|png|jpg|jpeg)$", RegexOptions.IgnoreCase)]
    private static partial Regex PhotoPattern();

    /// <summary>
    /// 파일 이름이 위 세 형식 중 하나와 정확히 일치하면 그 날짜를, 아니면 null을 돌려준다.
    /// 정리(RetentionService)·"가장 오래된/최근 파일 날짜"·누적 크기 계산이 전부 이 메서드
    /// 하나만 통해 "이게 우리 파일인지"와 "날짜가 언제인지"를 같이 판단한다.
    /// </summary>
    public static DateTime? ExtractOwnedDate(string fileName)
    {
        var m = LogPattern().Match(fileName);
        if (!m.Success) m = IssuesCsvPattern().Match(fileName);
        if (!m.Success) m = PhotoPattern().Match(fileName);
        if (!m.Success) return null;

        return DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;
    }
}
