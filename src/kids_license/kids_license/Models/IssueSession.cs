using kids_license.Core.Settings;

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

    private readonly string _dateFormat;

    /// <summary>
    /// 카드에 찍는 날짜 형식은 설정 항목이다(FLOWLAB-137, Screen.IssuedDateFormat) — 예전엔
    /// 여기 상수였는데 디자이너 확인이 늦어지는 동안 현장에서 바꿔 볼 수 있어야 해서 뺐다.
    /// 설정 화면 미리보기와 같은 값이 나오도록 포맷은 SettingsValidator.FormatIssuedDate
    /// 한 곳만 통한다(문화권 차이로 미리보기와 실제가 달라지는 일을 막기 위함).
    /// </summary>
    public IssueSession(string? dateFormat = null)
    {
        _dateFormat = string.IsNullOrWhiteSpace(dateFormat)
            ? ScreenSettings.DefaultIssuedDateFormat
            : dateFormat;
    }

    /// <summary>발급일을 카드에 넣을 문자열로. 아직 발급이 시작되지 않았으면 빈 문자열.</summary>
    public string IssuedDateText =>
        IssuedAt is { } issuedAt ? SettingsValidator.FormatIssuedDate(issuedAt, _dateFormat) : string.Empty;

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
