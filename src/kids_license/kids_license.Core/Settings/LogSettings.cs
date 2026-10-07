namespace kids_license.Core.Settings;

/// <summary>실행 로그·발급 기록(CSV)을 어디에 쌓을지(FLOWLAB-179). 기본 폴더가 사라지면
/// StoragePaths가 SettingsStore.SettingsDirectory 아래로 대체한다.</summary>
public class LogSettings
{
    public string BaseFolder { get; set; } = DefaultBaseFolder;

    public string DateFolderFormat { get; set; } = "yyyy\\MM";

    public static string DefaultBaseFolder =>
        System.IO.Path.Combine(SettingsStore.SettingsDirectory, "data", "logs");
}
