using System.IO;

namespace kids_license.Services;

/// <summary>
/// 실제 프린터 대신 인쇄 결과물을 파일로 저장하고, 성공/실패는 테스트 키 입력을 기다리는 Mock.
///
/// 자동 성공 타이머를 두지 않은 이유: 자동으로 성공시키면 PrintError 화면을 띄울 방법이 없어진다
/// (실패를 만들 수 없음). 타이머+키 오버라이드 조합도 "실패를 테스트하려면 N초 안에 눌러야 하는"
/// 레이스를 만든다. 쿠폰인식기 Mock에서 이미 "하드웨어 이벤트를 키로 흉내낸다"는 패턴을 썼으므로
/// 같은 방식으로 맞춘다.
/// </summary>
public class MockCardPrinterService : ICardPrinterService
{
    private static readonly string OutputDir = Path.Combine(Path.GetTempPath(), "kids_license_mock_print");

    private TaskCompletionSource<bool>? _pendingPrint;

    public async Task<bool> PrintCardAsync(byte[] photo, string name)
    {
        // 인쇄로 넘어간 결과물은 실제로 파일로 남겨 눈으로 확인할 수 있게 한다.
        Directory.CreateDirectory(OutputDir);
        var fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{name}.png";
        await File.WriteAllBytesAsync(Path.Combine(OutputDir, fileName), photo);

        _pendingPrint = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return await _pendingPrint.Task;
    }

    public void SimulatePrintSuccess() => _pendingPrint?.TrySetResult(true);

    public void SimulatePrintFailure() => _pendingPrint?.TrySetResult(false);
}
