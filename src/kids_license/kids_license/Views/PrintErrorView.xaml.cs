using System.Windows.Controls;
using System.Windows.Input;
using kids_license.ViewModels;

namespace kids_license.Views;

public partial class PrintErrorView : UserControl
{
    public PrintErrorView()
    {
        InitializeComponent();
    }

    private void UserControl_Loaded(object sender, System.Windows.RoutedEventArgs e) => Focus();

    // ⚠️ 임시: 복귀 수단이 정해지기 전까지만 쓰는 테스트용 키.
    private void UserControl_KeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is PrintErrorViewModel vm && e.Key == Key.Enter)
        {
            vm.TempReturnHomeCommand.Execute(null);
        }
    }
}
