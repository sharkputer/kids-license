using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using kids_license.ViewModels;

namespace kids_license.Views;

public partial class PhotoShootView : UserControl
{
    public PhotoShootView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, System.Windows.DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is PhotoShootViewModel oldVm) oldVm.PropertyChanged -= OnViewModelPropertyChanged;
        if (e.NewValue is PhotoShootViewModel newVm) newVm.PropertyChanged += OnViewModelPropertyChanged;
    }

    // 카운트다운 숫자가 바뀔 때마다 짧게 페이드인 — Figma의 opacity 키프레임을 단순화해 근사.
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PhotoShootViewModel.CountdownValue)) return;

        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300));
        CountdownTextBlock.BeginAnimation(OpacityProperty, fadeIn);
    }
}
