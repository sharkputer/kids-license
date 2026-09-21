namespace kids_license.Services;

/// <summary>
/// 카메라 연동. 촬영 비율/해상도/벤더가 전부 실사 미확정이라, 지금은
/// "촬영 1회 = 이미지 바이트 1개" 수준의 최소 계약으로 시작한다.
/// </summary>
public interface ICameraService
{
    Task<byte[]> CapturePhotoAsync();
}
