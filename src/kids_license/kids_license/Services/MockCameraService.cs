using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace kids_license.Services;

/// <summary>
/// 실제 카메라 대신 촬영 순번이 보이는 placeholder 이미지를 만들어 돌려주는 Mock.
/// PhotoSelect에서 사진 3장을 눈으로 구분할 수 있어야 해서 빈 배열 대신 실제 이미지를 생성한다
/// (실제 USB 웹캠 연동 시 이 클래스만 교체).
/// </summary>
public class MockCameraService : ICameraService
{
    private static readonly Color[] PlaceholderColors =
    {
        Color.FromRgb(0x9E, 0xC5, 0xFE),
        Color.FromRgb(0xFF, 0xC9, 0x9E),
        Color.FromRgb(0xB8, 0xE0, 0xB0),
    };

    private int _shotCount;

    public Task<byte[]> CapturePhotoAsync()
    {
        var index = _shotCount++;
        return Task.FromResult(CreatePlaceholder(index));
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
