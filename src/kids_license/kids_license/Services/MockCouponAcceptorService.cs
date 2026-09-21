namespace kids_license.Services;

/// <summary>
/// 실제 쿠폰 인식기 대신 코드로 성공/실패를 흉내내는 Mock. 화면(View)이 만들어지면
/// 키보드 단축키 등에서 SimulateAccept/SimulateReject를 호출해 테스트한다.
/// </summary>
public class MockCouponAcceptorService : ICouponAcceptorService
{
    public event EventHandler? CouponAccepted;
    public event EventHandler? CouponRejected;

    public void StartListening()
    {
    }

    public void StopListening()
    {
    }

    public void SimulateAccept() => CouponAccepted?.Invoke(this, EventArgs.Empty);

    public void SimulateReject() => CouponRejected?.Invoke(this, EventArgs.Empty);
}
