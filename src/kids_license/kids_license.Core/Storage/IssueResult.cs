namespace kids_license.Core.Storage;

/// <summary>발급 한 건의 결과 — 완료·중단·인쇄 실패·시간 초과 모두 요약 줄을 남긴다(14_로그와_데이터보관.md §3).</summary>
public enum IssueResult
{
    Completed,
    Aborted,
    PrintFailed,

    /// <summary>무입력 타임아웃으로 시작 화면에 돌아간 경우(FLOWLAB-137) — 홈 단추로 그만둔 Aborted와 구분한다.</summary>
    TimedOut,
}
