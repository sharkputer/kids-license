using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Models;

namespace kids_license.ViewModels;

/// <summary>
/// 두 개의 독립적인 상태축을 가진 화면(05_Figma기준_통합개발계획.md §1-2):
///   축 A — 키보드 언어(IsEnglishKeyboard), 축 B — CTA 활성화(IsNameEntered).
/// Shift는 세 번째 축이지만 키 라벨에만 영향을 주고 화면 전환과는 무관하다.
/// </summary>
public partial class NameInputViewModel : ObservableObject
{
    // 키보드 레이아웃 실측값(08_Figma원본분석.md §6-14): 키 144x74, 시작점 간격 156
    private const double KeyWidth = 144;
    private const double KeyHeight = 74;
    private const double KeyPitch = 156;

    private readonly HangulComposer _composer = new();
    private readonly IssueSession _session;
    private readonly int _maxNameLength;
    private readonly Action _onComplete;
    private readonly Action _onGoHome;

    [ObservableProperty]
    private string enteredName = string.Empty;

    [ObservableProperty]
    private bool isEnglishKeyboard;

    [ObservableProperty]
    private bool isShiftActive;

    public bool IsNameEntered => EnteredName.Length > 0;

    public ObservableCollection<KeyboardKey> Keys { get; } = new();

    public NameInputViewModel(IssueSession session, int maxNameLength, Action onComplete, Action onGoHome)
    {
        _session = session;
        _maxNameLength = maxNameLength;
        _onComplete = onComplete;
        _onGoHome = onGoHome;
        // PhotoSelect에서 뒤로가기로 돌아온 경우 이전 입력을 이어받는다
        // (이름을 고치러 돌아온 것일 텐데 처음부터 다시 치게 하면 안 되므로).
        if (session.Name.Length > 0)
        {
            _composer.SetText(session.Name);
            enteredName = session.Name;
        }

        BuildKeyboard();
        RefreshKeyLabels();
    }

    private void BuildKeyboard()
    {
        // 1행 y=502, 첫 키 x=186, 10키
        AddRow(y: 502, startX: 186,
            korean: "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔ",
            koreanShift: "ㅃㅉㄸㄲㅆ   ㅒㅖ",
            english: "qwertyuiop");

        // 2행 y=596, 첫 키 x=264, 9키
        AddRow(y: 596, startX: 264,
            korean: "ㅁㄴㅇㄹㅎㅗㅓㅏㅣ",
            koreanShift: "         ",
            english: "asdfghjkl");

        // 3행 y=690: Shift(70폭) + 7키(x=383부터) + 지우기(x=1475)
        Keys.Add(new KeyboardKey
        {
            X = 301, Y = 690, Width = 70, Height = KeyHeight,
            KeyType = KeyboardKeyType.Shift,
        });
        AddRow(y: 690, startX: 383,
            korean: "ㅋㅌㅊㅍㅠㅜㅡ",
            koreanShift: "       ",
            english: "zxcvbnm");
        Keys.Add(new KeyboardKey
        {
            X = 1475, Y = 690, Width = KeyWidth, Height = KeyHeight,
            KeyType = KeyboardKeyType.Backspace,
        });
    }

    private void AddRow(double y, double startX, string korean, string koreanShift, string english)
    {
        for (var i = 0; i < korean.Length; i++)
        {
            var shiftChar = i < koreanShift.Length ? koreanShift[i] : ' ';
            Keys.Add(new KeyboardKey
            {
                X = startX + i * KeyPitch,
                Y = y,
                Width = KeyWidth,
                Height = KeyHeight,
                KeyType = KeyboardKeyType.Normal,
                KoreanLabel = korean[i].ToString(),
                KoreanShiftLabel = shiftChar == ' ' ? string.Empty : shiftChar.ToString(),
                EnglishLabel = english[i].ToString(),
            });
        }
    }

    private void RefreshKeyLabels()
    {
        foreach (var key in Keys) key.UpdateLabel(IsEnglishKeyboard, IsShiftActive);
    }

    partial void OnIsEnglishKeyboardChanged(bool value) => RefreshKeyLabels();

    partial void OnIsShiftActiveChanged(bool value) => RefreshKeyLabels();

    partial void OnEnteredNameChanged(string value) => OnPropertyChanged(nameof(IsNameEntered));

    [RelayCommand]
    private void PressKey(KeyboardKey? key)
    {
        if (key is null) return;

        switch (key.KeyType)
        {
            case KeyboardKeyType.Shift:
                IsShiftActive = !IsShiftActive;
                return;

            case KeyboardKeyType.Backspace:
                _composer.Backspace();
                break;

            default:
                if (key.Label.Length == 0) return;

                // 글자 수 제한(설정 항목, 기본 12자)은 "일단 넣어 보고 넘치면 되돌리기"로 건다
                // — 조합 중인 한글은 자모를 더해도 글자 수가 늘지 않으므로, 한도에 닿은 뒤에도
                // "홍길ㄷ"을 "홍길동"으로 완성하는 것은 그대로 허용되고 새 글자만 막힌다.
                var before = _composer.Snapshot();
                if (IsEnglishKeyboard) _composer.AppendPlain(key.Label[0]);
                else _composer.Append(key.Label[0]);

                if (_composer.Text.Length > _maxNameLength)
                {
                    _composer.Restore(before);
                    return;
                }

                // 한 글자 입력하면 시프트는 풀린다(물리 키보드와 같은 동작).
                if (IsShiftActive) IsShiftActive = false;
                break;
        }

        EnteredName = _composer.Text;
    }

    [RelayCommand]
    private void SwitchToKorean() => IsEnglishKeyboard = false;

    [RelayCommand]
    private void SwitchToEnglish() => IsEnglishKeyboard = true;

    [RelayCommand]
    private void Complete()
    {
        if (!IsNameEntered) return;
        _session.Name = EnteredName;
        _onComplete();
    }

    [RelayCommand]
    private void GoHome() => _onGoHome();
}
