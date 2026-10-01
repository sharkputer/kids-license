using CommunityToolkit.Mvvm.ComponentModel;

namespace kids_license.Models;

/// <summary>
/// PhotoSelect 화면의 사진 칸 하나. 선택되면 Figma `img` 컴포넌트의 hover 변형대로
/// 242x323 -> 280x374로 커지기만 한다(테두리·그림자 없음, 08_Figma원본분석.md §6-15).
/// Figma에 확대 배치 예시가 없어 **칸 중심을 고정한 채 커지는 방식**으로 구현했다.
/// </summary>
public partial class PhotoSlot : ObservableObject
{
    public const double NormalWidth = 242;
    public const double NormalHeight = 323;
    public const double SelectedWidth = 280;
    public const double SelectedHeight = 374;

    public int Index { get; init; }
    public byte[] Image { get; init; } = Array.Empty<byte>();

    /// <summary>원래 칸(242x323)의 중심 좌표 — 확대해도 이 점은 그대로.</summary>
    public double CenterX { get; init; }
    public double CenterY { get; init; }

    [ObservableProperty]
    private bool isSelected;

    public double Width => IsSelected ? SelectedWidth : NormalWidth;
    public double Height => IsSelected ? SelectedHeight : NormalHeight;
    public double X => CenterX - Width / 2;
    public double Y => CenterY - Height / 2;

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
        OnPropertyChanged(nameof(X));
        OnPropertyChanged(nameof(Y));
    }
}
