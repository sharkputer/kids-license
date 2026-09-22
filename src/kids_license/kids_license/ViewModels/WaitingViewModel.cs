using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace kids_license.ViewModels;

public partial class WaitingViewModel : ObservableObject
{
    private readonly Action _onStart;

    public WaitingViewModel(Action onStart)
    {
        _onStart = onStart;
    }

    [RelayCommand]
    private void Start() => _onStart();
}
