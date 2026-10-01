namespace kids_license.Models;

public enum KioskState
{
    /// <summary>S1 대기 화면</summary>
    Waiting,

    /// <summary>S1-2 쿠폰 투입 대기</summary>
    CouponInsert,

    /// <summary>S1-3 쿠폰 인식 실패(예외)</summary>
    CouponFail,

    /// <summary>S2 쿠폰 인식 완료</summary>
    CouponAccepted,

    /// <summary>S3 사진 촬영(누적)</summary>
    PhotoCapture,

    /// <summary>S4 이름 입력</summary>
    NameInput,

    /// <summary>S5 최종 확인(사진 선택)</summary>
    PhotoSelect,

    /// <summary>S6 발급 진행·수령 안내</summary>
    Issuing,

    /// <summary>m08-1 인쇄 실패(예외) — Figma에서 새로 확인된 화면</summary>
    PrintError,

    /// <summary>m09 완료 인사</summary>
    Complete,
}
