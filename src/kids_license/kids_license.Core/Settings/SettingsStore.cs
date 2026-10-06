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
        // JSON에 "camera"/"screen"이 명시적으로 null로 적혀 있던 경우까지 방어.
        settings.Camera ??= new CameraSettings();
        settings.Screen ??= new ScreenSettings();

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
    }
}
