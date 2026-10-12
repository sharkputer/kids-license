using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using kids_license.Core.Logging;
using kids_license.Core.Services;
using kids_license.Core.Settings;
using kids_license.Core.Storage;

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

    /// <summary>해상도 콤보박스 맨 위 항목 — 저장 시 null(자동)로 바뀐다.</summary>
    public const string AutoResolutionLabel = "자동(가장 큰 해상도)";

    public ObservableCollection<string> CameraResolutions { get; } = new();

    [ObservableProperty]
    private string selectedCameraResolution = AutoResolutionLabel;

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

    [ObservableProperty]
    private string idleTimeoutBeforeCouponText = new ScreenSettings().IdleTimeoutBeforeCouponSeconds.ToString();

    [ObservableProperty]
    private string? idleTimeoutBeforeCouponError;

    [ObservableProperty]
    private string idleTimeoutAfterCouponText = new ScreenSettings().IdleTimeoutAfterCouponSeconds.ToString();

    [ObservableProperty]
    private string? idleTimeoutAfterCouponError;

    [ObservableProperty]
    private bool confirmBeforeGoHome = true;

    [ObservableProperty]
    private string maxNameLengthText = new ScreenSettings().MaxNameLength.ToString();

    [ObservableProperty]
    private string? maxNameLengthError;

    [ObservableProperty]
    private string issuedDateFormatText = ScreenSettings.DefaultIssuedDateFormat;

    [ObservableProperty]
    private string? issuedDateFormatError;

    [ObservableProperty]
    private string issuedDatePreview = string.Empty;

    /// <summary>촬영 카운트다운(FLOWLAB-192). 숫자가 배경 그림에 그려져 있어 3 또는 5뿐이다.</summary>
    [ObservableProperty]
    private bool photoCountdownFrom3 = true;

    [ObservableProperty]
    private bool photoCountdownFrom5;

    [ObservableProperty]
    private bool photoSelectTimeoutEnabled = new ScreenSettings().PhotoSelectTimeoutEnabled;

    [ObservableProperty]
    private string photoSelectTimeoutText = new ScreenSettings().PhotoSelectTimeoutSeconds.ToString();

    [ObservableProperty]
    private string? photoSelectTimeoutError;

    [ObservableProperty]
    private bool photoSelectTimeoutAutoAdvance = true;

    [ObservableProperty]
    private bool photoSelectTimeoutGoHome;

    [ObservableProperty]
    private string jpegQualityText = new PhotoStorageSettings().JpegQuality.ToString();

    [ObservableProperty]
    private string? jpegQualityError;

    /// <summary>자주 쓰는 발급일 형식 — 편집 가능한 콤보박스의 목록으로 쓴다.</summary>
    public string[] IssuedDateFormatPresets { get; } =
    {
        "yyyy.MM.dd",
        "yyyy-MM-dd",
        "yyyy'년' M'월' d'일'",
        "dd MMM yyyy",
    };

    private int _completeScreenSeconds = 3;
    private int _idleTimeoutBeforeCoupon = new ScreenSettings().IdleTimeoutBeforeCouponSeconds;
    private int _idleTimeoutAfterCoupon = new ScreenSettings().IdleTimeoutAfterCouponSeconds;
    private int _maxNameLength = new ScreenSettings().MaxNameLength;
    private int _photoSelectTimeout = new ScreenSettings().PhotoSelectTimeoutSeconds;
    private int _jpegQuality = new PhotoStorageSettings().JpegQuality;

    // -------------------------------------------------------------- 데이터 보관 탭(FLOWLAB-179)

    public string[] DateFolderFormatPresets => DateFolderFormatter.CommonPresets;

    [ObservableProperty]
    private string logBaseFolder = LogSettings.DefaultBaseFolder;

    [ObservableProperty]
    private string logDateFolderFormatText = new LogSettings().DateFolderFormat;

    [ObservableProperty]
    private string? logDateFolderFormatError;

    [ObservableProperty]
    private string logDateFolderPreview = string.Empty;

    [ObservableProperty]
    private string logFolderWritableText = string.Empty;

    [ObservableProperty]
    private string photoBaseFolder = PhotoStorageSettings.DefaultBaseFolder;

    [ObservableProperty]
    private string photoDateFolderFormatText = new PhotoStorageSettings().DateFolderFormat;

    [ObservableProperty]
    private string? photoDateFolderFormatError;

    [ObservableProperty]
    private string photoDateFolderPreview = string.Empty;

    [ObservableProperty]
    private string photoFolderWritableText = string.Empty;

    [ObservableProperty]
    private bool isPhotoFormatBmp = true;

    [ObservableProperty]
    private bool isPhotoFormatPng;

    [ObservableProperty]
    private bool isPhotoFormatJpeg;

    [ObservableProperty]
    private string photoFormatSizeText = string.Empty;

    [ObservableProperty]
    private string retentionThresholdPercentText = new RetentionSettings().ThresholdPercent.ToString();

    [ObservableProperty]
    private string? retentionThresholdPercentError;

    [ObservableProperty]
    private string retentionCleanupUnitDaysText = new RetentionSettings().CleanupUnitDays.ToString();

    [ObservableProperty]
    private string? retentionCleanupUnitDaysError;

    [ObservableProperty]
    private string storageStatusText = string.Empty;

    [ObservableProperty]
    private string lastCleanupResultText = "아직 정리한 적 없음";

    private string _logDateFolderFormatNormalized = new LogSettings().DateFolderFormat;
    private string _photoDateFolderFormatNormalized = new PhotoStorageSettings().DateFolderFormat;
    private int _retentionThresholdPercent = new RetentionSettings().ThresholdPercent;
    private int _retentionCleanupUnitDays = new RetentionSettings().CleanupUnitDays;
    private bool _hasMeasuredPhotoFormatSize;

    /// <summary>디스크에 마지막으로 저장(또는 로드)된 설정 — Save()가 이것과 새 값을 비교해
    /// "무엇을 무엇에서 무엇으로" 바꿨는지 로그에 남긴다(14_로그와_데이터보관.md §3).</summary>
    private KioskSettings _loadedSettings = new();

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
            _loadedSettings = settings;

            SelectedCameraDeviceName = settings.Camera.DeviceName ?? AutoDeviceLabel;
            SelectedCameraResolution = settings.Camera.Resolution ?? AutoResolutionLabel;
            MirrorPreview = settings.Camera.MirrorPreview;
            MirrorCapturedPhoto = settings.Camera.MirrorCapturedPhoto;
            CompleteScreenSecondsText = settings.Screen.CompleteScreenSeconds.ToString();
            _completeScreenSeconds = settings.Screen.CompleteScreenSeconds;
            IdleTimeoutBeforeCouponText = settings.Screen.IdleTimeoutBeforeCouponSeconds.ToString();
            _idleTimeoutBeforeCoupon = settings.Screen.IdleTimeoutBeforeCouponSeconds;
            IdleTimeoutAfterCouponText = settings.Screen.IdleTimeoutAfterCouponSeconds.ToString();
            _idleTimeoutAfterCoupon = settings.Screen.IdleTimeoutAfterCouponSeconds;
            ConfirmBeforeGoHome = settings.Screen.ConfirmBeforeGoHome;
            MaxNameLengthText = settings.Screen.MaxNameLength.ToString();
            _maxNameLength = settings.Screen.MaxNameLength;
            IssuedDateFormatText = settings.Screen.IssuedDateFormat;
            PhotoCountdownFrom3 = settings.Screen.PhotoCountdownStart != 5;
            PhotoCountdownFrom5 = settings.Screen.PhotoCountdownStart == 5;
            PhotoSelectTimeoutEnabled = settings.Screen.PhotoSelectTimeoutEnabled;
            PhotoSelectTimeoutText = settings.Screen.PhotoSelectTimeoutSeconds.ToString();
            _photoSelectTimeout = settings.Screen.PhotoSelectTimeoutSeconds;
            PhotoSelectTimeoutAutoAdvance = settings.Screen.PhotoSelectTimeoutAction == PhotoSelectTimeoutAction.AutoAdvance;
            PhotoSelectTimeoutGoHome = settings.Screen.PhotoSelectTimeoutAction == PhotoSelectTimeoutAction.GoHome;
            JpegQualityText = settings.PhotoStorage.JpegQuality.ToString();
            _jpegQuality = settings.PhotoStorage.JpegQuality;
            IsWindowedMode = settings.Screen.Mode == ScreenMode.Windowed;
            IsFullscreenMode = settings.Screen.Mode == ScreenMode.Fullscreen;

            LogBaseFolder = settings.Log.BaseFolder;
            LogDateFolderFormatText = settings.Log.DateFolderFormat;
            _logDateFolderFormatNormalized = settings.Log.DateFolderFormat;
            PhotoBaseFolder = settings.PhotoStorage.BaseFolder;
            PhotoDateFolderFormatText = settings.PhotoStorage.DateFolderFormat;
            _photoDateFolderFormatNormalized = settings.PhotoStorage.DateFolderFormat;
            IsPhotoFormatBmp = settings.PhotoStorage.Format == PhotoImageFormat.Bmp;
            IsPhotoFormatPng = settings.PhotoStorage.Format == PhotoImageFormat.Png;
            IsPhotoFormatJpeg = settings.PhotoStorage.Format == PhotoImageFormat.Jpeg;
            RetentionThresholdPercentText = settings.Retention.ThresholdPercent.ToString();
            _retentionThresholdPercent = settings.Retention.ThresholdPercent;
            RetentionCleanupUnitDaysText = settings.Retention.CleanupUnitDays.ToString();
            _retentionCleanupUnitDays = settings.Retention.CleanupUnitDays;
            RefreshLogFolderStatus();
            RefreshPhotoFolderStatus();
            UpdatePhotoFormatSizeText();
            RefreshIssuedDatePreview();

            // 로그·사진 저장 위치를 KioskLog/PhotoArchiveService가 보게 한다 — "설정 프로그램에서
            // 바뀐 값" 로그(OnXxxChanged 각 핸들러)도 이 설정 기준으로 남는다.
            StorageContext.Configure(settings);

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
            SelectedCameraResolution = AutoResolutionLabel;
            MirrorPreview = defaults.Camera.MirrorPreview;
            MirrorCapturedPhoto = defaults.Camera.MirrorCapturedPhoto;
            CompleteScreenSecondsText = defaults.Screen.CompleteScreenSeconds.ToString();
            _completeScreenSeconds = defaults.Screen.CompleteScreenSeconds;
            IdleTimeoutBeforeCouponText = defaults.Screen.IdleTimeoutBeforeCouponSeconds.ToString();
            _idleTimeoutBeforeCoupon = defaults.Screen.IdleTimeoutBeforeCouponSeconds;
            IdleTimeoutBeforeCouponError = null;
            IdleTimeoutAfterCouponText = defaults.Screen.IdleTimeoutAfterCouponSeconds.ToString();
            _idleTimeoutAfterCoupon = defaults.Screen.IdleTimeoutAfterCouponSeconds;
            IdleTimeoutAfterCouponError = null;
            ConfirmBeforeGoHome = defaults.Screen.ConfirmBeforeGoHome;
            MaxNameLengthText = defaults.Screen.MaxNameLength.ToString();
            _maxNameLength = defaults.Screen.MaxNameLength;
            MaxNameLengthError = null;
            IssuedDateFormatText = defaults.Screen.IssuedDateFormat;
            IssuedDateFormatError = null;
            PhotoCountdownFrom3 = defaults.Screen.PhotoCountdownStart != 5;
            PhotoCountdownFrom5 = defaults.Screen.PhotoCountdownStart == 5;
            PhotoSelectTimeoutEnabled = defaults.Screen.PhotoSelectTimeoutEnabled;
            PhotoSelectTimeoutText = defaults.Screen.PhotoSelectTimeoutSeconds.ToString();
            _photoSelectTimeout = defaults.Screen.PhotoSelectTimeoutSeconds;
            PhotoSelectTimeoutError = null;
            PhotoSelectTimeoutAutoAdvance = defaults.Screen.PhotoSelectTimeoutAction == PhotoSelectTimeoutAction.AutoAdvance;
            PhotoSelectTimeoutGoHome = defaults.Screen.PhotoSelectTimeoutAction == PhotoSelectTimeoutAction.GoHome;
            JpegQualityText = defaults.PhotoStorage.JpegQuality.ToString();
            _jpegQuality = defaults.PhotoStorage.JpegQuality;
            JpegQualityError = null;
            CompleteScreenSecondsError = null;
            IsWindowedMode = defaults.Screen.Mode == ScreenMode.Windowed;
            IsFullscreenMode = defaults.Screen.Mode == ScreenMode.Fullscreen;

            LogBaseFolder = defaults.Log.BaseFolder;
            LogDateFolderFormatText = defaults.Log.DateFolderFormat;
            _logDateFolderFormatNormalized = defaults.Log.DateFolderFormat;
            LogDateFolderFormatError = null;
            PhotoBaseFolder = defaults.PhotoStorage.BaseFolder;
            PhotoDateFolderFormatText = defaults.PhotoStorage.DateFolderFormat;
            _photoDateFolderFormatNormalized = defaults.PhotoStorage.DateFolderFormat;
            PhotoDateFolderFormatError = null;
            IsPhotoFormatBmp = defaults.PhotoStorage.Format == PhotoImageFormat.Bmp;
            IsPhotoFormatPng = defaults.PhotoStorage.Format == PhotoImageFormat.Png;
            IsPhotoFormatJpeg = defaults.PhotoStorage.Format == PhotoImageFormat.Jpeg;
            RetentionThresholdPercentText = defaults.Retention.ThresholdPercent.ToString();
            _retentionThresholdPercent = defaults.Retention.ThresholdPercent;
            RetentionThresholdPercentError = null;
            RetentionCleanupUnitDaysText = defaults.Retention.CleanupUnitDays.ToString();
            _retentionCleanupUnitDays = defaults.Retention.CleanupUnitDays;
            RetentionCleanupUnitDaysError = null;
            RefreshLogFolderStatus();
            RefreshPhotoFolderStatus();
            UpdatePhotoFormatSizeText();
            RefreshIssuedDatePreview();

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

    private bool IsValid =>
        CompleteScreenSecondsError == null &&
        IdleTimeoutBeforeCouponError == null &&
        IdleTimeoutAfterCouponError == null &&
        MaxNameLengthError == null &&
        IssuedDateFormatError == null &&
        PhotoSelectTimeoutError == null &&
        JpegQualityError == null &&
        LogDateFolderFormatError == null &&
        PhotoDateFolderFormatError == null &&
        RetentionThresholdPercentError == null &&
        RetentionCleanupUnitDaysError == null;

    [RelayCommand(CanExecute = nameof(IsValid))]
    private void Save()
    {
        if (!ConfirmIfOverRetentionLimit()) return;

        var settings = BuildSettings();
        SettingsStore.Save(settings);
        StorageContext.Configure(settings);
        LogSettingsChanges(_loadedSettings, settings);
        _loadedSettings = settings;
        IsDirty = false;
        SetStatus($"저장했습니다 ({SettingsStore.SettingsPath}).", StatusSeverity.Success);
        RefreshStorageStatus();
    }

    [RelayCommand(CanExecute = nameof(IsValid))]
    private async Task SaveAndRun()
    {
        if (!ConfirmIfOverRetentionLimit()) return;

        var settings = BuildSettings();
        SettingsStore.Save(settings);
        StorageContext.Configure(settings);
        LogSettingsChanges(_loadedSettings, settings);
        _loadedSettings = settings;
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
            Resolution = SelectedCameraResolution == AutoResolutionLabel ? null : SelectedCameraResolution,
            MirrorPreview = MirrorPreview,
            MirrorCapturedPhoto = MirrorCapturedPhoto,
        },
        Screen = new ScreenSettings
        {
            CompleteScreenSeconds = _completeScreenSeconds,
            IdleTimeoutBeforeCouponSeconds = _idleTimeoutBeforeCoupon,
            IdleTimeoutAfterCouponSeconds = _idleTimeoutAfterCoupon,
            ConfirmBeforeGoHome = ConfirmBeforeGoHome,
            MaxNameLength = _maxNameLength,
            IssuedDateFormat = IssuedDateFormatText,
            PhotoCountdownStart = PhotoCountdownFrom5 ? 5 : 3,
            PhotoSelectTimeoutEnabled = PhotoSelectTimeoutEnabled,
            PhotoSelectTimeoutSeconds = _photoSelectTimeout,
            PhotoSelectTimeoutAction = PhotoSelectTimeoutGoHome
                ? PhotoSelectTimeoutAction.GoHome
                : PhotoSelectTimeoutAction.AutoAdvance,
            Mode = IsFullscreenMode ? ScreenMode.Fullscreen : ScreenMode.Windowed,
        },
        Log = new LogSettings
        {
            BaseFolder = LogBaseFolder,
            DateFolderFormat = _logDateFolderFormatNormalized,
        },
        PhotoStorage = new PhotoStorageSettings
        {
            BaseFolder = PhotoBaseFolder,
            DateFolderFormat = _photoDateFolderFormatNormalized,
            Format = IsPhotoFormatPng ? PhotoImageFormat.Png : IsPhotoFormatJpeg ? PhotoImageFormat.Jpeg : PhotoImageFormat.Bmp,
            JpegQuality = _jpegQuality,
        },
        Retention = new RetentionSettings
        {
            ThresholdPercent = _retentionThresholdPercent,
            CleanupUnitDays = _retentionCleanupUnitDays,
        },
    };

    /// <summary>
    /// 저장할 때 저장 드라이브가 이미 적치 한계를 넘었는지 검사한다(14_로그와_데이터보관.md §5)
    /// — 넘었으면 "지금 저장하면 ○월 ○일 것까지 지워집니다"를 보여주고 계속할지 묻는다.
    /// </summary>
    private bool ConfirmIfOverRetentionLimit()
    {
        var service = new RetentionService();
        var kinds = new (string Folder, string Label)[] { (LogBaseFolder, "로그"), (PhotoBaseFolder, "사진") };
        // 같은 드라이브면 묶어서 미리보기 — 로그·사진이 한 드라이브에 있을 때 "로그: ...",
        // "사진: ..."을 따로 보여주면 실제로는 같이 지워질 날짜를 둘로 나눠 말하는 셈이 된다.
        var previews = service.PreviewCleanupKinds(kinds, _retentionThresholdPercent, _retentionCleanupUnitDays);

        if (previews.Count == 0) return true;

        var messages = previews.Select(p =>
        {
            var label = string.Join("+", p.Labels);
            return p.Result.DeletedThroughDate == null
                ? $"{label}: 이미 적치 한계를 넘었지만 지울 수 있는(오늘 이전) 파일이 없습니다."
                : $"{label}: 지금 저장하면 {p.Result.DeletedThroughDate:yyyy-MM-dd}까지 {p.Result.DeletedFileCount}개 파일이 정리됩니다.";
        });

        var result = MessageBox.Show(
            string.Join("\n", messages) + "\n\n그래도 저장할까요?",
            "어린이 운전면허발급기 설정", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        return result == MessageBoxResult.Yes;
    }

    /// <summary>무엇을 무엇에서 무엇으로 바꿨는지 실행 로그에 남긴다(14_로그와_데이터보관.md §3
    /// "설정 프로그램에서 바뀐 값"). 바뀐 항목이 없으면 아무것도 안 남긴다.</summary>
    private static void LogSettingsChanges(KioskSettings oldS, KioskSettings newS)
    {
        void Diff(string name, string oldVal, string newVal)
        {
            if (oldVal != newVal) KioskLog.Info($"설정 프로그램에서 변경: {name} {oldVal} -> {newVal}");
        }

        Diff("카메라.사용할 장치", oldS.Camera.DeviceName ?? "자동", newS.Camera.DeviceName ?? "자동");
        Diff("카메라.해상도", oldS.Camera.Resolution ?? "자동", newS.Camera.Resolution ?? "자동");
        Diff("카메라.미리보기 거울", oldS.Camera.MirrorPreview.ToString(), newS.Camera.MirrorPreview.ToString());
        Diff("카메라.저장 사진 거울", oldS.Camera.MirrorCapturedPhoto.ToString(), newS.Camera.MirrorCapturedPhoto.ToString());
        Diff("화면.완료 대기시간(초)", oldS.Screen.CompleteScreenSeconds.ToString(), newS.Screen.CompleteScreenSeconds.ToString());
        Diff("화면.모드", oldS.Screen.Mode.ToString(), newS.Screen.Mode.ToString());
        Diff("화면.쿠폰 넣기 전 무입력 시간(초)", oldS.Screen.IdleTimeoutBeforeCouponSeconds.ToString(), newS.Screen.IdleTimeoutBeforeCouponSeconds.ToString());
        Diff("화면.쿠폰 넣은 뒤 무입력 시간(초)", oldS.Screen.IdleTimeoutAfterCouponSeconds.ToString(), newS.Screen.IdleTimeoutAfterCouponSeconds.ToString());
        Diff("화면.홈 단추 확인 창", oldS.Screen.ConfirmBeforeGoHome.ToString(), newS.Screen.ConfirmBeforeGoHome.ToString());
        Diff("화면.이름 최대 글자 수", oldS.Screen.MaxNameLength.ToString(), newS.Screen.MaxNameLength.ToString());
        Diff("화면.발급일 표기 형식", oldS.Screen.IssuedDateFormat, newS.Screen.IssuedDateFormat);
        Diff("화면.촬영 카운트다운 시작 숫자", oldS.Screen.PhotoCountdownStart.ToString(), newS.Screen.PhotoCountdownStart.ToString());
        Diff("화면.사진 선택 제한 시간 사용", oldS.Screen.PhotoSelectTimeoutEnabled.ToString(), newS.Screen.PhotoSelectTimeoutEnabled.ToString());
        Diff("화면.사진 선택 제한 시간(초)", oldS.Screen.PhotoSelectTimeoutSeconds.ToString(), newS.Screen.PhotoSelectTimeoutSeconds.ToString());
        Diff("화면.사진 선택 제한 시간이 다 되면", oldS.Screen.PhotoSelectTimeoutAction.ToString(), newS.Screen.PhotoSelectTimeoutAction.ToString());
        Diff("로그.기본 폴더", oldS.Log.BaseFolder, newS.Log.BaseFolder);
        Diff("로그.날짜 폴더 형식", oldS.Log.DateFolderFormat, newS.Log.DateFolderFormat);
        Diff("사진.기본 폴더", oldS.PhotoStorage.BaseFolder, newS.PhotoStorage.BaseFolder);
        Diff("사진.날짜 폴더 형식", oldS.PhotoStorage.DateFolderFormat, newS.PhotoStorage.DateFolderFormat);
        Diff("사진.저장 형식", oldS.PhotoStorage.Format.ToString(), newS.PhotoStorage.Format.ToString());
        Diff("사진.JPEG 품질", oldS.PhotoStorage.JpegQuality.ToString(), newS.PhotoStorage.JpegQuality.ToString());
        Diff("정리.적치 한계(%)", oldS.Retention.ThresholdPercent.ToString(), newS.Retention.ThresholdPercent.ToString());
        Diff("정리.정리 단위(일)", oldS.Retention.CleanupUnitDays.ToString(), newS.Retention.CleanupUnitDays.ToString());
    }

    // -------------------------------------------------------------- 속성 변경 -> dirty 표시 + 유효성 검사

    partial void OnSelectedCameraDeviceNameChanged(string value)
    {
        // 장치가 바뀌면 지원 해상도도 달라진다 — 목록을 먼저 갈아끼운다(_isLoading 중에도
        // 해야 불러온 설정의 해상도가 목록에 있는지 판단할 수 있다).
        RefreshResolutions();
        if (_isLoading) return;
        IsDirty = true;
        RestartCameraPreviewIfActive();
    }

    /// <summary>
    /// 지금 고른 장치가 지원하는 해상도로 목록을 다시 채운다. 저장돼 있던 해상도를 그 장치가
    /// 지원하지 않으면 "자동"으로 되돌린다 — 키오스크도 같은 상황에서 자동으로 대체하므로
    /// (WebcamCameraService) 설정 화면이 못 쓰는 값을 계속 보여주지 않게.
    /// </summary>
    private void RefreshResolutions()
    {
        var current = SelectedCameraResolution;
        var deviceName = SelectedCameraDeviceName == AutoDeviceLabel ? null : SelectedCameraDeviceName;

        CameraResolutions.Clear();
        CameraResolutions.Add(AutoResolutionLabel);
        foreach (var r in CameraDeviceCatalog.ListResolutions(deviceName)) CameraResolutions.Add(r);

        SelectedCameraResolution = CameraResolutions.Contains(current) ? current : AutoResolutionLabel;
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

    partial void OnIdleTimeoutBeforeCouponTextChanged(string value)
    {
        IdleTimeoutBeforeCouponError = ParseAndValidateSeconds(value, out var parsed);
        if (IdleTimeoutBeforeCouponError == null) _idleTimeoutBeforeCoupon = parsed;
        NotifySaveCommands();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnIdleTimeoutAfterCouponTextChanged(string value)
    {
        IdleTimeoutAfterCouponError = ParseAndValidateSeconds(value, out var parsed);
        if (IdleTimeoutAfterCouponError == null) _idleTimeoutAfterCoupon = parsed;
        NotifySaveCommands();
        if (_isLoading) return;
        IsDirty = true;
    }

    private static string? ParseAndValidateSeconds(string value, out int parsed)
    {
        if (!int.TryParse(value, out parsed)) return "숫자를 입력하세요";
        return SettingsValidator.ValidateIdleTimeoutSeconds(parsed);
    }

    partial void OnConfirmBeforeGoHomeChanged(bool value)
    {
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnMaxNameLengthTextChanged(string value)
    {
        if (int.TryParse(value, out var length))
        {
            MaxNameLengthError = SettingsValidator.ValidateMaxNameLength(length);
            if (MaxNameLengthError == null) _maxNameLength = length;
        }
        else
        {
            MaxNameLengthError = "숫자를 입력하세요";
        }

        NotifySaveCommands();
        if (_isLoading) return;
        IsDirty = true;
    }

    // 라디오 두 개를 bool 둘로 받는다(기존 화면 모드와 같은 방식) — 한쪽이 켜지면 다른 쪽을 끈다.
    partial void OnPhotoCountdownFrom3Changed(bool value)
    {
        if (value) PhotoCountdownFrom5 = false;
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoCountdownFrom5Changed(bool value)
    {
        if (value) PhotoCountdownFrom3 = false;
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoSelectTimeoutEnabledChanged(bool value)
    {
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoSelectTimeoutTextChanged(string value)
    {
        if (int.TryParse(value, out var seconds))
        {
            PhotoSelectTimeoutError = SettingsValidator.ValidatePhotoSelectTimeoutSeconds(seconds);
            if (PhotoSelectTimeoutError == null) _photoSelectTimeout = seconds;
        }
        else
        {
            PhotoSelectTimeoutError = "숫자를 입력하세요";
        }

        NotifySaveCommands();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoSelectTimeoutAutoAdvanceChanged(bool value)
    {
        if (value) PhotoSelectTimeoutGoHome = false;
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoSelectTimeoutGoHomeChanged(bool value)
    {
        if (value) PhotoSelectTimeoutAutoAdvance = false;
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnIssuedDateFormatTextChanged(string value)
    {
        IssuedDateFormatError = SettingsValidator.ValidateIssuedDateFormat(value);
        RefreshIssuedDatePreview();

        NotifySaveCommands();
        if (_isLoading) return;
        IsDirty = true;
    }

    /// <summary>오늘 날짜로 미리보기 — 설정하는 사람이 형식 문자열만 보고 결과를 상상하지
    /// 않아도 되게. 불러온 값이 기본값과 같으면 변경 알림이 안 와서(프로퍼티가 안 바뀜)
    /// 불러오기·기본값 되돌리기 쪽에서도 직접 한 번 불러 준다.</summary>
    private void RefreshIssuedDatePreview() =>
        IssuedDatePreview = IssuedDateFormatError == null
            ? SettingsValidator.FormatIssuedDate(DateTime.Now, IssuedDateFormatText)
            : "(형식을 확인하세요)";

    partial void OnJpegQualityTextChanged(string value)
    {
        if (int.TryParse(value, out var quality))
        {
            JpegQualityError = SettingsValidator.ValidateJpegQuality(quality);
            if (JpegQualityError == null) _jpegQuality = quality;
        }
        else
        {
            JpegQualityError = "숫자를 입력하세요";
        }

        // 품질이 바뀌면 JPEG 실측 크기도 달라진다 — 옆에 보이는 값을 바로 맞춰 준다.
        UpdatePhotoFormatSizeText();
        NotifySaveCommands();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnSelectedCameraResolutionChanged(string value)
    {
        if (_isLoading) return;
        IsDirty = true;
        // 미리보기도 고른 해상도로 다시 열어 준다 — 키오스크에서 어떻게 잡히는지 바로 보이게.
        RestartCameraPreviewIfActive();
    }

    private void NotifySaveCommands()
    {
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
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

    // -------------------------------------------------------------- 데이터 보관 탭 속성 변경

    partial void OnLogBaseFolderChanged(string value)
    {
        RefreshLogFolderStatus();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnLogDateFolderFormatTextChanged(string value)
    {
        var error = SettingsValidator.ValidateDateFolderFormat(value, out var normalized);
        LogDateFolderFormatError = error;
        if (error == null) _logDateFolderFormatNormalized = normalized;
        RefreshLogFolderStatus();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoBaseFolderChanged(string value)
    {
        RefreshPhotoFolderStatus();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnPhotoDateFolderFormatTextChanged(string value)
    {
        var error = SettingsValidator.ValidateDateFolderFormat(value, out var normalized);
        PhotoDateFolderFormatError = error;
        if (error == null) _photoDateFolderFormatNormalized = normalized;
        RefreshPhotoFolderStatus();
        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnIsPhotoFormatBmpChanged(bool value)
    {
        if (value) { IsPhotoFormatPng = false; IsPhotoFormatJpeg = false; }
        UpdatePhotoFormatSizeText();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnIsPhotoFormatPngChanged(bool value)
    {
        if (value) { IsPhotoFormatBmp = false; IsPhotoFormatJpeg = false; }
        UpdatePhotoFormatSizeText();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnIsPhotoFormatJpegChanged(bool value)
    {
        if (value) { IsPhotoFormatBmp = false; IsPhotoFormatPng = false; }
        UpdatePhotoFormatSizeText();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnRetentionThresholdPercentTextChanged(string value)
    {
        if (int.TryParse(value, out var percent))
        {
            var error = SettingsValidator.ValidateRetentionThresholdPercent(percent);
            RetentionThresholdPercentError = error;
            if (error == null) _retentionThresholdPercent = percent;
        }
        else
        {
            RetentionThresholdPercentError = "숫자를 입력하세요";
        }

        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    partial void OnRetentionCleanupUnitDaysTextChanged(string value)
    {
        if (int.TryParse(value, out var days))
        {
            var error = SettingsValidator.ValidateRetentionCleanupUnitDays(days);
            RetentionCleanupUnitDaysError = error;
            if (error == null) _retentionCleanupUnitDays = days;
        }
        else
        {
            RetentionCleanupUnitDaysError = "숫자를 입력하세요";
        }

        SaveCommand.NotifyCanExecuteChanged();
        SaveAndRunCommand.NotifyCanExecuteChanged();
        if (_isLoading) return;
        IsDirty = true;
    }

    private void RefreshLogFolderStatus()
    {
        LogDateFolderPreview = LogDateFolderFormatError != null
            ? "(형식을 확인하세요)"
            : DateFolderFormatter.PreviewPath(LogBaseFolder, _logDateFolderFormatNormalized, DateTime.Now);
        LogFolderWritableText = CheckWritable(LogBaseFolder);
    }

    private void RefreshPhotoFolderStatus()
    {
        PhotoDateFolderPreview = PhotoDateFolderFormatError != null
            ? "(형식을 확인하세요)"
            : DateFolderFormatter.PreviewPath(PhotoBaseFolder, _photoDateFolderFormatNormalized, DateTime.Now);
        PhotoFolderWritableText = CheckWritable(PhotoBaseFolder);
    }

    /// <summary>"찾아보기 단추, 쓸 수 있는지 검사"(13_설정프로그램.md 표) — 저장을 막지는 않는다,
    /// 지금 당장 못 써도 StoragePaths가 자동으로 ProgramData로 대체하기 때문.</summary>
    private static string CheckWritable(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $".kids_license_write_test_{Guid.NewGuid():N}");
            File.WriteAllText(probe, string.Empty);
            File.Delete(probe);
            return "쓸 수 있음";
        }
        catch (Exception ex)
        {
            return $"지금은 쓸 수 없음({ex.GetType().Name}) — 저장은 되고, 실제 사용 시 자동으로 대체 경로(ProgramData)를 씁니다";
        }
    }

    private void UpdatePhotoFormatSizeText()
    {
        var format = IsPhotoFormatPng ? PhotoImageFormat.Png : IsPhotoFormatJpeg ? PhotoImageFormat.Jpeg : PhotoImageFormat.Bmp;

        if (PreviewFrame == null)
        {
            PhotoFormatSizeText = format switch
            {
                PhotoImageFormat.Png => "추정치: 무압축 대비 절반 안팎 (카메라 탭을 열면 실제 값으로 바뀝니다)",
                PhotoImageFormat.Jpeg => "추정치: 무압축 대비 10% 안팎 (카메라 탭을 열면 실제 값으로 바뀝니다)",
                _ => "추정치: 1080p 한 장 약 6.2MB (카메라 탭을 열면 실제 값으로 바뀝니다)",
            };
            return;
        }

        try
        {
            var bytes = EncodeForMeasurement(PreviewFrame, format, _jpegQuality);
            PhotoFormatSizeText = $"실측(연결된 카메라): {bytes / 1024.0 / 1024.0:F2}MB ({PreviewFrame.PixelWidth}x{PreviewFrame.PixelHeight})";
        }
        catch (Exception ex)
        {
            PhotoFormatSizeText = $"크기 측정 실패({ex.GetType().Name})";
        }
    }

    private static long EncodeForMeasurement(BitmapSource frame, PhotoImageFormat format, int jpegQuality)
    {
        // 인코더 생성·알파 제거 모두 PhotoArchiveService가 실제 저장할 때 쓰는 그 메서드를
        // 그대로 부른다 — 품질이나 색 깊이가 한쪽만 바뀌면 "실측"이 거짓말이 된다.
        var encoder = PhotoArchiveService.CreateEncoder(format, jpegQuality);
        encoder.Frames.Add(BitmapFrame.Create(PhotoArchiveService.ToOpaqueBgr24(frame)));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.Length;
    }

    [RelayCommand]
    private void BrowseLogFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { InitialDirectory = LogBaseFolder };
        if (dialog.ShowDialog() == true) LogBaseFolder = dialog.FolderName;
    }

    [RelayCommand]
    private void BrowsePhotoFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { InitialDirectory = PhotoBaseFolder };
        if (dialog.ShowDialog() == true) PhotoBaseFolder = dialog.FolderName;
    }

    [RelayCommand]
    private void OpenLogFolder() => OpenFolderInExplorer(LogBaseFolder);

    [RelayCommand]
    private void OpenPhotoFolder() => OpenFolderInExplorer(PhotoBaseFolder);

    private static void OpenFolderInExplorer(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[ConfigViewModel] 폴더 열기 실패({folder}) - {ex}");
        }
    }

    [RelayCommand]
    private void CleanupNow()
    {
        try
        {
            var service = new RetentionService();
            var kinds = new (string Folder, string Label)[] { (LogBaseFolder, "로그"), (PhotoBaseFolder, "사진") };
            var result = service.CleanupKinds(kinds, _retentionThresholdPercent, _retentionCleanupUnitDays);

            LastCleanupResultText = result.DeletedFileCount == 0
                ? $"{DateTime.Now:yyyy-MM-dd HH:mm} — 지울 게 없었습니다(적치 한계 아래)."
                : $"{DateTime.Now:yyyy-MM-dd HH:mm} — {result.DeletedFileCount}개 지움" +
                  $"({result.FreedBytes / 1024.0 / 1024.0:F1}MB 비움, {result.DeletedThroughDate:yyyy-MM-dd}까지).";
            SetStatus(LastCleanupResultText, StatusSeverity.Success);
        }
        catch (Exception ex)
        {
            SetStatus($"정리 중 오류: {ex.Message}", StatusSeverity.Warning);
        }

        RefreshStorageStatus();
    }

    [RelayCommand]
    private void RefreshStorageStatus()
    {
        try
        {
            var usage = new DriveInfoUsageProvider();
            var logUsage = Directory.Exists(LogBaseFolder) ? usage.GetUsedPercent(LogBaseFolder) : (double?)null;
            var photoUsage = Directory.Exists(PhotoBaseFolder) ? usage.GetUsedPercent(PhotoBaseFolder) : (double?)null;
            var totalBytes = RetentionService.ComputeTotalSize(LogBaseFolder) + RetentionService.ComputeTotalSize(PhotoBaseFolder);
            var oldest = EarlierOf(RetentionService.FindOldestFileDate(LogBaseFolder), RetentionService.FindOldestFileDate(PhotoBaseFolder));
            var newest = LaterOf(RetentionService.FindNewestFileDate(LogBaseFolder), RetentionService.FindNewestFileDate(PhotoBaseFolder));

            StorageStatusText = string.Join("\n",
                $"드라이브 사용률: 로그 {FormatPercent(logUsage)} / 사진 {FormatPercent(photoUsage)}",
                $"누적 데이터 크기: {totalBytes / 1024.0 / 1024.0:F1}MB",
                $"가장 오래된 파일 날짜: {oldest?.ToString("yyyy-MM-dd") ?? "-"}",
                $"가장 최근 파일 날짜: {newest?.ToString("yyyy-MM-dd") ?? "-"}");
        }
        catch (Exception ex)
        {
            StorageStatusText = $"상태를 읽지 못함({ex.GetType().Name})";
        }
    }

    private static string FormatPercent(double? percent) => percent == null ? "-" : $"{percent:F1}%";

    private static DateTime? EarlierOf(DateTime? a, DateTime? b) => a == null ? b : b == null ? a : (a < b ? a : b);

    private static DateTime? LaterOf(DateTime? a, DateTime? b) => a == null ? b : b == null ? a : (a > b ? a : b);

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

        RefreshResolutions();
        RestartCameraPreviewIfActive();
    }

    /// <summary>카메라 탭이 선택됐을 때 MainWindow 코드비하인드가 부른다.</summary>
    public async Task ActivateCameraPreviewAsync()
    {
        await DeactivateCameraPreviewAsync();

        var deviceName = SelectedCameraDeviceName == AutoDeviceLabel ? null : SelectedCameraDeviceName;
        var resolution = SelectedCameraResolution == AutoResolutionLabel ? null : SelectedCameraResolution;
        var camera = new WebcamCameraService(deviceName, preferredResolution: resolution);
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
        _hasMeasuredPhotoFormatSize = false;
        UpdatePhotoFormatSizeText(); // 카메라가 꺼졌으니 다시 추정치로 — 실측값을 계속 보여주면 오해할 수 있다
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

            // 사진 저장 형식 크기는 프레임마다 다시 재지 않는다(3가지 형식을 전부 인코딩하는
            // 비용이 있어) — 카메라를 열고 첫 프레임이 왔을 때 한 번이면 "연결된 카메라의
            // 실제 한 장으로 잰 값"이라는 요구사항(13_설정프로그램.md §6)을 충분히 만족한다.
            if (!_hasMeasuredPhotoFormatSize)
            {
                _hasMeasuredPhotoFormatSize = true;
                UpdatePhotoFormatSizeText();
            }
        });
    }
}
