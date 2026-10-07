using System.IO;
using kids_license.Core.Logging;

namespace kids_license.Core.Storage;

public sealed record RetentionCleanupResult(int DeletedFileCount, long FreedBytes, DateTime? DeletedThroughDate);

/// <summary>
/// 오래된 로그·사진을 지운다(14_로그와_데이터보관.md §4). 기준은 **드라이브** 사용률이다.
///
/// 로그와 사진이 같은 드라이브에 있으면 **한 묶음으로** 본다 — 한 번 돌 때 그 묶음 전체에서
/// 가장 오래된 날짜 N일을 고르고, 그 날짜에 해당하는 로그·CSV·사진을 **같이** 지운 뒤 사용률을
/// 다시 잰다. 종류별로 따로 "한계 넘으면 지우고 다시 재보기"를 반복하면, 로그는 용량이 거의
/// 없어서 사용률을 거의 못 내리는데도 "오늘 이전 로그가 없어질 때까지"(=로그 이력 전부) 먼저
/// 소진된 뒤에야 사진 정리로 넘어가는 문제가 있었다(core-fe 지적 — 사진 10일치만 지우면 될
/// 상황에서 로그 역사가 통째로 사라짐). 다른 드라이브에 있는 종류는 서로 영향을 안 주게
/// 자연히 따로 처리된다(드라이브별로 묶이므로).
/// </summary>
public sealed class RetentionService
{
    private readonly IDriveUsageProvider _driveUsage;

    public RetentionService(IDriveUsageProvider? driveUsage = null)
    {
        _driveUsage = driveUsage ?? new DriveInfoUsageProvider();
    }

    /// <summary>
    /// 여러 종류(로그/사진 등)를 한 번에 정리한다. 같은 드라이브에 있는 종류끼리는 묶어서
    /// "가장 오래된 날짜부터 지우는 단위만큼"을 종류 구분 없이 함께 지운다. 다른 드라이브는
    /// 따로 처리된다.
    /// </summary>
    public RetentionCleanupResult CleanupKinds(IReadOnlyList<(string Folder, string Label)> kinds, int thresholdPercent, int cleanupUnitDays)
    {
        var totalDeleted = 0;
        long totalFreed = 0;
        DateTime? deletedThroughDate = null;

        foreach (var group in GroupByDrive(kinds))
        {
            var result = ProcessDriveGroup(group, thresholdPercent, cleanupUnitDays, dryRun: false);
            totalDeleted += result.DeletedFileCount;
            totalFreed += result.FreedBytes;
            if (result.DeletedThroughDate != null && (deletedThroughDate == null || result.DeletedThroughDate > deletedThroughDate))
                deletedThroughDate = result.DeletedThroughDate;
        }

        return new RetentionCleanupResult(totalDeleted, totalFreed, deletedThroughDate);
    }

    /// <summary>
    /// 실제로 지우지 않고 "지금 정리하면 어디까지 지워질지"만 계산한다(설정 프로그램이 저장
    /// 전에 미리 알려주는 용도, 14_로그와_데이터보관.md §5). 드라이브별로 묶어서, 이미 한계를
    /// 넘은 드라이브만 결과에 담는다 — 넘지 않은 드라이브는 알릴 게 없으므로 생략.
    /// </summary>
    public IReadOnlyList<(IReadOnlyList<string> Labels, RetentionCleanupResult Result)> PreviewCleanupKinds(
        IReadOnlyList<(string Folder, string Label)> kinds, int thresholdPercent, int cleanupUnitDays)
    {
        var results = new List<(IReadOnlyList<string>, RetentionCleanupResult)>();

        foreach (var group in GroupByDrive(kinds))
        {
            var representative = group[0].Folder;
            if (_driveUsage.GetUsedPercent(representative) < thresholdPercent) continue;

            var preview = ProcessDriveGroup(group, thresholdPercent, cleanupUnitDays, dryRun: true);
            results.Add((group.Select(k => k.Label).Distinct().ToList(), preview));
        }

        return results;
    }

    private static List<List<(string Folder, string Label)>> GroupByDrive(IReadOnlyList<(string Folder, string Label)> kinds) =>
        kinds
            .GroupBy(k => Path.GetPathRoot(Path.GetFullPath(k.Folder)) ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.ToList())
            .ToList();

