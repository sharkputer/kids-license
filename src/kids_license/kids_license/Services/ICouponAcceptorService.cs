namespace kids_license.Services;

/// <summary>
/// 쿠폰(또는 지폐) 인식기 연동. 실제 하드웨어는 핀 신호(BUSY/VEND/JAM 등) 기반 이벤트 방식이라
/// 이벤트로 설계함 — 하드웨어 실사 전까지는 Mock 구현체가 대신 이벤트를 발생시킨다.
/// </summary>
public interface ICouponAcceptorService
{
    event EventHandler? CouponAccepted;
    event EventHandler? CouponRejected;

    void StartListening();
    void StopListening();
}
