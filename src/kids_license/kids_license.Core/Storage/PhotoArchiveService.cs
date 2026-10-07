using System.IO;
using System.Windows.Media.Imaging;
using kids_license.Core.Logging;
using kids_license.Core.Settings;

namespace kids_license.Core.Storage;

/// <summary>
/// 촬영 원본(자르기 전 전체 화면, 거울 반전 없음)을 설정한 형식으로 저장한다
/// (14_로그와_데이터보관.md §3 "사진 원본"). 파일 이름은 캡처 즉시(동기) 정해서 돌려주고 —
/// 발급 요약 줄(IssueRecorder)이 당장 그 이름을 알아야 하므로 — 실제 디스크 쓰기는 뒤에서
/// 한다. BMP 1080p 한 장이 6MB대라 UI 스레드를 막으면 셔터 간격(7.23초)을 밀어낼 수 있다.
/// 저장 실패는 로그만 남기고 삼킨다 — 저장 때문에 촬영 흐름이 멈추면 안 된다.
/// </summary>
public static class PhotoArchiveService
{
    private static bool _warnedFallbackOnce;

    public static string BuildFileName(string? issueNumber, int shotNumber, DateTime timestamp)
    {
        var ext = StorageContext.Current.PhotoStorage.Format switch
        {
            PhotoImageFormat.Png => "png",
            PhotoImageFormat.Jpeg => "jpg",
            _ => "bmp",
        };
        return DatedFileNaming.PhotoFileName(issueNumber, shotNumber, timestamp, ext);
    }

    /// <summary>파일 이름을 즉시 정해 돌려주고, 실제 인코딩·저장은 백그라운드 Task에서 한다.</summary>
    public static string ArchiveInBackground(BitmapSource rawFrame, string? issueNumber, int shotNumber, DateTime timestamp)
    {
        var fileName = BuildFileName(issueNumber, shotNumber, timestamp);
        _ = Task.Run(() => SaveNow(rawFrame, fileName, timestamp, issueNumber));
        return fileName;
    }

    private static void SaveNow(BitmapSource rawFrame, string fileName, DateTime timestamp, string? issueNumber)
    {
        try
        {
            var dir = StoragePaths.ResolvePhotoDirectory(timestamp, out var usedFallback);
            var path = Path.Combine(dir, fileName);

            BitmapEncoder encoder = StorageContext.Current.PhotoStorage.Format switch
            {
                PhotoImageFormat.Png => new PngBitmapEncoder(),
                PhotoImageFormat.Jpeg => new JpegBitmapEncoder { QualityLevel = 90 },
                _ => new BmpBitmapEncoder(),
            };
            encoder.Frames.Add(BitmapFrame.Create(rawFrame));

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read))
            {
                encoder.Save(fs);
            }

            KioskLog.Info($"사진 원본 저장함 {fileName}", issueNumber);

            if (usedFallback && !_warnedFallbackOnce)
            {
                _warnedFallbackOnce = true;
                KioskLog.Warn($"사진 기본 폴더를 쓸 수 없어 대체 경로({dir})에 저장합니다.", issueNumber);
            }
        }
        catch (Exception ex)
        {
            KioskLog.Warn($"사진 원본 저장 실패({fileName}) - {ex.GetType().Name}: {ex.Message}", issueNumber);
        }
    }
}
