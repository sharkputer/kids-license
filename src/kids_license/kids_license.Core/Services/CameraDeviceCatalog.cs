using System.Diagnostics;
using FlashCap;

namespace kids_license.Core.Services;

/// <summary>
/// 연결된 카메라 이름·해상도 목록만 조회한다 — 설정 프로그램의 카메라 선택 콤보박스용.
/// WebcamCameraService.OpenAsync도 장치를 찾을 때 똑같은 필터(해상도 지원 0개인 장치 제외)를
/// 쓰지만, 그쪽은 "찾아서 연다"가 목적이고 이쪽은 "목록만 보여준다"가 목적이라 분리했다.
/// </summary>
public static class CameraDeviceCatalog
{
    public static IReadOnlyList<string> ListDeviceNames()
    {
        try
        {
            return new CaptureDevices().EnumerateDescriptors()
                .Where(d => d.Characteristics.Length > 0)
                .Select(d => d.Name)
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CameraDeviceCatalog] 장치 목록 조회 실패 - {ex}");
            return Array.Empty<string>();
        }
    }

    /// <summary>
    /// 그 장치가 지원하는 해상도를 "1920x1080" 꼴로, 큰 것부터 돌려준다(FLOWLAB-137).
    /// deviceName이 null이면 자동 선택 때와 같은 기준으로 고른 장치를 본다.
    /// 설정에 저장되는 문자열과 WebcamCameraService가 비교하는 문자열이 같아야 하므로
    /// 형식을 만드는 곳을 여기 하나로 둔다(FormatResolution).
    /// </summary>
    public static IReadOnlyList<string> ListResolutions(string? deviceName)
    {
        try
        {
            var descriptors = new CaptureDevices().EnumerateDescriptors()
                .Where(d => d.Characteristics.Length > 0)
                .ToList();

            var descriptor = deviceName != null
                ? descriptors.FirstOrDefault(d => d.Name == deviceName)
                : descriptors.FirstOrDefault();

            if (descriptor == null) return Array.Empty<string>();

            return descriptor.Characteristics
                .Where(c => c.PixelFormat != PixelFormats.Unknown)
                .OrderByDescending(c => (long)c.Width * c.Height)
                .Select(FormatResolution)
                .Distinct()
                .ToList();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CameraDeviceCatalog] 해상도 목록 조회 실패 - {ex}");
            return Array.Empty<string>();
        }
    }

    internal static string FormatResolution(VideoCharacteristics characteristics) =>
        $"{characteristics.Width}x{characteristics.Height}";
}
