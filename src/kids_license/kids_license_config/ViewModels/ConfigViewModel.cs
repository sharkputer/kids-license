using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Core.Services;
using kids_license.Core.Settings;

namespace kids_license_config.ViewModels;

/// <summary>StatusMessage의 성격 — 색으로 "문제가 있었다"와 "정상/안내"를 구분하기 위함(core-b6 지적:
/// 경고인데 초록색이라 "잘 됐다"로 읽힘).</summary>
public enum StatusSeverity
{
    Info,
    Warning,
    Success,
}

/// <summary>
/// 설정 화면 전체(카메라 탭 + 화면 탭)의 상태. 저장 전까지는 전부 메모리 값만 바뀐다 —
/// SettingsStore.Save()를 실제로 부르는 시점은 SaveCommand/SaveAndRunCommand뿐이다.
/// </summary>
public partial class ConfigViewModel : ObservableObject
{
    /// <summary>콤보박스 맨 위에 두는 항목 — 저장 시 null(자동)로 바뀐다.</summary>
    public const string AutoDeviceLabel = "자동(적외선 제외 첫 장치)";

    private bool _isLoading;

    // 카메라 탭이 열려 있는 동안만 장치를 쥐고 있는다 — 탭을 떠나거나 창을 닫으면 Deactivate.
    private ICameraService? _camera;
    private bool _frameDispatchPending;

    /// <summary>지금 카메라를 쥐고 있는지 — MainWindow가 창 닫기 시 정리할 게 있는지 판단할 때 쓴다.</summary>
    public bool IsCameraActive => _camera != null;

    public ObservableCollection<string> CameraDeviceNames { get; } = new();

    [ObservableProperty]
    private string selectedCameraDeviceName = AutoDeviceLabel;

    [ObservableProperty]
    private bool mirrorPreview;

    [ObservableProperty]
    private bool mirrorCapturedPhoto;

    [ObservableProperty]
    private BitmapSource? previewFrame;

    /// <summary>미리보기 탭의 거울 반영 — 키오스크 쪽과 똑같이 FlowDirection으로(ScaleTransform 버그, PhotoShootViewModel 참고).</summary>
    public FlowDirection PreviewFlowDirection => MirrorPreview ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    [ObservableProperty]
    private string completeScreenSecondsText = "3";

    [ObservableProperty]
    private string? completeScreenSecondsError;

    [ObservableProperty]
    private bool isWindowedMode = true;

    [ObservableProperty]
    private bool isFullscreenMode;

