namespace kids_license.Core.Settings;

public class CameraSettings
{
    /// <summary>null이면 "자동"(적외선으로 보이는 장치를 뺀 첫 카메라) — WebcamCameraService 참고.</summary>
    public string? DeviceName { get; set; }

    /// <summary>
    /// 쓸 해상도("1920x1080" 꼴). null이면 "자동" — 그 장치가 지원하는 것 중 가장 큰 해상도를
    /// 쓴다. 저장된 해상도를 지금 꽂힌 카메라가 지원하지 않으면 자동으로 대체하고 로그에
    /// 경고를 남긴다(WebcamCameraService.OpenAsync).
    /// </summary>
    public string? Resolution { get; set; }

    /// <summary>촬영 화면의 실시간 미리보기만 좌우 반전할지. 저장되는 사진은 별개(아래).</summary>
    public bool MirrorPreview { get; set; } = true;

    /// <summary>면허증에 들어가는 실제 저장 사진까지 좌우 반전할지.</summary>
    public bool MirrorCapturedPhoto { get; set; } = false;
}
