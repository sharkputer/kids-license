namespace kids_license.Core.Storage;

/// <summary>
/// 발급 한 건이 끝날 때 로그·CSV에 남길 내용. kids_license 프로젝트의 IssueSession(화면끼리
/// 공유하는 상태)을 Core가 그대로 참조할 수 없어(Core -> kiosk는 역참조라 순환 참조가 됨)
/// 필요한 값만 담은 단순 DTO로 따로 둔다 — MainViewModel이 IssueSession에서 이 레코드를
/// 만들어 IssueRecorder.Record에 넘긴다.
/// </summary>
public sealed record IssueRecord(
    string IssueNumber,
    DateTime IssuedAt,
    string Name,
    IReadOnlyList<string> PhotoFileNames,
    int? SelectedPhotoNumber,
    string PhotoFolder,
    IssueResult Result);
