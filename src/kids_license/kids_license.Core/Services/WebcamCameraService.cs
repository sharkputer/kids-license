using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Media.Imaging;
using FlashCap;
using kids_license.Core.Logging;

namespace kids_license.Core.Services;

/// <summary>
/// 실제 USB 웹캠 연동(FLOWLAB-138). FlashCap(Apache-2.0, https://github.com/kekyo/FlashCap)을
/// 썼다 — 라이브러리 비교는 kids_license.csproj의 PackageReference 주석에, 자세한 이유는
/// 아래.
///
///   - Windows.Media.Capture(WinRT 내장): 추가 다운로드가 없다는 장점은 있지만, WPF는
///     UWP 전용 컨트롤(CaptureElement)을 쓸 수 없어 MediaFrameReader로 프레임을 직접 받아
///     SoftwareBitmap -> WriteableBitmap 변환까지 손으로 짜야 하고, TargetFramework를
///     Windows SDK 버전까지 못박아야 한다(지금 net10.0-windows를 건드리면 이미 검증해 둔
///     self-contained/MSI 배포 구성이 전부 다시 검증 대상이 된다).
///   - OpenCvSharp4: 안정적이지만 OpenCvSharp4.runtime.win이 OpenCV 네이티브 DLL을 통째로
///     들고 와 이미 180MB대인 self-contained 배포에 더 얹는 게 부담 — 카메라 프레임만
///     받으면 되는 우리 용도엔 과하다.
///   - FlashCap: 순수 C#/P-Invoke라 네이티브 DLL이 없고(배포 용량 거의 안 늘어남), 상업적
///     사용 자유로운 Apache-2.0, net10.0을 명시적으로 내는 패키지가 있고(1.12.0,
///     2026-08-24 배포 — 최근까지 유지보수 중), 장치별 지원 해상도 목록을 그대로 내려줘서
///     "그 장치가 지원하는 가장 좋은 해상도 고르기" 요구사항과 API가 정확히 맞는다.
///
/// 키오스크에서는 열기/닫기를 PhotoCaptureViewModel이 맡는다(준비 단계 진입 시 열고, 그
/// 화면을 뜨면 무조건 닫음). 설정 프로그램에서는 카메라 탭 ViewModel이 똑같은 패턴으로
/// 맡는다 — 이 서비스는 "열렸을 때 뭘 하는지"만 안다.
/// </summary>
public class WebcamCameraService : ICameraService
{
    // 카드 사진 비율(3:4 세로). kids_license 프로젝트의 Models/PhotoSlot.cs
    // (NormalWidth=242, NormalHeight=323 — 사진 선택 화면 칸 크기, Figma 실측)와 반드시
    // 같은 비율이어야 한다. 여기 숫자로 다시 적어둔 이유: 이 프로젝트(Core)는 설정
    // 프로그램도 참조하는 공용 라이브러리라 키오스크 프로젝트를 거꾸로 참조할 수 없다
    // (순환 참조가 됨) — PhotoSlot은 화면 레이아웃용이라 Core로 옮기기도 어색해서, 비율
    // 숫자만 중복해서 들고 있는 쪽을 택했다. PhotoSlot 크기가 바뀌면 여기도 같이 바꿀 것.
    private const double TargetAspectRatio = 242.0 / 323.0;

