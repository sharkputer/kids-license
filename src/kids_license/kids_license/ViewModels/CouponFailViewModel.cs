using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace kids_license.ViewModels;

// 버튼 클릭만 있는 화면이라 하드웨어 이벤트 구독이 없음 — IDisposable 불필요(CouponInsertViewModel과 비교).
public partial class CouponFailViewModel : ObservableObject
{
    private readonly Action _onGoHome;
    private readonly Action _onRetry;

    public CouponFailViewModel(Action onGoHome, Action onRetry)
    {
        _onGoHome = onGoHome;
        _onRetry = onRetry;
    }

    [RelayCommand]
    private void GoHome() => _onGoHome();

    [RelayCommand]
    private void Retry() => _onRetry();
}
