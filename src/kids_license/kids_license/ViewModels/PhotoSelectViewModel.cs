using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Models;

namespace kids_license.ViewModels;

/// <summary>
/// 촬영한 사진 3장 중 하나를 고르면 카드 미리보기에 즉시 반영된다.
/// 사진·이름은 IssueSession을 통해 앞 화면들에서 넘어온다.
/// </summary>
public partial class PhotoSelectViewModel : ObservableObject
{
    // 사진 칸 좌표(08_Figma원본분석.md §6-15): [121,401] / [403,401] / [685,401], 242x323
    private static readonly double[] SlotLeft = { 121, 403, 685 };
    private const double SlotTop = 401;

    private readonly IssueSession _session;
    private readonly Action _onSelected;
    private readonly Action _onGoBack;
    private readonly Action _onGoHome;

    public ObservableCollection<PhotoSlot> Photos { get; } = new();

    public string Name => _session.Name;

    /// <summary>카드 "발급일" 칸에 들어가는 값. 형식은 IssueSession.DateFormat에서 한 번에 바꾼다.</summary>
    public string IssuedDateText => _session.IssuedDateText;

    [ObservableProperty]
    private byte[]? selectedPhoto;

    public bool IsPhotoSelected => SelectedPhoto is not null;

    public PhotoSelectViewModel(IssueSession session, Action onSelected, Action onGoBack, Action onGoHome)
    {
        _session = session;
        _onSelected = onSelected;
        _onGoBack = onGoBack;
        _onGoHome = onGoHome;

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
}
