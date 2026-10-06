namespace kids_license.Core.Settings;

public class CameraSettings
{
    /// <summary>null이면 "자동"(적외선으로 보이는 장치를 뺀 첫 카메라) — WebcamCameraService 참고.</summary>
    public string? DeviceName { get; set; }

    /// <summary>촬영 화면의 실시간 미리보기만 좌우 반전할지. 저장되는 사진은 별개(아래).</summary>
    public bool MirrorPreview { get; set; } = true;

    /// <summary>면허증에 들어가는 실제 저장 사진까지 좌우 반전할지.</summary>
    public bool MirrorCapturedPhoto { get; set; } = false;
}