    /// <summary>
    /// 같은 드라이브에 있다고 전제한 종류 묶음 하나를 처리한다. dryRun이면 한 라운드(한 번의
    /// "가장 오래된 cleanupUnitDays일") 분량만 계산하고 실제로는 안 지운다 — 저장 전 미리
    /// 알림은 "최소 이만큼은 지워진다"만 보여주면 충분해서, 지운 뒤 사용률을 다시 재는 반복까지
    /// 시뮬레이션하지는 않는다.
    /// </summary>
    private RetentionCleanupResult ProcessDriveGroup(
        IReadOnlyList<(string Folder, string Label)> kinds, int thresholdPercent, int cleanupUnitDays, bool dryRun)
    {
        var deletedFiles = 0;
        long freedBytes = 0;
        DateTime? deletedThroughDate = null;
        var today = DateTime.Now.Date;
        var representative = kinds[0].Folder;
        var label = string.Join("·", kinds.Select(k => k.Label).Distinct());

        while (true)
        {
            var usedPercent = _driveUsage.GetUsedPercent(representative);
            if (usedPercent < thresholdPercent) break;

            var allDated = kinds
                .Where(k => Directory.Exists(k.Folder))
                .SelectMany(k => EnumerateOwnedDatedFiles(k.Folder))
                .Where(f => f.Date < today)
                .ToList();
            var candidateDates = allDated.Select(f => f.Date).Distinct().OrderBy(d => d).ToList();

            if (candidateDates.Count == 0)
            {
                if (!dryRun)
                    KioskLog.Warn($"{label} 정리: 적치 한계({thresholdPercent}%)를 넘었지만 지울 수 있는(오늘 이전) 파일이 없습니다 — 사용률 {usedPercent:F1}%");
                break;
            }

            var cutoff = candidateDates.Take(cleanupUnitDays).Last();
            var toDelete = allDated.Where(f => f.Date <= cutoff).ToList();

            if (dryRun)
            {
                foreach (var f in toDelete)
                {
                    deletedFiles++;
                    try { freedBytes += new FileInfo(f.Path).Length; } catch { /* 미리보기용 추정이라 실패해도 무시 */ }
                    if (deletedThroughDate == null || f.Date > deletedThroughDate) deletedThroughDate = f.Date;
                }
                break;
            }

            // 지운 파일의 폴더만(기본 폴더별로) 모아서, 그 폴더들만 위로 훑으며 빈 폴더를 지운다
            // — 원래부터 비어 있던 남의 폴더는 절대 건드리지 않는다(core-fe 지적).
            var touchedDirsByBase = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            var roundDeletedCount = 0;
            var roundFailures = new List<(string Path, Exception Ex)>();

            foreach (var f in toDelete)
            {
                try
                {
                    var size = new FileInfo(f.Path).Length;
                    File.Delete(f.Path);
                    deletedFiles++;
                    roundDeletedCount++;
                    freedBytes += size;
                    if (deletedThroughDate == null || f.Date > deletedThroughDate) deletedThroughDate = f.Date;

                    if (!touchedDirsByBase.TryGetValue(f.BaseFolder, out var dirs))
                    {
                        dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        touchedDirsByBase[f.BaseFolder] = dirs;
                    }
                    dirs.Add(Path.GetDirectoryName(f.Path)!);
                }
                catch (Exception ex)
                {
                    roundFailures.Add((f.Path, ex));
                }
            }

            foreach (var (baseFolder, dirs) in touchedDirsByBase)
                RemoveEmptyDirectoriesUpward(dirs, baseFolder);

            if (roundFailures.Count > 0)
            {
                // 파일마다 한 줄씩 남기면 수만 장이 한꺼번에 실패할 때 로그가 그것만으로
                // 가득 찬다 — 라운드당 요약 한 줄(몇 개 실패, 첫 번째 사유)로 줄인다.
                var first = roundFailures[0];
                KioskLog.Warn($"{label} 정리 중 파일 삭제 실패 {roundFailures.Count}건 — 첫 번째: {first.Path} ({first.Ex.GetType().Name}: {first.Ex.Message})");
            }

            if (roundDeletedCount == 0)
            {
                // 이번 라운드에서 하나도 못 지웠다(전부 잠겨 있거나 권한 없음 등) — 사용률도
                // 후보 날짜도 그대로라 계속 돌면 같은 라운드를 끝없이 반복하게 된다. 다음 정리
                // 주기(시작 시·대기 화면 10분마다)에 다시 시도하면 되므로 여기서 멈춘다.
                KioskLog.Warn($"{label} 정리: 이번 라운드에서 지운 파일이 0개라 멈춥니다 — 다음 정리 때 다시 시도합니다.");
                break;
            }
        }

        if (!dryRun && deletedFiles > 0)
        {
            KioskLog.Info($"{label} 정리 완료: {deletedThroughDate:yyyy-MM-dd}까지 {deletedFiles}개 파일, {freedBytes / 1024.0 / 1024.0:F1}MB 비움");
        }

        return new RetentionCleanupResult(deletedFiles, freedBytes, deletedThroughDate);
    }

