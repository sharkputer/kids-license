using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using kids_license_config.ViewModels;

namespace kids_license_config;

public partial class MainWindow : Window
{
    private ConfigViewModel ViewModel => (ConfigViewModel)DataContext;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = new ConfigViewModel();
    }

    // 카메라 탭이 선택된 동안만 장치를 열어 둔다(FLOWLAB-175 §4) — 처음 뜰 때 "카메라" 탭이
    // 기본 선택이라 Loaded에서도 한 번 맞춰 준다.
    private async void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.OriginalSource != Tabs) return; // 탭 안의 다른 컨트롤이 올리는 SelectionChanged까지 반응하지 않게

        if (Tabs.SelectedIndex == 0)
            await ViewModel.ActivateCameraPreviewAsync();
        else
            await ViewModel.DeactivateCameraPreviewAsync();

        // "데이터 보관" 탭(인덱스 2)을 열 때마다 드라이브 사용률·누적 크기 등을 다시 읽는다 —
        // 폴더 경로를 바꾼 뒤 다시 들어오면 최신 값을 보여줘야 하므로.
        if (Tabs.SelectedIndex == 2)
            ViewModel.RefreshStorageStatusCommand.Execute(null);
    }

    protected override async void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (Tabs.SelectedIndex == 0) await ViewModel.ActivateCameraPreviewAsync();
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (ViewModel.IsDirty)
        {
            var result = MessageBox.Show(
                "저장하지 않은 변경이 있습니다. 그래도 닫을까요?",
                "어린이 운전면허발급기 설정",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes)
            {
                e.Cancel = true;
                return;
            }
        }

        // Closing 핸들러는 async void라 await 도중에도 창이 먼저 닫힐 수 있어, 카메라 정리가
        // 끝날 때까지 한 번은 취소했다가(e.Cancel) 정리 후 코드로 다시 Close()한다.
        if (ViewModel.IsCameraActive)
        {
            e.Cancel = true;
            Closing -= Window_Closing;
            await ViewModel.DeactivateCameraPreviewAsync();
            Close();
        }
    }
}
