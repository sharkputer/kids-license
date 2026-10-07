using System.IO;
using kids_license.Core.Settings;

namespace kids_license.Core.Storage;

/// <summary>
/// 로그·사진의 실제 저장 폴더를 계산한다. 설정한 기본 폴더를 쓸 수 없으면(드라이브 분리,
/// 권한 없음 등) ProgramData 쪽으로 조용히 대체한다 — "경로가 사라져도 키오스크는 멈추지
/// 않는다"(14_로그와_데이터보관.md §4 "경로가 사라졌을 때").
/// </summary>
public static class StoragePaths
{
    /// <summary>날짜 하위 폴더 없이, 기준이 되는 기본 폴더만(정리 작업이 전체 트리를 훑을 때 씀).</summary>
    public static string ResolveLogBase(out bool usedFallback) =>
        ResolveBase(StorageContext.Current.Log.BaseFolder, LogSettings.DefaultBaseFolder, out usedFallback);

    public static string ResolvePhotoBase(out bool usedFallback) =>
        ResolveBase(StorageContext.Current.PhotoStorage.BaseFolder, PhotoStorageSettings.DefaultBaseFolder, out usedFallback);

    /// <summary>오늘(또는 지정한 날짜)의 로그가 실제로 들어갈 폴더. 폴더가 없으면 만든다.</summary>
    public static string ResolveLogDirectory(DateTime date, out bool usedFallback)
    {
        var baseDir = ResolveLogBase(out usedFallback);
        var dir = Path.Combine(baseDir, DateFolderFormatter.Format(StorageContext.Current.Log.DateFolderFormat, date));
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>해당 날짜의 사진이 실제로 들어갈 폴더. 폴더가 없으면 만든다.</summary>
    public static string ResolvePhotoDirectory(DateTime date, out bool usedFallback)
    {
        var baseDir = ResolvePhotoBase(out usedFallback);
        var dir = Path.Combine(baseDir, DateFolderFormatter.Format(StorageContext.Current.PhotoStorage.DateFolderFormat, date));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static string ResolveBase(string baseFolder, string fallbackBase, out bool usedFallback)
    {
        try
        {
            Directory.CreateDirectory(baseFolder);
            usedFallback = false;
            return baseFolder;
        }
        catch
        {
            usedFallback = true;
            Directory.CreateDirectory(fallbackBase);
            return fallbackBase;
        }
    }
}