    private readonly string? _preferredDeviceName;
    private readonly string? _preferredResolution;
    private readonly bool _mirrorCapturedPhoto;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);

    // 장치가 없거나 오류가 나면 이 Mock에 그대로 위임한다 — "사진은 Mock처럼 대체 그림"을
    // 직접 다시 그리지 않고 이미 있는 placeholder 생성 코드를 재사용(core-b6 지시).
    private readonly MockCameraService _fallback = new();

    private CaptureDevice? _device;
    private volatile bool _unavailable;

    private readonly object _latestFrameLock = new();
    private byte[]? _latestFrameBytes;

    public event EventHandler<BitmapSource>? FrameArrived;

    /// <param name="preferredDeviceName">
    /// 설정 파일의 카메라 항목(FLOWLAB-175, kids_license.Core.Settings.CameraSettings.DeviceName).
    /// null이면 적외선(Windows Hello류)으로 보이는 장치를 뺀 첫 번째 카메라를 쓴다.
    /// </param>
    /// <param name="mirrorCapturedPhoto">
    /// 저장되는 사진까지 좌우 반전할지. 미리보기 거울 모드와는 별개 설정이다
    /// (09_결정필요사항.md §4-8 당시엔 "화면은 거울, 인쇄는 반전 없이"가 기본값이었는데,
    /// FLOWLAB-175에서 둘 다 설정 항목으로 분리했다 — 기본값은 그 결정을 그대로 따라
    /// false). 미리보기 거울은 이 서비스가 아니라 View 쪽(FlowDirection)이 담당한다 —
    /// PhotoShootViewModel.MirrorPreview 주석 참고.
    /// </param>
    /// <param name="preferredResolution">
    /// 설정 파일의 카메라 해상도("1920x1080" 꼴, FLOWLAB-137). null이면 그 장치가 지원하는
    /// 가장 큰 해상도를 쓴다. 지금 꽂힌 카메라가 그 해상도를 지원하지 않으면 자동으로
    /// 가장 큰 해상도로 대체하고 경고를 로그에 남긴다.
    /// </param>
    public WebcamCameraService(string? preferredDeviceName = null, bool mirrorCapturedPhoto = false, string? preferredResolution = null)
    {
        _preferredDeviceName = preferredDeviceName;
        _mirrorCapturedPhoto = mirrorCapturedPhoto;
        _preferredResolution = preferredResolution;
    }

    public async Task OpenAsync()
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (_device != null) return; // 이미 열려 있음

            var descriptors = new CaptureDevices().EnumerateDescriptors()
                .Where(d => d.Characteristics.Length > 0)
                .ToList();

            var descriptor =
                (_preferredDeviceName != null
                    ? descriptors.FirstOrDefault(d => d.Name == _preferredDeviceName)
                    : null)
                ?? descriptors.FirstOrDefault(d => !LooksLikeInfraredCamera(d.Name))
                ?? descriptors.FirstOrDefault();

            if (descriptor == null)
            {
                _unavailable = true;
                Debug.WriteLine("[WebcamCameraService] 연결된 카메라를 찾지 못함 — Mock 대체 이미지로 전환");
                return;
            }

            // 쓸 수 있는 해상도를 큰 것부터 정렬해 둔다. 설정에 해상도가 지정돼 있으면 그걸
            // 고르고(FLOWLAB-137), 없거나 지금 장치가 지원하지 않으면 가장 큰 것으로 간다
            // (core-b6 지시: 지정이 없으면 장치가 지원하는 최선을 쓴다).
            var available = descriptor.Characteristics
                .Where(c => c.PixelFormat != PixelFormats.Unknown)
                .OrderByDescending(c => (long)c.Width * c.Height)
                .ThenByDescending(c => c.FramesPerSecond)
                .ToList();

            var characteristics = available.FirstOrDefault();

            if (_preferredResolution != null)
            {
                var matched = available.FirstOrDefault(
                    c => CameraDeviceCatalog.FormatResolution(c) == _preferredResolution);

                if (matched != null)
                {
                    characteristics = matched;
                }
                else if (characteristics != null)
                {
                    KioskLog.Warn($"카메라 '{descriptor.Name}'이(가) 설정된 해상도({_preferredResolution})를 지원하지 않아 " +
                                  $"{CameraDeviceCatalog.FormatResolution(characteristics)}로 대체합니다.");
                }
            }

            if (characteristics == null)
            {
                _unavailable = true;
                Debug.WriteLine($"[WebcamCameraService] '{descriptor.Name}'에 쓸 수 있는 해상도가 없음 — Mock 대체 이미지로 전환");
                return;
            }

            Debug.WriteLine($"[WebcamCameraService] 장치 '{descriptor.Name}' 해상도 {characteristics}로 연다");

            var device = await descriptor.OpenAsync(characteristics, OnFrameArrived);
            await device.StartAsync();

            _device = device;
            _unavailable = false;
        }
        catch (Exception ex)
        {
            // 카메라가 없거나, 다른 프로그램이 점유 중이거나, 드라이버 오류 등 — 전부 여기로
            // 모인다. 전용 오류 화면은 아직 디자인이 없어(09_결정필요사항.md §3-2) 지금은
            // 미리보기 자리에 기존 "카메라 준비중" 상자가 그대로 보이게 두고, 사진은 Mock
            // placeholder로 대신하며 로그만 남긴다 — **임시 처리**.
            Debug.WriteLine($"[WebcamCameraService] 카메라 열기 실패(임시: Mock으로 대체) - {ex}");
            _unavailable = true;
            _device = null;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task<CapturedPhoto> CapturePhotoAsync()
    {
        byte[]? snapshot;
        lock (_latestFrameLock) snapshot = _latestFrameBytes;

        if (_unavailable || _device == null || snapshot == null)
        {
            if (!_unavailable) // 장치는 열렸는데 첫 프레임이 아직 안 왔을 때(정상적으론 거의 안 생김)
                Debug.WriteLine("[WebcamCameraService] 아직 받은 프레임이 없어 Mock 대체 이미지로 대신함");
            return await _fallback.CapturePhotoAsync();
        }

        try
        {
            // 같은 스냅샷에서 화면용(잘리고 거울 반전 끝남)과 원본 보관용(전체 화면, 거울
            // 반전 없음, FLOWLAB-179)을 함께 만든다 — CapturedPhoto 문서 참고.
            var rawFrame = ImageDecoding.DecodeFrozen(snapshot);
            var displayPng = CropToPortraitPng(rawFrame, _mirrorCapturedPhoto);
            return new CapturedPhoto(displayPng, rawFrame);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[WebcamCameraService] 촬영 프레임 처리 실패(임시: Mock으로 대체) - {ex}");
            return await _fallback.CapturePhotoAsync();
        }
    }

    public async Task CloseAsync()
    {
        await _lifecycleLock.WaitAsync();
        try
        {
            if (_device is { } device)
            {
                try
                {
                    await device.StopAsync();
                    await device.DisposeAsync();
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[WebcamCameraService] 카메라 닫기 중 오류(무시하고 진행) - {ex}");
                }
            }

            _device = null;
            lock (_latestFrameLock) _latestFrameBytes = null;
            // 다음에 열 때는 다시 꽂혀 있을 수 있으니 매번 새로 찾는다(뽑혔다 꽂힌 경우 복구).
            _unavailable = false;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    // FlashCap이 캡처 하드웨어용 배경 스레드에서 프레임마다 호출한다 — 여기서 예외가 그대로
    // 새어 나가면(처리되지 않은 예외는 WPF의 Dispatcher 예외 처리기를 거치지 않고) 프로세스가
    // 죽으므로 반드시 안에서 삼킨다.
    private void OnFrameArrived(PixelBufferScope bufferScope)
    {
        try
        {
            // ExtractImage()는 내부 버퍼를 재사용할 수 있어(다음 프레임이 오면 내용이 바뀜)
            // CapturePhotoAsync가 나중에 읽을 수 있게 들고 있으려면 반드시 CopyImage()
            // (항상 복사)를 써야 한다.
            var bytes = bufferScope.Buffer.CopyImage();
            lock (_latestFrameLock) _latestFrameBytes = bytes;

            FrameArrived?.Invoke(this, ImageDecoding.DecodeFrozen(bytes));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[WebcamCameraService] 프레임 처리 실패(이 프레임만 버림) - {ex}");
        }
        finally
        {
            bufferScope.ReleaseNow();
        }
    }

    // DirectShow/Media Foundation 장치 이름으로 적외선(Windows Hello 얼굴인식류) 카메라를
    // 걸러내는 추정치다 — API에 "이건 적외선 센서다"라는 표준 플래그가 없어 이름으로
    // 짐작하는 수밖에 없다. "Circle" 같은 단어에 "ir"이 우연히 들어가는 오탐을 피하려고
    // \bIR\b(단어 경계)로만 매칭한다.
    private static bool LooksLikeInfraredCamera(string name) =>
        Regex.IsMatch(name, @"\bIR\b", RegexOptions.IgnoreCase) ||
        name.Contains("Infrared", StringComparison.OrdinalIgnoreCase) ||
        name.Contains("Hello", StringComparison.OrdinalIgnoreCase);

    private static byte[] CropToPortraitPng(BitmapSource source, bool mirror)
    {
        int srcW = source.PixelWidth, srcH = source.PixelHeight;
        int cropW, cropH;
        if (srcW / (double)srcH > TargetAspectRatio)
        {
            cropH = srcH;
            cropW = (int)Math.Round(srcH * TargetAspectRatio);
        }
        else
        {
            cropW = srcW;
            cropH = (int)Math.Round(srcW / TargetAspectRatio);
        }

        var x = (srcW - cropW) / 2;
        var y = (srcH - cropH) / 2;
        BitmapSource cropped = new CroppedBitmap(source, new Int32Rect(x, y, cropW, cropH));

        // 저장 사진 반전은 미리보기와 다른 코드 경로다 — 미리보기 거울은 Image.FlowDirection으로
        // 화면에서만 뒤집고(실제 카메라로 검증한 이유는 PhotoShootViewModel 주석 참고),
        // 여기는 완전히 디코딩·크롭된 비트맵을 TransformedBitmap으로 직접 뒤집는다. Stretch
        // 계산이 끼어들 여지가 없는 단순 픽셀 변환이라 그 버그가 재현될 길이 없다.
        if (mirror)
        {
            // System.Windows.Media를 통째로 using하면 FlashCap.PixelFormats와 이름이
            // 겹치는 System.Windows.Media.PixelFormats 때문에 위 PixelFormats.Unknown이
            // 모호해진다 — 여기서만 전체 이름으로 쓴다.
            cropped = new TransformedBitmap(cropped, new System.Windows.Media.ScaleTransform(-1, 1));
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(cropped));
        using var output = new MemoryStream();
        encoder.Save(output);
        return output.ToArray();
    }
}
