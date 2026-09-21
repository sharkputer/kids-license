using System.IO;

namespace kids_license.Services;

/// <summary>
/// 실제 프린터 대신 받은 이미지를 임시 폴더에 파일로 저장해 "인쇄됨"을 흉내내는 Mock.
/// </summary>
public class MockCardPrinterService : ICardPrinterService
{
    private static readonly string OutputDir = Path.Combine(Path.GetTempPath(), "kids_license_mock_print");

    public async Task<bool> PrintCardAsync(byte[] photo, string name)
    {
        Directory.CreateDirectory(OutputDir);
        var fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{name}.jpg";
        await File.WriteAllBytesAsync(Path.Combine(OutputDir, fileName), photo);
        await Task.Delay(500);
        return true;
    }
}
