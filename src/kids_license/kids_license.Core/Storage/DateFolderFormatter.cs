using System.Globalization;
using System.IO;
using System.Text;

namespace kids_license.Core.Storage;

/// <summary>
/// "기본 폴더 + 날짜 폴더 형식" 중 날짜 폴더 형식을 다룬다(14_로그와_데이터보관.md §2).
///
/// .NET의 커스텀 날짜 서식 문자열을 그대로 쓰지 않는 이유: `/`는 "현재 문화권의 날짜 구분
/// 기호"로 치환되고(리터럴 슬래시가 아님), `\`는 다음 글자를 그대로 출력하라는 이스케이프
/// 문자라서, 경로 구분자로 쓰려는 의도와 충돌한다. 그래서 토큰(yyyy/MM/dd)과 구분 문자를
/// 직접 나눠 처리한다 — 토큰만 숫자로 바꾸고 구분 문자는 그대로 둔다.
/// </summary>
public static class DateFolderFormatter
{
    public static readonly char[] AllowedSeparators = { '\\', '/', '-', '_', '.' };

    /// <summary>자주 쓰는 형식 — 설정 화면 목록용.</summary>
    public static readonly string[] CommonPresets = { "yyyy\\MM\\dd", "yyyy\\MM", "yyyy-MM-dd" };

    /// <summary>
    /// 사용자가 입력한 형식을 정규화한다. 대소문자를 교정하고(yyyy/MM/dd), 허용된 구분 문자
    /// (\ / - _ .)만 받는다. 연(yyyy)·월(MM)은 반드시 있어야 한다. 실패하면 false를 돌려주고
    /// error에 이유를 담는다.
    /// </summary>
    public static bool TryNormalize(string? input, out string normalized, out string? error)
    {
        normalized = string.Empty;
        error = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            error = "형식을 입력하세요";
            return false;
        }

        var tokens = SplitKeepingSeparators(input.Trim());
        var hasYear = false;
        var hasMonth = false;
        var outTokens = new List<string>();

        foreach (var t in tokens)
        {
            if (t.Length == 1 && Array.IndexOf(AllowedSeparators, t[0]) >= 0)
            {
                outTokens.Add(t);
                continue;
            }

            var upper = t.ToUpperInvariant();
            string normalizedToken =
                upper.Length > 0 && upper.All(ch => ch == 'Y') ? "yyyy" :
                upper.Length > 0 && upper.All(ch => ch == 'M') ? "MM" :
                upper.Length > 0 && upper.All(ch => ch == 'D') ? "dd" :
                string.Empty;

            if (normalizedToken.Length == 0)
            {
                error = $"알 수 없는 조각 '{t}' — yyyy/MM/dd와 구분 문자(\\ / - _ .)만 쓸 수 있습니다";
                return false;
            }

            if (normalizedToken == "yyyy") hasYear = true;
            if (normalizedToken == "MM") hasMonth = true;
            outTokens.Add(normalizedToken);
        }

        if (!hasYear || !hasMonth)
        {
            error = "연(yyyy)과 월(MM)은 반드시 있어야 합니다";
            return false;
        }

        normalized = string.Concat(outTokens);
        return true;
    }

    /// <summary>정규화된 형식(TryNormalize를 통과한 값)을 실제 날짜로 바꾼다.</summary>
    public static string Format(string normalizedFormat, DateTime date)
    {
        var sb = new StringBuilder();
        foreach (var t in SplitKeepingSeparators(normalizedFormat))
        {
            if (t == "yyyy") { sb.Append(date.Year.ToString("D4", CultureInfo.InvariantCulture)); continue; }
            if (t == "MM") { sb.Append(date.Month.ToString("D2", CultureInfo.InvariantCulture)); continue; }
            if (t == "dd") { sb.Append(date.Day.ToString("D2", CultureInfo.InvariantCulture)); continue; }

            // 구분 문자 — \ 와 / 는 실제 경로 구분자로, - _ . 은 그대로 폴더 이름 글자로 쓴다.
            sb.Append(t is "\\" or "/" ? Path.DirectorySeparatorChar.ToString() : t);
        }

        return sb.ToString();
    }

    /// <summary>오늘 날짜 기준 "기본 폴더 + 형식"의 실제 경로 — 설정 화면 미리보기용.</summary>
    public static string PreviewPath(string baseFolder, string normalizedFormat, DateTime date) =>
        Path.Combine(baseFolder, Format(normalizedFormat, date));

    private static List<string> SplitKeepingSeparators(string input)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        foreach (var c in input)
        {
            if (Array.IndexOf(AllowedSeparators, c) >= 0)
            {
                if (current.Length > 0) { result.Add(current.ToString()); current.Clear(); }
                result.Add(c.ToString());
            }
            else
            {
                current.Append(c);
            }
        }

        if (current.Length > 0) result.Add(current.ToString());
        return result;
    }
}
