using System.IO;
using System.Text;
using kids_license.Core.Storage;

namespace kids_license.Core.Logging;

/// <summary>
/// 실행 로그(FLOWLAB-179). 한 줄 쓸 때마다 바로 디스크에 기록한다(전원이 뽑혀도 직전까지
/// 남게 — 매번 열고-쓰고-닫는다, 버퍼링된 핸들을 오래 들고 있지 않음). 키오스크와 설정
/// 프로그램이 번갈아 같은 날짜 파일에 쓸 수 있어 FileShare.ReadWrite로 연다.
///
/// 로그 기록 자체가 실패해도(권한 없음, 디스크 가득 등) 예외를 던지지 않는다 — "설정 때문에
/// 키오스크가 안 켜지는 일은 없어야 한다"(FLOWLAB-175)와 같은 원칙을 로그에도 적용한다.
/// </summary>
public static class KioskLog
{
    private static readonly object Lock = new();
    private static bool _warnedFallbackOnce;

    public static void Info(string message, string? issueNumber = null) => Write("INFO", issueNumber, message);

    public static void Warn(string message, string? issueNumber = null) => Write("WARN", issueNumber, message);

    public static void Error(string message, string? issueNumber = null) => Write("ERROR", issueNumber, message);

    /// <summary>발급 요약 줄 전용 — 14_로그와_데이터보관.md §3 "[ISSUE]로 찾으면 그날의 발급 목록".</summary>
    public static void Issue(string message, string? issueNumber) => Write("ISSUE", issueNumber, message);

    private static void Write(string level, string? issueNumber, string message)
    {
        lock (Lock)
        {
            try
            {
                var now = DateTime.Now;
                var dir = StoragePaths.ResolveLogDirectory(now, out var usedFallback);
                var path = Path.Combine(dir, DatedFileNaming.LogFileName(now));
                var line = $"{now:yyyy-MM-dd HH:mm:ss.fff} [{level,-5}] [{issueNumber ?? "-"}] {message}";

                using (var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var writer = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    writer.WriteLine(line);
                }

                if (usedFallback && !_warnedFallbackOnce)
                {
                    _warnedFallbackOnce = true;
                    Write("WARN", null, $"로그 기본 폴더를 쓸 수 없어 대체 경로({dir})에 기록합니다.");
                }
            }
            catch
            {
                // 로그 기록 실패는 무시한다 — 로그 때문에 키오스크가 멈추면 안 된다.
            }
        }
    }
}
