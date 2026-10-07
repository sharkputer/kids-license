namespace kids_license.Services;

/// <summary>
/// 실제 프린터 대신 성공/실패를 테스트 키 입력으로 기다리는 Mock.
///
/// 인쇄로 넘어간 사진을 파일로 남기던 %TEMP%\kids_license_mock_print는 FLOWLAB-179(실행
/// 로그·촬영 원본 보관)로 대체돼 없앴다 — 이제 촬영 원본 자체가 PhotoArchiveService로
/// 정식 저장되고, 어떤 사진이 인쇄로 넘어갔는지는 발급 요약 줄(IssueRecorder)에 남는다.
///
/// 자동 성공 타이머를 두지 않은 이유: 자동으로 성공시키면 PrintError 화면을 띄울 방법이 없어진다
/// (실패를 만들 수 없음). 타이머+키 오버라이드 조합도 "실패를 테스트하려면 N초 안에 눌러야 하는"
/// 레이스를 만든다. 쿠폰인식기 Mock에서 이미 "하드웨어 이벤트를 키로 흉내낸다"는 패턴을 썼으므로
/// 같은 방식으로 맞춘다.
/// </summary>
public class MockCardPrinterService : ICardPrinterService
{
    private TaskCompletionSource<bool>? _pendingPrint;

    public Task<bool> PrintCardAsync(byte[] photo, string name)
    {
        _pendingPrint = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        return _pendingPrint.Task;
    }

    public void SimulatePrintSuccess() => _pendingPrint?.TrySetResult(true);

    public void SimulatePrintFailure() => _pendingPrint?.TrySetResult(false);
}
