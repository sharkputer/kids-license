using kids_license.Core.Logging;

namespace kids_license.Core.Storage;

/// <summary>
/// 정리를 "언제" 돌릴지 담당 — 실제 지우는 로직은 RetentionService. 프로그램 시작할 때와
/// 대기 화면에 있을 때 주기적으로, 전부 뒤에서(14_로그와_데이터보관.md §4). 시작 호출과
/// 주기 호출이 겹칠 수 있어 한 번에 하나만 돌게 막는다.
/// </summary>
public static class RetentionRunner
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static void RunInBackground() => _ = RunOnceAsync();

    public static async Task RunOnceAsync()
    {
        if (!await Gate.WaitAsync(0)) return; // 이미 돌고 있으면 이번 요청은 건너뜀
        try
        {
            await Task.Run(() =>
            {
                var settings = StorageContext.Current.Retention;
                var service = new RetentionService();

                // 로그·사진을 한 번에 넘긴다 — 같은 드라이브에 있으면 RetentionService가 묶어서
                // "가장 오래된 날짜부터" 같이 지운다(따로 넘기면 용량이 거의 없는 로그 쪽
                // 반복이 사용률을 못 내려 로그 이력만 전부 사라지는 문제가 있었다).
                var kinds = new (string Folder, string Label)[]
                {
                    (StoragePaths.ResolveLogBase(out _), "로그"),
                    (StoragePaths.ResolvePhotoBase(out _), "사진"),
                };
                service.CleanupKinds(kinds, settings.ThresholdPercent, settings.CleanupUnitDays);
            });
        }
        catch (Exception ex)
        {
            KioskLog.Warn($"데이터 정리 중 오류 - {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Gate.Release();
        }
    }
}