    private static IEnumerable<(string Path, DateTime Date, string BaseFolder)> EnumerateOwnedDatedFiles(string baseFolder)
    {
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(baseFolder, "*", SearchOption.AllDirectories);
        }
        catch
        {
            yield break;
        }

        foreach (var f in files)
        {
            var date = DatedFileNaming.ExtractOwnedDate(Path.GetFileName(f));
            if (date != null) yield return (f, date.Value, baseFolder);
        }
    }

    /// <summary>
    /// 지운 파일이 있던 폴더에서 시작해 위로(부모 쪽으로) 올라가며, 완전히 빈 폴더만 지운다.
    /// baseFolder를 벗어나지 않고 baseFolder 자체는 지우지 않는다 — 우리가 방금 비운 폴더만
    /// 건드리므로, 처음부터 비어 있던 남의 폴더(예: 엉뚱한 기본 폴더에 섞인 다른 빈 폴더)는
    /// 애초에 이 메서드 호출 대상에 안 들어와 안전하다.
    /// </summary>
    private static void RemoveEmptyDirectoriesUpward(IEnumerable<string> touchedDirectories, string baseFolder)
    {
        string baseFull;
        try
        {
            baseFull = Path.GetFullPath(baseFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return;
        }

        foreach (var startDir in touchedDirectories.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string? dir = startDir;
            while (!string.IsNullOrEmpty(dir))
            {
                string fullDir;
                try
                {
                    fullDir = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                }
                catch
                {
                    break;
                }

                if (string.Equals(fullDir, baseFull, StringComparison.OrdinalIgnoreCase)) break;
                if (!fullDir.StartsWith(baseFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) break;

                try
                {
                    if (!Directory.Exists(fullDir)) break;
                    if (Directory.EnumerateFileSystemEntries(fullDir).Any()) break;
                    Directory.Delete(fullDir);
                }
                catch
                {
                    break; // 권한 문제 등 — 다음 정리 때 다시 시도.
                }

                dir = Path.GetDirectoryName(fullDir);
            }
        }
    }

    /// <summary>날짜 폴더를 이름순으로 훑어 첫 파일에서 구한다(전체를 다 뒤지지 않게).</summary>
    public static DateTime? FindOldestFileDate(string folder) => FindEdgeFileDate(folder, newest: false);

    public static DateTime? FindNewestFileDate(string folder) => FindEdgeFileDate(folder, newest: true);

    private static DateTime? FindEdgeFileDate(string folder, bool newest)
    {
        try
        {
            if (!Directory.Exists(folder)) return null;

            var files = Directory.EnumerateFiles(folder);
            files = newest
                ? files.OrderByDescending(f => f, StringComparer.Ordinal)
                : files.OrderBy(f => f, StringComparer.Ordinal);

            foreach (var f in files)
            {
                var d = DatedFileNaming.ExtractOwnedDate(Path.GetFileName(f));
                if (d != null) return d;
            }

            var dirs = Directory.EnumerateDirectories(folder);
            dirs = newest
                ? dirs.OrderByDescending(d => d, StringComparer.Ordinal)
                : dirs.OrderBy(d => d, StringComparer.Ordinal);

            foreach (var dir in dirs)
            {
                var found = FindEdgeFileDate(dir, newest);
                if (found != null) return found;
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>누적 데이터 크기(설정 화면 "현재 상태" 표시용) — 우리 파일 이름과 일치하는 것만
    /// 센다. 폴더 전체를 훑으므로 자주 부르지 않는다.</summary>
    public static long ComputeTotalSize(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return 0;
            return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Where(f => DatedFileNaming.ExtractOwnedDate(Path.GetFileName(f)) != null)
                .Sum(f => { try { return new FileInfo(f).Length; } catch { return 0L; } });
        }
        catch
        {
            return 0;
        }
    }
}
