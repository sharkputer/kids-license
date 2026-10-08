using System.IO;
using System.Text;
using kids_license.Core.Logging;

namespace kids_license.Core.Storage;

/// <summary>
/// 발급 1건이 끝날 때(완료·중단·인쇄 실패) 로그에 요약 한 줄을 남기고, 같은 내용을
/// issues_yyyy-MM-dd.csv에도 한 줄 쌓는다(14_로그와_데이터보관.md §3).
/// </summary>
public static class IssueRecorder
{
    private const string CsvHeader = "date,time,session,name,photo1,photo2,photo3,selected,result,photo_folder";

    public static void Record(IssueRecord record)
    {
        var resultText = ResultText(record.Result);

        var photosJoined = string.Join(",", record.PhotoFileNames);
        KioskLog.Issue(
            $"name=\"{record.Name}\" photos={photosJoined} selected={record.SelectedPhotoNumber?.ToString() ?? "-"} result={resultText}",
            record.IssueNumber);

        AppendCsvRow(record, resultText);
    }

    private static string ResultText(IssueResult result) => result switch
    {
        IssueResult.Completed => "완료",
        IssueResult.PrintFailed => "인쇄 실패",
        IssueResult.TimedOut => "시간 초과",
        _ => "중단",
    };

    private static void AppendCsvRow(IssueRecord record, string resultText)
    {
        try
        {
            var dir = StoragePaths.ResolveLogDirectory(record.IssuedAt, out var usedFallback);
            if (usedFallback)
                KioskLog.Warn($"로그 기본 폴더를 쓸 수 없어 대체 경로({dir})에 발급 기록을 남깁니다.", record.IssueNumber);

            var path = Path.Combine(dir, DatedFileNaming.IssuesCsvFileName(record.IssuedAt));
            var isNewFile = !File.Exists(path);

            var photos = record.PhotoFileNames;
            string Photo(int i) => i < photos.Count ? Csv(photos[i]) : "";

            var row = string.Join(",",
                record.IssuedAt.ToString("yyyy-MM-dd"),
                record.IssuedAt.ToString("HH:mm:ss"),
                record.IssueNumber,
                Csv(record.Name),
                Photo(0), Photo(1), Photo(2),
                record.SelectedPhotoNumber?.ToString() ?? "",
                resultText,
                Csv(record.PhotoFolder));

            using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            // BOM은 새 파일을 만들 때만 적는다 — 기존 파일에 이어 쓰면서 또 적으면 파일 중간에
            // BOM 바이트가 끼어 들어간다(엑셀이 그 지점부터 글자를 깨뜨려 읽음).
            using var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: isNewFile));
            if (isNewFile) writer.WriteLine(CsvHeader);
            writer.WriteLine(row);
        }
        catch (Exception ex)
        {
            KioskLog.Warn($"발급 기록 CSV 쓰기 실패 - {ex.GetType().Name}: {ex.Message}", record.IssueNumber);
        }
    }

    private static string Csv(string value)
    {
        if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
