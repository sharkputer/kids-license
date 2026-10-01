using CommunityToolkit.Mvvm.ComponentModel;

namespace kids_license.Models;

public enum KeyboardKeyType
{
    Normal,
    Shift,
    Backspace,
}

/// <summary>
/// 가상 키보드의 키 하나. 위치는 화면(1920x1080) 좌상단 기준 절대좌표
/// (doc/분석정리/08_Figma원본분석.md §6-14).
/// </summary>
public partial class KeyboardKey : ObservableObject
{
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public KeyboardKeyType KeyType { get; init; }

    /// <summary>한글 기본/시프트, 영문 기본/시프트 — 상태에 따라 Label로 반영된다.</summary>
    public string KoreanLabel { get; init; } = string.Empty;
    public string KoreanShiftLabel { get; init; } = string.Empty;
    public string EnglishLabel { get; init; } = string.Empty;

    [ObservableProperty]
    private string label = string.Empty;

    public void UpdateLabel(bool isEnglish, bool isShift)
    {
        if (KeyType != KeyboardKeyType.Normal) return;

        Label = isEnglish
            ? (isShift ? EnglishLabel.ToUpperInvariant() : EnglishLabel)
            : (isShift && KoreanShiftLabel.Length > 0 ? KoreanShiftLabel : KoreanLabel);
    }
}
