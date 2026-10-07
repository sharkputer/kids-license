using System.Globalization;
using System.IO;

namespace kids_license.Core.Storage;

/// <summary>
/// 발급 번호(S0012 꼴) — 그날의 몇 번째 발급인지. 쿠폰이 인식된 순간 매긴다
/// (14_로그와_데이터보관.md §2 "발급 번호"). 프로그램을 껐다 켜도 그날 번호를 이어가야
/// 해서, 별도 카운터 파일을 두지 않고 그날 CSV(issues_yyyy-MM-dd.csv)에 이미 쌓인 가장 큰
/// 번호를 읽어 그다음부터 시작한다 — 단일 진짜 출처(CSV)만 믿으면 카운터 파일과 CSV가
/// 서로 어긋날 일이 없다.
/// </summary>
public static class IssueNumberGenerator
{
    private static readonly object Lock = new();
    private static string? _cachedDate;
    private static int _nextNumber;

    public static string Next()
    {
        lock (Lock)
        {
            var today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (_cachedDate != today)
            {
                _cachedDate = today;
                _nextNumber = ReadMaxExistingNumber(today) + 1;
            }

            var number = _nextNumber++;
            return $"S{number:D4}";
        }
    }

    private static int ReadMaxExistingNumber(string dateText)
    {
        try
        {
            if (!DateTime.TryParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return 0;

            var dir = StoragePaths.ResolveLogDirectory(date, out _);
            var csvPath = Path.Combine(dir, DatedFileNaming.IssuesCsvFileName(date));
            if (!File.Exists(csvPath)) return 0;

            var max = 0;
            // session(세 번째 열)은 프로그램이 직접 쓰는 "S0012" 형식이라 쉼표·따옴표가 절대
            // 안 들어간다 — 뒤쪽 열(name 등)에 사용자 입력이 섞여도 이 열 위치는 안전하다.
            foreach (var line in File.ReadLines(csvPath).Skip(1))
            {
                var cols = line.Split(',');
                if (cols.Length > 2 && cols[2].Length > 1 && cols[2][0] == 'S' &&
                    int.TryParse(cols[2].AsSpan(1), out var n) && n > max)
                {
                    max = n;
                }
            }

            return max;
        }
        catch
        {
            return 0;
        }
    }
}
