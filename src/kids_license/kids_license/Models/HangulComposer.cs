using System.Text;

namespace kids_license.Models;

/// <summary>
/// 가상 키보드용 한글 자모 조합기. 화면 버튼으로 입력받기 때문에 Windows IME를 태울 수 없어
/// 초성·중성·종성 조합을 직접 처리한다(유니코드 완성형 공식: 0xAC00 + 초성*588 + 중성*28 + 종성).
/// 외부 라이브러리를 쓰지 않은 이유는 doc/개발계획/00_진행상황.md 참고.
/// </summary>
public class HangulComposer
{
    private const char SyllableBase = '\uAC00';

    private static readonly char[] Choseong =
        "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ".ToCharArray();

    private static readonly char[] Jungseong =
        "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ".ToCharArray();

    // 첫 칸은 "종성 없음"
    private static readonly char[] Jongseong =
        "\0ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ".ToCharArray();

    // 모음 두 개가 합쳐지는 경우(ㅗ+ㅏ=ㅘ 등)
    private static readonly Dictionary<(char, char), char> VowelCombinations = new()
    {
        [('ㅗ', 'ㅏ')] = 'ㅘ', [('ㅗ', 'ㅐ')] = 'ㅙ', [('ㅗ', 'ㅣ')] = 'ㅚ',
        [('ㅜ', 'ㅓ')] = 'ㅝ', [('ㅜ', 'ㅔ')] = 'ㅞ', [('ㅜ', 'ㅣ')] = 'ㅟ',
        [('ㅡ', 'ㅣ')] = 'ㅢ',
    };

    // 받침 두 개가 합쳐지는 경우(ㄱ+ㅅ=ㄳ 등)
    private static readonly Dictionary<(char, char), char> FinalCombinations = new()
    {
        [('ㄱ', 'ㅅ')] = 'ㄳ',
        [('ㄴ', 'ㅈ')] = 'ㄵ', [('ㄴ', 'ㅎ')] = 'ㄶ',
        [('ㄹ', 'ㄱ')] = 'ㄺ', [('ㄹ', 'ㅁ')] = 'ㄻ', [('ㄹ', 'ㅂ')] = 'ㄼ',
        [('ㄹ', 'ㅅ')] = 'ㄽ', [('ㄹ', 'ㅌ')] = 'ㄾ', [('ㄹ', 'ㅍ')] = 'ㄿ', [('ㄹ', 'ㅎ')] = 'ㅀ',
        [('ㅂ', 'ㅅ')] = 'ㅄ',
    };

    // 확정된 앞부분 + 지금 조합 중인 글자 하나로 나눠서 들고 있는다.
    private readonly StringBuilder _committed = new();
    private char _cho = '\0';
    private char _jung = '\0';
    private char _jong = '\0';

    public string Text => _committed.ToString() + ComposeCurrent();

    /// <summary>조합 중인 자모까지 포함한 전체 상태(FLOWLAB-137의 이름 글자 수 제한용).</summary>
    public readonly record struct State(string Committed, char Cho, char Jung, char Jong);

    /// <summary>
    /// 지금 상태를 떠 둔다. 이름 글자 수 제한은 "입력을 적용해 보고 한도를 넘으면 되돌리는"
    /// 방식으로 구현한다 — 어떤 입력이 새 글자를 시작시키는지(받침이 다음 글자 초성으로
    /// 넘어가는 경우 등)를 바깥에서 예측하려 들면 조합 규칙을 두 군데에 적게 되기 때문이다.
    /// </summary>
    public State Snapshot() => new(_committed.ToString(), _cho, _jung, _jong);

    public void Restore(State state)
    {
        _committed.Clear();
        _committed.Append(state.Committed);
        _cho = state.Cho;
        _jung = state.Jung;
        _jong = state.Jong;
    }

    public void Clear()
    {
        _committed.Clear();
        _cho = _jung = _jong = '\0';
    }

    /// <summary>이미 완성된 문자열에서 이어서 입력받는다(예: 다음 화면 갔다가 뒤로 돌아온 경우).
    /// 조합 중 상태는 복원하지 않으므로 백스페이스는 글자 단위로 지워진다.</summary>
    public void SetText(string text)
    {
        Clear();
        _committed.Append(text);
    }

