using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Core.Logging;
using kids_license.Core.Settings;
using kids_license.Models;

namespace kids_license.ViewModels;

/// <summary>
/// 촬영한 사진 3장 중 하나를 고르면 카드 미리보기에 즉시 반영된다.
/// 사진·이름은 IssueSession을 통해 앞 화면들에서 넘어온다.
///
/// 제한 시간(FLOWLAB-192): 운영 쪽에서 "사진 고르다 오래 머물러 줄이 밀린다"고 해서 화면에
/// 들어온 순간부터 정해진 시간(기본 20초)을 센다. **사진을 눌러도 다시 세지 않는다** —
/// 누를 때마다 늘어나면 계속 머물 수 있어 줄을 줄인다는 목적이 없어진다. 뒤로가기로 이름
/// 입력에 갔다 돌아오면 화면을 새로 만들므로 자연히 처음부터 다시 센다.
/// </summary>
public partial class PhotoSelectViewModel : ObservableObject, IDisposable
{
    // 사진 칸 좌표(08_Figma원본분석.md §6-15): [121,401] / [403,401] / [685,401], 242x323
    private static readonly double[] SlotLeft = { 121, 403, 685 };
    private const double SlotTop = 401;

    private readonly IssueSession _session;
    private readonly Action _onSelected;
    private readonly Action _onGoBack;
    private readonly Action _onGoHome;
    private readonly Action _onTimedOut;
    private readonly ScreenSettings _screen;

    public ObservableCollection<PhotoSlot> Photos { get; } = new();

    /// <summary>
    /// 제한 시간 표시. 설정에서 제한 시간을 꺼 두면 null이고, 화면에서도 안 보인다
    /// (그 경우 이 화면도 다른 화면처럼 무입력 시간 규칙만 적용된다).
    /// </summary>
    public PhotoSelectCountdownViewModel? Countdown { get; }

    public bool HasTimeLimit => Countdown != null;

    public string Name => _session.Name;

    /// <summary>카드 "발급일" 칸에 들어가는 값. 형식은 IssueSession.DateFormat에서 한 번에 바꾼다.</summary>
    public string IssuedDateText => _session.IssuedDateText;

    [ObservableProperty]
    private byte[]? selectedPhoto;

    public bool IsPhotoSelected => SelectedPhoto is not null;

    public PhotoSelectViewModel(IssueSession session, ScreenSettings screen,
        Action onSelected, Action onGoBack, Action onGoHome, Action onTimedOut)
    {
        _session = session;
        _screen = screen;
        _onSelected = onSelected;
        _onGoBack = onGoBack;
        _onGoHome = onGoHome;
        _onTimedOut = onTimedOut;

        if (screen.PhotoSelectTimeoutEnabled)
        {
            Countdown = new PhotoSelectCountdownViewModel(
                screen.PhotoSelectTimeoutSeconds, screen.PhotoSelectTimeoutAction, OnTimeLimitElapsed);
        }

        for (var i = 0; i < _session.Photos.Count && i < SlotLeft.Length; i++)
        {
            Photos.Add(new PhotoSlot
            {
                Index = i,
                Image = _session.Photos[i],
                CenterX = SlotLeft[i] + PhotoSlot.NormalWidth / 2,
                CenterY = SlotTop + PhotoSlot.NormalHeight / 2,
            });
        }
    }

    partial void OnSelectedPhotoChanged(byte[]? value) => OnPropertyChanged(nameof(IsPhotoSelected));

    [RelayCommand]
    private void SelectPhoto(PhotoSlot? slot)
    {
        if (slot is null) return;

        foreach (var photo in Photos) photo.IsSelected = photo.Index == slot.Index;

        _session.SelectedPhotoIndex = slot.Index;
        SelectedPhoto = slot.Image;
    }

    [RelayCommand]
    private void Confirm()
    {
        if (!IsPhotoSelected) return;
        _onSelected();
    }

    [RelayCommand]
    private void GoBack() => _onGoBack();

    [RelayCommand]
    private void GoHome() => _onGoHome();

    /// <summary>
    /// 제한 시간이 다 됐다. 기본 동작은 "고른 사진(없으면 첫 번째)으로 선택하기를 누른 것"
    /// — 쿠폰을 이미 쓰고 사진도 찍은 뒤라 시작 화면으로 돌려보내면 손님이 다 잃기 때문이다.
    /// 운영 쪽에서 그걸 원하지 않으면 설정에서 "시작 화면으로 돌아가기"를 고를 수 있다.
    /// </summary>
    private void OnTimeLimitElapsed()
    {
        var seconds = _screen.PhotoSelectTimeoutSeconds;

        if (_screen.PhotoSelectTimeoutAction == PhotoSelectTimeoutAction.GoHome)
        {
            KioskLog.Info($"사진 선택 제한 시간({seconds}초)이 다 돼 시작 화면으로 돌아감", _session.IssueNumber);
            _onTimedOut();
            return;
        }

        if (IsPhotoSelected)
        {
            KioskLog.Info($"사진 선택 제한 시간({seconds}초)이 다 돼 고른 {_session.SelectedPhotoIndex + 1}번 사진으로 자동 진행",
                _session.IssueNumber);
        }
        else if (Photos.Count > 0)
        {
            SelectPhoto(Photos[0]);
            KioskLog.Info($"사진 선택 제한 시간({seconds}초)이 다 됐지만 고른 사진이 없어 1번 사진으로 자동 진행",
                _session.IssueNumber);
        }
        else
        {
            // 촬영이 한 장도 안 된 경우(카메라 고장 등) — 넘길 사진이 없으니 시작 화면으로.
            KioskLog.Warn($"사진 선택 제한 시간({seconds}초)이 다 됐는데 사진이 한 장도 없어 시작 화면으로 돌아감",
                _session.IssueNumber);
            _onTimedOut();
            return;
        }

        _onSelected();
    }

    public void Dispose() => Countdown?.Dispose();
}
