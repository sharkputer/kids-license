namespace kids_license.Core.Settings;

/// <summary>촬영 원본(자르기 전, 거울 반전 없음) 저장 위치·형식(FLOWLAB-179).</summary>
public class PhotoStorageSettings
{
    public const int MinJpegQuality = 50;
    public const int MaxJpegQuality = 100;

    public string BaseFolder { get; set; } = DefaultBaseFolder;

    public string DateFolderFormat { get; set; } = "yyyy\\MM\\dd";

    public PhotoImageFormat Format { get; set; } = PhotoImageFormat.Bmp;

    /// <summary>
    /// JPEG으로 저장할 때의 품질(50~100). 숫자가 클수록 원본에 가깝고 용량이 커진다.
    /// Format이 Jpeg일 때만 쓰인다(PhotoArchiveService).
    /// </summary>
    public int JpegQuality { get; set; } = 95;

    public static string DefaultBaseFolder =>
        System.IO.Path.Combine(SettingsStore.SettingsDirectory, "data", "photos");
}
