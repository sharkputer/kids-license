namespace kids_license.Services;

/// <summary>
/// 실제 카메라 대신 빈 이미지를 반환하는 Mock. 화면에 사진 프리뷰가 필요해지는 시점
/// (마일스톤 3~4)에 필요하면 더 그럴듯한 더미 이미지로 교체한다.
/// </summary>
public class MockCameraService : ICameraService
{
    public Task<byte[]> CapturePhotoAsync() => Task.FromResult(Array.Empty<byte>());
}
