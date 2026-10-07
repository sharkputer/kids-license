using System.Windows.Media.Imaging;

namespace kids_license.Core.Services;

/// <summary>
/// 카메라 연동. 처음엔 "촬영 1회 = 이미지 바이트 1개"만 있었는데(Mock 시절), 실제 USB
/// 웹캠을 붙이면서(FLOWLAB-138) 미리보기·열기/닫기 수명주기가 필요해져 넓혔다.
///
/// 설정 프로그램(FLOWLAB-175)을 만들며 kids_license 프로젝트에서 이 파일 그대로 옮겨왔다 —
/// 설정 프로그램의 카메라 탭도 똑같이 "장치 열고 미리보기 받기"가 필요해서, 다시 짜지 않고
/// 이미 검증된 구현을 키오스크·설정 프로그램 둘 다 그대로 쓴다.
/// </summary>
public interface ICameraService
{
    /// <summary>
    /// 카메라 장치를 열고 미리보기 프레임 수신을 시작한다. 이미 열려 있으면 아무 일도 하지
    /// 않는다. 실패해도 예외를 던지지 않는다 — 구현체가 내부에서 삼키고 이후
    /// <see cref="CapturePhotoAsync"/>가 대체 이미지를 돌려주는 식으로 처리한다(장치가 없거나
    /// 도중에 빠진 PC에서도 프로그램이 죽지 않아야 하므로).
    /// </summary>
    Task OpenAsync();

    /// <summary>지금 들어오는 영상에서 한 장을 정지시켜 돌려준다(화면용 + 원본 보관용, CapturedPhoto 참고).</summary>
    Task<CapturedPhoto> CapturePhotoAsync();

    /// <summary>카메라를 닫는다. 화면을 떠날 때(다음 화면이든 홈 버튼이든) 반드시 호출한다.</summary>
    Task CloseAsync();

    /// <summary>
    /// 미리보기 프레임이 새로 올 때마다 발생한다. 실제 카메라 구현체는 캡처 하드웨어가 돌리는
    /// 배경 스레드에서 이 이벤트를 울리므로, 구독자는 UI 요소에 직접 쓰기 전에 Dispatcher로
    /// 옮겨야 한다(WPF 데이터 바인딩은 UI 스레드에서만 안전).
    /// </summary>
    event EventHandler<BitmapSource>? FrameArrived;
}
