namespace kids_license.Core.Settings;

/// <summary>촬영 원본(자르기 전, 거울 반전 없음) 저장 위치·형식(FLOWLAB-179).</summary>
public class PhotoStorageSettings
{
    public string BaseFolder { get; set; } = DefaultBaseFolder;

    public string DateFolderFormat { get; set; } = "yyyy\\MM\\dd";

    public PhotoImageFormat Format { get; set; } = PhotoImageFormat.Bmp;

    public static string DefaultBaseFolder =>
        System.IO.Path.Combine(SettingsStore.SettingsDirectory, "data", "photos");
}
