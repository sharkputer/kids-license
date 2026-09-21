using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using kids_license.ViewModels;

namespace kids_license
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainViewModel();
        }

        // GIF PoC 검증용 임시 로그 — GIF가 클릭 이벤트를 가로채지 않는지 확인하는 목적.
        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine($"[GIF PoC] START 버튼 클릭됨 (시각: {DateTime.Now:HH:mm:ss.fff})");
        }
    }
}