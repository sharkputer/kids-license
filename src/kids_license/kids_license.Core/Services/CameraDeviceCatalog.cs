using System.Diagnostics;
using FlashCap;

namespace kids_license.Core.Services;

/// <summary>
/// 연결된 카메라 이름 목록만 조회한다 — 설정 프로그램의 카메라 선택 콤보박스용.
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
}
