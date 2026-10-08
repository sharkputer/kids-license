using System.Windows;
using System.Windows.Input;
using kids_license.Core.Settings;
using kids_license.ViewModels;

namespace kids_license
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow(KioskSettings settings)
        {
            InitializeComponent();
            DataContext = new MainViewModel(settings);
            ApplyScreenMode(settings.Screen.Mode);
        }

        // 무입력 타임아웃을 다시 세는 단 하나의 입구(FLOWLAB-137). 터널링(Preview) 이벤트라
        // 자식 컨트롤이 Handled로 소비해 버리는 입력(버튼 클릭 등)도 창이 먼저 받는다 —
        // 그래서 화면·컨트롤마다 따로 입력 감지를 붙일 필요가 없다. 마우스·터치·키보드 셋 다
        // RoutedEventArgs를 상속해 핸들러 하나로 받는다.
        private void Window_PreviewUserInput(object sender, RoutedEventArgs e)
        {
            if (DataContext is MainViewModel viewModel) viewModel.NotifyUserInput();
        }

        // 설치용(전체화면)과 개발용(창) 두 모드 — FLOWLAB-175 §3.
        // XAML의 기본값(Height=1080 Width=1920, 가운데 정렬)이 곧 Windowed라 그쪽은 손댈 게
        // 없고, Fullscreen일 때만 아래를 덮어쓴다.
        private void ApplyScreenMode(ScreenMode mode)
        {
            if (mode != ScreenMode.Fullscreen) return;

            WindowState = WindowState.Maximized;
            Topmost = true;
            Cursor = Cursors.None;
        }
    }
}
