using System.IO;
using System.Windows.Media.Imaging;

namespace kids_license.Core.Services;

/// <summary>WebcamCameraService와 MockCameraService가 똑같이 쓰는 "바이트 -> 동결된 BitmapSource" 변환.</summary>
internal static class ImageDecoding
{
    /// <summary>
    /// 배경 스레드에서 디코딩해도, 다른 스레드(UI 또는 저장 작업 스레드)에서 바로 쓸 수 있게
    /// 반드시 Freeze한다.
    /// </summary>
    public static BitmapSource DecodeFrozen(byte[] bytes)
    {
        var bitmap = new BitmapImage();
        using var stream = new MemoryStream(bytes);
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
