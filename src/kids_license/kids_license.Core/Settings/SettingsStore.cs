using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace kids_license.Core.Settings;

/// <summary>
/// settings.json을 읽고 쓴다. "설정 때문에 키오스크가 안 켜지는 일은 없어야 한다"가
/// 가장 중요한 요구사항(FLOWLAB-175) — 그래서 Load()는 절대 예외를 던지지 않고,
/// 파일이 없거나 깨졌거나 값이 범위 밖이면 그 항목만(또는 전체를) 기본값으로 메꾼 뒤
/// 무엇을 고쳤는지 경고 목록으로 돌려준다. 호출자(App.xaml.cs)가 그걸 Debug.WriteLine으로
/// 남긴다.
/// </summary>
public static class SettingsStore
{
    // Program Files(설치 폴더)는 일반 사용자 권한으로 못 쓴다 — ProgramData를 쓴다.
    // MSI가 설치 시 이 폴더를 만들고 일반 사용자도 쓸 수 있게 권한을 잡는다
    // (installer/Package.wxs, WixToolset.Util.wixext의 PermissionEx). 개발 PC에서
    // 설정 프로그램이 직접 실행될 때는 Save()가 폴더 없으면 만든다.
    public static readonly string SettingsDirectory =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "kids_license");

    public static readonly string SettingsPath = Path.Combine(SettingsDirectory, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        // 사람이 직접 열어보거나 고칠 수도 있는 파일이라(요구사항: "값이 범위 밖이면" 시나리오
        // 자체가 수동 편집을 전제함) enum을 정수(0/1) 대신 글자("Windowed"/"Fullscreen")로 쓴다.
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// 설정을 읽는다. 파일이 깨졌거나 값이 범위를 벗어난 항목만 기본값으로 바꾸고 그 사유를
    /// <paramref name="warnings"/>로 돌려준다 — 이 메서드는 예외를 던지지 않는다.
    /// 파일이 아예 없는 것(첫 실행)은 "문제"가 아니라서 warnings에 넣지 않는다 — 대신
    /// <paramref name="settingsFileExisted"/>로 구분해서 호출자가 경고와 다른 색·문구로
    /// 안내할 수 있게 한다(설정 프로그램이 "문제 있음"과 "처음 실행"을 섞어 보여주던 문제,
    /// core-b6 지적으로 분리함).
    /// </summary>
    public static KioskSettings Load(out IReadOnlyList<string> warnings, out bool settingsFileExisted)
    {
        var w = new List<string>();
        KioskSettings settings;

        settingsFileExisted = File.Exists(SettingsPath);
        if (!settingsFileExisted)
        {
            settings = new KioskSettings();
        }
        else
        {
            try
            {
                var json = File.ReadAllText(SettingsPath);
                settings = JsonSerializer.Deserialize<KioskSettings>(json, JsonOptions) ?? new KioskSettings();
            }
            catch (Exception ex)
            {
                // JSON 문법이 깨졌거나(사람이 손으로 고치다 실수) 읽기 권한이 없는 경우 등.
                w.Add($"설정 파일을 읽지 못함({ex.GetType().Name}: {ex.Message}) — 기본값으로 시작");
                settings = new KioskSettings();
            }
        }

        Validate(settings, w);
        warnings = w;
        return settings;
    }

    /// <summary>settings.json에 쓴다. 폴더가 없으면 만든다(개발 PC 편의 — MSI는 설치 시 이미 만들어 둠).</summary>
    public static void Save(KioskSettings settings)
    {
        Directory.CreateDirectory(SettingsDirectory);
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(SettingsPath, json);
    }

    /// <summary>
    /// 범위를 벗어난 값을 기본값으로 되돌리고 warnings에 사유를 적는다. Load()가 파일을 읽은
    /// 뒤에 쓴다 — 설정 프로그램의 실시간 입력 검사(저장 막기용)는 SettingsValidator를 쓴다.
    /// </summary>
    private static void Validate(KioskSettings settings, List<string> warnings)
    {
        // JSON에 하위 섹션이 명시적으로 null로 적혀 있던 경우까지 방어.
        settings.Camera ??= new CameraSettings();
        settings.Screen ??= new ScreenSettings();
        settings.Log ??= new LogSettings();
        settings.PhotoStorage ??= new PhotoStorageSettings();
        settings.Retention ??= new RetentionSettings();

        var secError = SettingsValidator.ValidateCompleteScreenSeconds(settings.Screen.CompleteScreenSeconds);
        if (secError != null)
        {
            warnings.Add($"완료 화면 대기시간이 범위를 벗어남({settings.Screen.CompleteScreenSeconds}초, {secError}) — 기본값 {new ScreenSettings().CompleteScreenSeconds}초로 대체");
            settings.Screen.CompleteScreenSeconds = new ScreenSettings().CompleteScreenSeconds;
        }

        if (!Enum.IsDefined(settings.Screen.Mode))
        {
            warnings.Add($"화면 모드 값이 잘못됨({settings.Screen.Mode}) — 기본값(Windowed)으로 대체");
            settings.Screen.Mode = ScreenMode.Windowed;
        }

        var beforeCouponError = SettingsValidator.ValidateIdleTimeoutSeconds(settings.Screen.IdleTimeoutBeforeCouponSeconds);
        if (beforeCouponError != null)
        {
            warnings.Add($"쿠폰 넣기 전 화면 무입력 시간이 범위를 벗어남({settings.Screen.IdleTimeoutBeforeCouponSeconds}초, {beforeCouponError}) — 기본값 {new ScreenSettings().IdleTimeoutBeforeCouponSeconds}초로 대체");
            settings.Screen.IdleTimeoutBeforeCouponSeconds = new ScreenSettings().IdleTimeoutBeforeCouponSeconds;
        }

        var afterCouponError = SettingsValidator.ValidateIdleTimeoutSeconds(settings.Screen.IdleTimeoutAfterCouponSeconds);
        if (afterCouponError != null)
        {
            warnings.Add($"쿠폰 넣은 뒤 화면 무입력 시간이 범위를 벗어남({settings.Screen.IdleTimeoutAfterCouponSeconds}초, {afterCouponError}) — 기본값 {new ScreenSettings().IdleTimeoutAfterCouponSeconds}초로 대체");
            settings.Screen.IdleTimeoutAfterCouponSeconds = new ScreenSettings().IdleTimeoutAfterCouponSeconds;
        }

        var nameLengthError = SettingsValidator.ValidateMaxNameLength(settings.Screen.MaxNameLength);
        if (nameLengthError != null)
        {
            warnings.Add($"이름 최대 글자 수가 범위를 벗어남({settings.Screen.MaxNameLength}자, {nameLengthError}) — 기본값 {new ScreenSettings().MaxNameLength}자로 대체");
            settings.Screen.MaxNameLength = new ScreenSettings().MaxNameLength;
        }

        var countdownError = SettingsValidator.ValidatePhotoCountdownStart(settings.Screen.PhotoCountdownStart);
        if (countdownError != null)
        {
            warnings.Add($"촬영 카운트다운 시작 숫자가 잘못됨({settings.Screen.PhotoCountdownStart}, {countdownError}) — 기본값 {new ScreenSettings().PhotoCountdownStart}로 대체");
            settings.Screen.PhotoCountdownStart = new ScreenSettings().PhotoCountdownStart;
        }

        var photoSelectTimeoutError = SettingsValidator.ValidatePhotoSelectTimeoutSeconds(settings.Screen.PhotoSelectTimeoutSeconds);
        if (photoSelectTimeoutError != null)
        {
            warnings.Add($"사진 선택 제한 시간이 범위를 벗어남({settings.Screen.PhotoSelectTimeoutSeconds}초, {photoSelectTimeoutError}) — 기본값 {new ScreenSettings().PhotoSelectTimeoutSeconds}초로 대체");
            settings.Screen.PhotoSelectTimeoutSeconds = new ScreenSettings().PhotoSelectTimeoutSeconds;
        }

        if (!Enum.IsDefined(settings.Screen.PhotoSelectTimeoutAction))
        {
            warnings.Add($"사진 선택 제한 시간이 다 됐을 때 할 일 값이 잘못됨({settings.Screen.PhotoSelectTimeoutAction}) — 기본값(AutoAdvance)으로 대체");
            settings.Screen.PhotoSelectTimeoutAction = PhotoSelectTimeoutAction.AutoAdvance;
        }

        var dateFormatError = SettingsValidator.ValidateIssuedDateFormat(settings.Screen.IssuedDateFormat);
        if (dateFormatError != null)
        {
            warnings.Add($"발급일 표기 형식이 잘못됨({settings.Screen.IssuedDateFormat}, {dateFormatError}) — 기본값({ScreenSettings.DefaultIssuedDateFormat})으로 대체");
            settings.Screen.IssuedDateFormat = ScreenSettings.DefaultIssuedDateFormat;
        }

        if (string.IsNullOrWhiteSpace(settings.Log.BaseFolder))
        {
            warnings.Add($"로그 기본 폴더가 비어 있음 — 기본값({LogSettings.DefaultBaseFolder})으로 대체");
            settings.Log.BaseFolder = LogSettings.DefaultBaseFolder;
        }

        var logFormatError = SettingsValidator.ValidateDateFolderFormat(settings.Log.DateFolderFormat, out var normalizedLogFormat);
        if (logFormatError != null)
        {
            warnings.Add($"로그 날짜 폴더 형식이 잘못됨({settings.Log.DateFolderFormat}, {logFormatError}) — 기본값({new LogSettings().DateFolderFormat})으로 대체");
            settings.Log.DateFolderFormat = new LogSettings().DateFolderFormat;
        }
        else
        {
            settings.Log.DateFolderFormat = normalizedLogFormat;
        }

        if (string.IsNullOrWhiteSpace(settings.PhotoStorage.BaseFolder))
        {
            warnings.Add($"사진 기본 폴더가 비어 있음 — 기본값({PhotoStorageSettings.DefaultBaseFolder})으로 대체");
            settings.PhotoStorage.BaseFolder = PhotoStorageSettings.DefaultBaseFolder;
        }

        var photoFormatError = SettingsValidator.ValidateDateFolderFormat(settings.PhotoStorage.DateFolderFormat, out var normalizedPhotoFormat);
        if (photoFormatError != null)
        {
            warnings.Add($"사진 날짜 폴더 형식이 잘못됨({settings.PhotoStorage.DateFolderFormat}, {photoFormatError}) — 기본값({new PhotoStorageSettings().DateFolderFormat})으로 대체");
            settings.PhotoStorage.DateFolderFormat = new PhotoStorageSettings().DateFolderFormat;
        }
        else
        {
            settings.PhotoStorage.DateFolderFormat = normalizedPhotoFormat;
        }

        if (!Enum.IsDefined(settings.PhotoStorage.Format))
        {
            warnings.Add($"사진 저장 형식 값이 잘못됨({settings.PhotoStorage.Format}) — 기본값(Bmp)으로 대체");
            settings.PhotoStorage.Format = PhotoImageFormat.Bmp;
        }

        var jpegQualityError = SettingsValidator.ValidateJpegQuality(settings.PhotoStorage.JpegQuality);
        if (jpegQualityError != null)
        {
            warnings.Add($"JPEG 품질이 범위를 벗어남({settings.PhotoStorage.JpegQuality}, {jpegQualityError}) — 기본값 {new PhotoStorageSettings().JpegQuality}로 대체");
            settings.PhotoStorage.JpegQuality = new PhotoStorageSettings().JpegQuality;
        }

        var thresholdError = SettingsValidator.ValidateRetentionThresholdPercent(settings.Retention.ThresholdPercent);
        if (thresholdError != null)
        {
            warnings.Add($"적치 한계가 범위를 벗어남({settings.Retention.ThresholdPercent}%, {thresholdError}) — 기본값 {new RetentionSettings().ThresholdPercent}%로 대체");
            settings.Retention.ThresholdPercent = new RetentionSettings().ThresholdPercent;
        }

        var cleanupUnitError = SettingsValidator.ValidateRetentionCleanupUnitDays(settings.Retention.CleanupUnitDays);
        if (cleanupUnitError != null)
        {
            warnings.Add($"정리 단위가 범위를 벗어남({settings.Retention.CleanupUnitDays}일, {cleanupUnitError}) — 기본값 {new RetentionSettings().CleanupUnitDays}일로 대체");
            settings.Retention.CleanupUnitDays = new RetentionSettings().CleanupUnitDays;
        }
    }
}
