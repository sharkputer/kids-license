namespace kids_license.Services;

/// <summary>
/// 카드 프린터 연동. 임의 래스터 인쇄(A안) 지원 여부가 실사 대기 중이라, 지금은
/// "완성된 이미지 1장 + 이름"만 받아 인쇄하는 최소 계약으로 시작한다.
/// </summary>
public interface ICardPrinterService
{
    Task<bool> PrintCardAsync(byte[] photo, string name);
}
