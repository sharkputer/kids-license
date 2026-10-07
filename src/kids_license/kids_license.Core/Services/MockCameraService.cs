using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace kids_license.Core.Services;

/// <summary>
/// 실제 카메라 대신 촬영 순번이 보이는 placeholder 이미지를 만들어 돌려주는 Mock.
/// PhotoSelect에서 사진 3장을 눈으로 구분할 수 있어야 해서 빈 배열 대신 실제 이미지를 생성한다.
///
/// 실제 카메라는 WebcamCameraService가 맡는다(FLOWLAB-138). 이 클래스는 지금도 두 군데서
/// 쓰인다 — (1) 카메라가 없는 개발 PC에서 직접 쓸 때, (2) WebcamCameraService가
/// 장치를 못 찾거나 오류가 나면 내부적으로 이 클래스에 위임(합성)할 때. 그래서 미리보기
/// 이벤트는 실제로 올리지 않아도 된다 — 어느 쪽이든 쓰는 곳에서 "미리보기 없음 = 카메라 자리에
/// 기존 placeholder 상자가 그대로 보임"으로 이미 처리돼 있다.
/// </summary>
public class MockCameraService : ICameraService
{
    // 인터페이스 요구사항이라 선언은 해야 하지만 이 Mock은 미리보기를 안 만들어서 절대
    // 올리지 않는다 — "이벤트를 한 번도 안 울린다"는 CS0067 경고를 여기서 설명하고 끈다.
#pragma warning disable CS0067
    public event EventHandler<BitmapSource>? FrameArrived;
#pragma warning restore CS0067

    public Task OpenAsync() => Task.CompletedTask;

    public Task CloseAsync() => Task.CompletedTask;


    private static readonly Color[] PlaceholderColors =
    {
        Color.FromRgb(0x9E, 0xC5, 0xFE),
        Color.FromRgb(0xFF, 0xC9, 0x9E),
        Color.FromRgb(0xB8, 0xE0, 0xB0),
    };

    private int _shotCount;

    public Task<CapturedPhoto> CapturePhotoAsync()
    {
        var index = _shotCount++;
        var bytes = CreatePlaceholder(index);
        // 실제 카메라 원본이 없으니 같은 placeholder를 "원본"으로도 돌려준다 — 보관 파이프라인이
        // 실제 장치 유무와 무관하게 항상 동작하게(호출부가 null 분기를 따로 만들 필요 없음).
        return Task.FromResult(new CapturedPhoto(bytes, ImageDecoding.DecodeFrozen(bytes)));
    }

    private static byte[] CreatePlaceholder(int index)
    {
        // 촬영 비율은 3:4(08_Figma원본분석.md §6-6)
        const int width = 300;
        const int height = 400;

        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var background = new SolidColorBrush(PlaceholderColors[index % PlaceholderColors.Length]);
            dc.DrawRectangle(background, null, new Rect(0, 0, width, height));

            var label = new FormattedText(
                $"{index + 1}",
                System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                160,
                Brushes.White,
                1.0);
            dc.DrawText(label, new Point((width - label.Width) / 2, (height - label.Height) / 2));
        }

        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}