    public void Append(char jamo)
    {
        if (IsVowel(jamo)) AppendVowel(jamo);
        else if (IsConsonant(jamo)) AppendConsonant(jamo);
        else AppendPlain(jamo);
    }

    /// <summary>영문·공백 등 조합 대상이 아닌 문자.</summary>
    public void AppendPlain(char c)
    {
        CommitCurrent();
        _committed.Append(c);
    }

    public void Backspace()
    {
        // 조합 중인 글자가 있으면 자모 하나만 되돌린다(한글 입력기의 일반적인 동작).
        if (_jong != '\0')
        {
            _jong = DecomposeFinal(_jong) is var (first, _) && first != '\0' ? first : '\0';
            return;
        }
        if (_jung != '\0')
        {
            _jung = DecomposeVowel(_jung) is var (first, _) && first != '\0' ? first : '\0';
            return;
        }
        if (_cho != '\0')
        {
            _cho = '\0';
            return;
        }
        if (_committed.Length > 0) _committed.Length--;
    }

    private void AppendConsonant(char consonant)
    {
        if (_cho == '\0')
        {
            // 조합 시작 — 초성 자리가 비어 있으면 초성으로.
            if (_jung == '\0') { _cho = consonant; return; }
            CommitCurrent();
            _cho = consonant;
            return;
        }

        if (_jung == '\0')
        {
            // 초성만 있는데 자음이 또 오면 앞 글자를 확정하고 새로 시작.
            CommitCurrent();
            _cho = consonant;
            return;
        }

        if (_jong == '\0')
        {
            if (Array.IndexOf(Jongseong, consonant) > 0) { _jong = consonant; return; }
            CommitCurrent();
            _cho = consonant;
            return;
        }

        if (FinalCombinations.TryGetValue((_jong, consonant), out var combined))
        {
            _jong = combined;
            return;
        }

        CommitCurrent();
        _cho = consonant;
    }

    private void AppendVowel(char vowel)
    {
        if (_jung != '\0' && _jong == '\0')
        {
            if (VowelCombinations.TryGetValue((_jung, vowel), out var combined))
            {
                _jung = combined;
                return;
            }
        }

        if (_jong != '\0')
        {
            // 받침이 뒤 글자의 초성으로 넘어간다(예: 간 + ㅏ -> 가나).
            var (stay, moved) = DecomposeFinal(_jong);
            _jong = stay;
            var movedCho = moved;
            CommitCurrent();
            _cho = movedCho;
            _jung = vowel;
            return;
        }

        if (_cho != '\0' && _jung == '\0')
        {
            _jung = vowel;
            return;
        }

        CommitCurrent();
        _jung = vowel;
    }

    private void CommitCurrent()
    {
        var composed = ComposeCurrent();
        if (composed.Length > 0) _committed.Append(composed);
        _cho = _jung = _jong = '\0';
    }

    private string ComposeCurrent()
    {
        if (_cho != '\0' && _jung != '\0')
        {
            var choIndex = Array.IndexOf(Choseong, _cho);
            var jungIndex = Array.IndexOf(Jungseong, _jung);
            var jongIndex = _jong == '\0' ? 0 : Array.IndexOf(Jongseong, _jong);
            if (choIndex >= 0 && jungIndex >= 0 && jongIndex >= 0)
            {
                var code = SyllableBase + (choIndex * 21 + jungIndex) * 28 + jongIndex;
                return ((char)code).ToString();
            }
        }
        if (_cho != '\0') return _cho.ToString();
        if (_jung != '\0') return _jung.ToString();
        return string.Empty;
    }

    private static (char Stay, char Moved) DecomposeFinal(char jong)
    {
        foreach (var pair in FinalCombinations)
        {
            if (pair.Value == jong) return (pair.Key.Item1, pair.Key.Item2);
        }
        return ('\0', jong);
    }

    private static (char First, char Second) DecomposeVowel(char jung)
    {
        foreach (var pair in VowelCombinations)
        {
            if (pair.Value == jung) return (pair.Key.Item1, pair.Key.Item2);
        }
        return ('\0', jung);
    }

    private static bool IsConsonant(char c) => Array.IndexOf(Choseong, c) >= 0 || Array.IndexOf(Jongseong, c) > 0;

    private static bool IsVowel(char c) => Array.IndexOf(Jungseong, c) >= 0;
}
