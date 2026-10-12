namespace kids_license.Core.Settings;

public class ScreenSettings
{
    public const int MinCompleteScreenSeconds = 1;
    public const int MaxCompleteScreenSeconds = 30;

    public const int MinIdleTimeoutSeconds = 10;
    public const int MaxIdleTimeoutSeconds = 600;

    public const int MinMaxNameLength = 1;
    public const int MaxMaxNameLength = 20;

    public const string DefaultIssuedDateFormat = "yyyy.MM.dd";

    public const int MinPhotoSelectTimeoutSeconds = 5;
    public const int MaxPhotoSelectTimeoutSeconds = 120;

    /// <summary>
    /// 촬영 카운트다운을 몇부터 셀 수 있는지. 숫자는 배경 GIF 안에 그려져 있어서 아무 숫자나
    /// 되는 게 아니라 "그 숫자부터 세는 그림이 있는 것"만 고를 수 있다(FLOWLAB-192).
    /// </summary>
    public static readonly int[] AllowedPhotoCountdownStarts = { 3, 5 };

    /// <summary>완료 화면(m09_end)에 머무는 시간(초). 범위 1~30 — CompleteViewModel 참고.</summary>
    public int CompleteScreenSeconds { get; set; } = 3;

    public ScreenMode Mode { get; set; } = ScreenMode.Windowed;

    /// <summary>
    /// 쿠폰을 넣기 전 화면(쿠폰 넣기·쿠폰 실패)에서 아무 입력이 없을 때 시작 화면으로 돌아가는
    /// 시간(초). 범위 10~600 — MainViewModel이 상태별로 타이머를 건다(FLOWLAB-137).
    /// </summary>
    public int IdleTimeoutBeforeCouponSeconds { get; set; } = 60;

    /// <summary>
    /// 쿠폰을 넣은 뒤 화면(이름 입력·사진 선택)에서 아무 입력이 없을 때 시작 화면으로 돌아가는
    /// 시간(초). 쿠폰을 이미 썼으니 앞 화면보다 넉넉하게 준다. 범위 10~600.
    /// </summary>
    public int IdleTimeoutAfterCouponSeconds { get; set; } = 90;

    /// <summary>
    /// 촬영·이름 입력·사진 선택 화면의 홈 단추를 눌렀을 때 "처음으로 돌아갈까요?" 확인 창을
    /// 띄울지. 끄면 예전처럼 바로 시작 화면으로 간다(FLOWLAB-137).
    /// </summary>
    public bool ConfirmBeforeGoHome { get; set; } = true;

    /// <summary>
    /// 이름 입력 화면에서 받을 수 있는 최대 글자 수. 범위 1~20 — 넘기면 입력창과 카드 밖으로
    /// 글자가 넘친다(09_결정필요사항.md 9번). 조합 중인 한글 글자는 완성까지 허용한다.
    /// </summary>
    public int MaxNameLength { get; set; } = 12;

    /// <summary>
    /// 면허증 카드에 찍는 발급일 형식(.NET 날짜 서식 문자열). 예: yyyy.MM.dd / yyyy-MM-dd /
    /// yyyy년 M월 d일 / dd MMM yyyy. IssueSession이 이 값으로 발급일 문자열을 만든다.
    /// </summary>
    public string IssuedDateFormat { get; set; } = DefaultIssuedDateFormat;

    /// <summary>
    /// 촬영 카운트다운을 몇부터 세는지(3 또는 5). 운영 쪽에서 "5초는 너무 길다"고 해서
    /// 3부터 세는 것을 기본으로 바꿨다(FLOWLAB-192). 숫자는 배경 GIF가 그리기 때문에 값에
    /// 따라 그림 파일과 셔터 타이밍이 함께 바뀐다(kids_license의 PhotoCountdownProfile).
    /// </summary>
    public int PhotoCountdownStart { get; set; } = 3;

    /// <summary>
    /// 사진 선택 화면에 제한 시간을 둘지. 끄면 그 화면도 다른 화면처럼
    /// <see cref="IdleTimeoutAfterCouponSeconds"/>(무입력 시간)만 적용된다(FLOWLAB-192).
    /// </summary>
    public bool PhotoSelectTimeoutEnabled { get; set; } = true;

    /// <summary>
    /// 사진 선택 화면에 머물 수 있는 시간(초). 범위 5~120. 화면에 들어온 순간부터 세고
    /// 사진을 눌러도 다시 세지 않는다 — 대기 줄을 줄이려고 넣은 제한이라 누를 때마다
    /// 늘어나면 뜻이 없다.
    /// </summary>
    public int PhotoSelectTimeoutSeconds { get; set; } = 20;

    /// <summary>사진 선택 제한 시간이 다 됐을 때 할 일.</summary>
    public PhotoSelectTimeoutAction PhotoSelectTimeoutAction { get; set; } = PhotoSelectTimeoutAction.AutoAdvance;
}
