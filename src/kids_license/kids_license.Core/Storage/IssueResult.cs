namespace kids_license.Core.Storage;

/// <summary>발급 한 건의 결과 — 완료·중단·인쇄 실패 모두 요약 줄을 남긴다(14_로그와_데이터보관.md §3).</summary>
public enum IssueResult
{
    Completed,
    Aborted,
    PrintFailed,
}