    [ObservableProperty]
    private bool isDirty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusMessageBrush))]
    private StatusSeverity statusMessageSeverity = StatusSeverity.Info;

    [ObservableProperty]
    private string? statusMessage;

    private int _completeScreenSeconds = 3;

    /// <summary>XAML에서 StatusMessage의 글자색으로 바인딩한다 — Warning(주황·빨강 계열)과
    /// Success(초록)를 색으로도 구분해야 "문제가 있다"는 게 한눈에 보인다.</summary>
    public Brush StatusMessageBrush => StatusMessageSeverity switch
    {
        StatusSeverity.Warning => new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28)),
        StatusSeverity.Success => new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32)),
        _ => new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)),
    };

    public ConfigViewModel()
    {
        LoadFromDisk();
        RefreshDevices();
    }

    private void SetStatus(string message, StatusSeverity severity)
    {
        StatusMessageSeverity = severity;
        StatusMessage = message;
    }

    // -------------------------------------------------------------- 불러오기

    private void LoadFromDisk()
    {
        _isLoading = true;
        try
        {
            var settings = SettingsStore.Load(out var warnings, out var settingsFileExisted);
            foreach (var w in warnings) Debug.WriteLine($"[Settings] {w}");

            SelectedCameraDeviceName = settings.Camera.DeviceName ?? AutoDeviceLabel;
            MirrorPreview = settings.Camera.MirrorPreview;
            MirrorCapturedPhoto = settings.Camera.MirrorCapturedPhoto;
            CompleteScreenSecondsText = settings.Screen.CompleteScreenSeconds.ToString();
            _completeScreenSeconds = settings.Screen.CompleteScreenSeconds;
            IsWindowedMode = settings.Screen.Mode == ScreenMode.Windowed;
            IsFullscreenMode = settings.Screen.Mode == ScreenMode.Fullscreen;

            // 파일이 없는 것(첫 실행)은 정상 상황이라 경고로 세지 않는다 — 실제 문제(파일이
            // 깨짐, 값이 범위 밖)가 있을 때만 주황·빨강으로, 어떤 항목이 왜 바뀌었는지
            // 화면에 바로 적는다("로그 참고" 대신 — 설치하는 사람은 로그 위치를 모른다).
            if (warnings.Count > 0)
                SetStatus($"설정 파일에 문제가 있어 아래 항목을 기본값으로 불러왔습니다.\n- {string.Join("\n- ", warnings)}", StatusSeverity.Warning);
            else if (!settingsFileExisted)
                SetStatus("저장된 설정이 없어 기본값으로 시작합니다.", StatusSeverity.Info);
        }
        finally
        {
            _isLoading = false;
            IsDirty = false;
        }
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        // 저장 전까지는 화면 값만 바뀐다(요구사항) — SettingsStore.Save를 안 부른다.
        _isLoading = true;
        try
        {
            var defaults = new KioskSettings();
            SelectedCameraDeviceName = AutoDeviceLabel;
            MirrorPreview = defaults.Camera.MirrorPreview;
            MirrorCapturedPhoto = defaults.Camera.MirrorCapturedPhoto;
            CompleteScreenSecondsText = defaults.Screen.CompleteScreenSeconds.ToString();
            _completeScreenSeconds = defaults.Screen.CompleteScreenSeconds;
            CompleteScreenSecondsError = null;
            IsWindowedMode = defaults.Screen.Mode == ScreenMode.Windowed;
            IsFullscreenMode = defaults.Screen.Mode == ScreenMode.Fullscreen;
            SetStatus("기본값으로 되돌렸습니다. 저장을 눌러야 실제로 적용됩니다.", StatusSeverity.Info);
        }
        finally
        {
            _isLoading = false;
        }

        IsDirty = true;
        RestartCameraPreviewIfActive();
    }

    // -------------------------------------------------------------- 저장

    private bool IsValid => CompleteScreenSecondsError == null;

    [RelayCommand(CanExecute = nameof(IsValid))]
    private void Save()
    {
        SettingsStore.Save(BuildSettings());
        IsDirty = false;
        SetStatus($"저장했습니다 ({SettingsStore.SettingsPath}).", StatusSeverity.Success);
    }

    [RelayCommand(CanExecute = nameof(IsValid))]
    private async Task SaveAndRun()
    {
        SettingsStore.Save(BuildSettings());
        IsDirty = false;

        await DeactivateCameraPreviewAsync();

        try
        {
            var exeDir = AppContext.BaseDirectory;
            var kioskExe = Path.Combine(exeDir, "kids_license.exe");
            Process.Start(new ProcessStartInfo(kioskExe) { WorkingDirectory = exeDir });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ConfigViewModel] 키오스크 실행 실패 - {ex}");
            SetStatus($"저장은 됐지만 키오스크 실행에 실패했습니다: {ex.Message}", StatusSeverity.Warning);
            return;
        }

        Application.Current.Shutdown();
    }

    private KioskSettings BuildSettings() => new()
    {
        Camera = new CameraSettings
        {
            DeviceName = SelectedCameraDeviceName == AutoDeviceLabel ? null : SelectedCameraDeviceName,
            MirrorPreview = MirrorPreview,
            MirrorCapturedPhoto = MirrorCapturedPhoto,
        },
        Screen = new ScreenSettings
        {
            CompleteScreenSeconds = _completeScreenSeconds,
            Mode = IsFullscreenMode ? ScreenMode.Fullscreen : ScreenMode.Windowed,
        },
    };

    // -------------------------------------------------------------- 속성 변경 -> dirty 표시 + 유효성 검사

    partial void OnSelectedCameraDeviceNameChanged(string value)
    {
        if (_isLoading) return;
        IsDirty = true;
        RestartCameraPreviewIfActive();
    }

    partial void OnMirrorPreviewChanged(bool value)
    {
        OnPropertyChanged(nameof(PreviewFlowDirection));
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnMirrorCapturedPhotoChanged(bool value)
    {
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnCompleteScreenSecondsTextChanged(string value)
    {
        if (int.TryParse(value, out var seconds))
        {
            var error = SettingsValidator.ValidateCompleteScreenSeconds(seconds);
            CompleteScreenSecondsError = error;
            if (error == null) _completeScreenSeconds = seconds;
        }
        else
        {
            CompleteScreenSecondsError = "숫자를 입력하세요";
        }

        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnIsWindowedModeChanged(bool value)
    {
        if (_isLoading) return;
        if (value) IsFullscreenMode = false;
        IsDirty = true;
    }

    partial void OnIsFullscreenModeChanged(bool value)
    {
        if (_isLoading) return;
        if (value) IsWindowedMode = false;
        IsDirty = true;
    }

    // -------------------------------------------------------------- 카메라 탭 미리보기

    [RelayCommand]
    private void RefreshDevices()
    {
        var current = SelectedCameraDeviceName;
        var names = CameraDeviceCatalog.ListDeviceNames();

        CameraDeviceNames.Clear();
        CameraDeviceNames.Add(AutoDeviceLabel);
        foreach (var n in names) CameraDeviceNames.Add(n);

        // 고르고 있던 장치가 목록에서 사라졌으면(뽑힘 등) 자동으로 되돌린다.
        SelectedCameraDeviceName = CameraDeviceNames.Contains(current) ? current : AutoDeviceLabel;

        RestartCameraPreviewIfActive();
    }

    /// <summary>카메라 탭이 선택됐을 때 MainWindow 코드비하인드가 부른다.</summary>
    public async Task ActivateCameraPreviewAsync()
    {
        await DeactivateCameraPreviewAsync();

        var deviceName = SelectedCameraDeviceName == AutoDeviceLabel ? null : SelectedCameraDeviceName;
        var camera = new WebcamCameraService(deviceName);
        camera.FrameArrived += OnFrameArrived;
        _camera = camera;
        await camera.OpenAsync();
    }

    /// <summary>카메라 탭을 벗어나거나(다른 탭 선택) 창을 닫을 때 MainWindow 코드비하인드가 부른다.</summary>
    public async Task DeactivateCameraPreviewAsync()
    {
        if (_camera == null) return;
        _camera.FrameArrived -= OnFrameArrived;
        var camera = _camera;
        _camera = null;
        PreviewFrame = null;
        await camera.CloseAsync();
    }

    private void RestartCameraPreviewIfActive()
    {
        // 지금 미리보기 중일 때(=카메라 탭이 열려 있을 때)만 장치를 바꿔 다시 연다.
        if (_camera == null) return;
        _ = ActivateCameraPreviewAsync();
    }

    private void OnFrameArrived(object? sender, BitmapSource frame)
    {
        if (_frameDispatchPending) return;
        _frameDispatchPending = true;

        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            PreviewFrame = frame;
            _frameDispatchPending = false;
        });
    }
}
