using System.IO;

namespace kids_license.Core.Storage;

/// <summary>
/// 드라이브 사용률을 읽는 부분만 떼어낸 인터페이스 — 정리 로직(RetentionService) 시험에서
/// 실제 디스크를 채우지 않고 사용률을 가짜로 바꿔 끼울 수 있게 한다.
/// </summary>
public interface IDriveUsageProvider
{
    /// <summary>해당 경로가 속한 드라이브의 사용률(0~100).</summary>
    double GetUsedPercent(string anyPathOnDrive);
}

public sealed class DriveInfoUsageProvider : IDriveUsageProvider
{
    public double GetUsedPercent(string anyPathOnDrive)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(anyPathOnDrive));
        if (string.IsNullOrEmpty(root)) return 0;

        var drive = new DriveInfo(root);
        if (!drive.IsReady || drive.TotalSize == 0) return 0;

        var used = drive.TotalSize - drive.AvailableFreeSpace;
        return used * 100.0 / drive.TotalSize;
    }
}
