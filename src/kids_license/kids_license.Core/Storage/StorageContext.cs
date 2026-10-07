using kids_license.Core.Settings;

namespace kids_license.Core.Storage;

/// <summary>
/// 지금 쓰는 KioskSettings를 전역에서 참조할 수 있게 들고 있는다. 로그·사진 저장·정리처럼
/// 서로 다른 여러 서비스(KioskLog, PhotoArchiveService, RetentionRunner, IssueNumberGenerator)가
/// 전부 같은 설정을 봐야 하는데, 그때마다 호출 경로 끝까지 KioskSettings를 인자로 넘기면
/// PhotoShootViewModel 같은 화면 ViewModel 생성자까지 전부 고쳐야 한다. 설정 변경은 어차피
/// "키오스크 재시작 시 적용"이 기존 원칙(FLOWLAB-175)이라 프로그램 시작 시 한 번 Configure하는
/// 정적 스냅샷으로 충분하다.
/// </summary>
public static class StorageContext
{
    private static KioskSettings _current = new();

    public static KioskSettings Current => _current;

    /// <summary>App.xaml.cs(키오스크)가 설정을 읽은 직후, 설정 프로그램이 저장한 직후 호출한다.</summary>
    public static void Configure(KioskSettings settings) => _current = settings;
}
