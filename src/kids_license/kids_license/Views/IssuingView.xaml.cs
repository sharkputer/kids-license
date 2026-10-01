using System.Windows.Controls;
using System.Windows.Input;
using kids_license.ViewModels;

namespace kids_license.Views;

public partial class IssuingView : UserControl
{
    public IssuingView()
    {
        InitializeComponent();
    }

    private void UserControl_Loaded(object sender, System.Windows.RoutedEventArgs e) => Focus();

    private void UserControl_KeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not IssuingViewModel vm) return;

        if (e.Key == Key.Enter) vm.SimulatePrintSuccessCommand.Execute(null);
        else if (e.Key == Key.Escape) vm.SimulatePrintFailureCommand.Execute(null);
    }
}
