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
