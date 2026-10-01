namespace kids_license.Models;

/// <summary>
/// 발급 1회분(Waiting에서 시작해 Complete로 끝나는 한 사이클) 동안 화면들이 공유하는 데이터.
/// 지금까지는 화면끼리 콜백만 주고받아서 PhotoCapture가 찍은 사진·NameInput이 받은 이름이
/// 다음 화면으로 넘어갈 방법이 없었다. MainViewModel이 이 객체 하나를 들고 각 화면 ViewModel
/// 생성자에 넘겨주는 방식 — 싱글톤/정적 상태나 메신저를 쓰지 않은 이유는 00_진행상황.md 참고.
/// </summary>
public class IssueSession
{
    public List<byte[]> Photos { get; } = new();

    public string Name { get; set; } = string.Empty;

    /// <summary>PhotoSelect에서 고른 사진. -1이면 아직 안 고름.</summary>
    public int SelectedPhotoIndex { get; set; } = -1;

    public byte[]? SelectedPhoto =>
        SelectedPhotoIndex >= 0 && SelectedPhotoIndex < Photos.Count ? Photos[SelectedPhotoIndex] : null;

    /// <summary>대기 화면으로 돌아갈 때(세션 종료) 호출 — 다음 관람객에게 이전 데이터가 남지 않게.</summary>
    public void Reset()
    {
        Photos.Clear();
        Name = string.Empty;
        SelectedPhotoIndex = -1;
    }
}
