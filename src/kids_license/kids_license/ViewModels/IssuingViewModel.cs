using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Models;
using kids_license.Services;

namespace kids_license.ViewModels;

/// <summary>
/// 화면 진입과 동시에 인쇄를 시작하고, 결과에 따라 Complete 또는 PrintError로 넘어간다
/// (Figma 주석 "인쇄 완료 시 자동전환"). 버튼·오버레이는 없고 배경 GIF만 보여준다.
/// </summary>
public partial class IssuingViewModel : ObservableObject
{
    private readonly ICardPrinterService _printer;

    public IssuingViewModel(ICardPrinterService printer, IssueSession session, Action onPrinted, Action onFailed)
    {
        _printer = printer;
        _ = PrintAsync(session, onPrinted, onFailed);
    }

    private async Task PrintAsync(IssueSession session, Action onPrinted, Action onFailed)
    {
        var printed = await _printer.PrintCardAsync(session.SelectedPhoto ?? Array.Empty<byte>(), session.Name);
        if (printed) onPrinted();
        else onFailed();
    }

    // 실제 프린터 연동 전까지 키보드(Enter/Esc)로 인쇄 성공·실패를 흉내낸다.
    // 실제 SDK 구현체로 교체되면 자연스럽게 아무 동작도 안 한다(CouponInsert와 같은 패턴).
    [RelayCommand]
    private void SimulatePrintSuccess()
    {
        if (_printer is MockCardPrinterService mock) mock.SimulatePrintSuccess();
    }

    [RelayCommand]
    private void SimulatePrintFailure()
    {
        if (_printer is MockCardPrinterService mock) mock.SimulatePrintFailure();
    }
}
