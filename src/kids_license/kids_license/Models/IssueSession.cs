namespace kids_license.Models;

/// <summary>
/// 발급 1회분(Waiting에서 시작해 Complete로 끝나는 한 사이클) 동안 화면들이 공유하는 데이터.
/// 지금까지는 화면끼리 콜백만 주고받아서 PhotoCapture가 찍은 사진·NameInput이 받은 이름이
/// 다음 화면으로 넘어갈 방법이 없었다. MainViewModel이 이 객체 하나를 들고 각 화면 ViewModel
/// 생성자에 넘겨주는 방식 — 싱글톤/정적 상태나 메신저를 쓰지 않은 이유는 00_진행상황.md 참고.
/// </summary>
public class IssueSession
{
    public List<byte[]> Photos { get; } = new();

    /// <summary>Photos와 같은 순서로 대응하는, 백그라운드에 저장 중인 원본 사진 파일 이름
    /// (FLOWLAB-179, PhotoArchiveService.ArchiveInBackground가 즉시 정해 돌려줌).</summary>
    public List<string> PhotoFileNames { get; } = new();

    /// <summary>그날의 발급 번호("S0012"). 쿠폰 인식 순간 매겨진다(IssueNumberGenerator).</summary>
    public string? IssueNumber { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>PhotoSelect에서 고른 사진. -1이면 아직 안 고름.</summary>
    public int SelectedPhotoIndex { get; set; } = -1;

    public byte[]? SelectedPhoto =>
        SelectedPhotoIndex >= 0 && SelectedPhotoIndex < Photos.Count ? Photos[SelectedPhotoIndex] : null;

    /// <summary>
    /// 발급일. 화면에 쓸 때마다 DateTime.Now를 부르지 않고 발급 시작 시점에 한 번 정해 둔다 —
    /// 카드 미리보기에 보이는 날짜와 나중에 프린터로 찍을 날짜가 달라지면 안 되기 때문
    /// (한 사람이 발급받는 도중 자정을 넘기는 경우까지 포함).
    /// </summary>
    public DateTime? IssuedAt { get; private set; }

    /// <summary>
    /// 카드에 찍는 날짜 형식. **디자이너 확인 전 임시값**(공유 시트 12번) — 형식이 정해지면
    /// 여기만 고치면 화면과 인쇄가 같이 따라온다.
    /// </summary>
    public const string DateFormat = "yyyy.MM.dd";

    /// <summary>발급일을 카드에 넣을 문자열로. 아직 발급이 시작되지 않았으면 빈 문자열.</summary>
    public string IssuedDateText => IssuedAt?.ToString(DateFormat) ?? string.Empty;

    /// <summary>
    /// 발급 시작(쿠폰 인식 성공) 시점에 호출. 대기 화면에 오래 머물다 자정을 넘겨도
    /// 실제로 발급을 시작한 날짜가 찍히도록, Reset이 아니라 여기서 날짜를 정한다.
    /// </summary>
    public void Start() => IssuedAt = DateTime.Now;

    /// <summary>대기 화면으로 돌아갈 때(세션 종료) 호출 — 다음 관람객에게 이전 데이터가 남지 않게.</summary>
    public void Reset()
    {
        Photos.Clear();
        PhotoFileNames.Clear();
        IssueNumber = null;
        Name = string.Empty;
        SelectedPhotoIndex = -1;
        IssuedAt = null;
    }
}
