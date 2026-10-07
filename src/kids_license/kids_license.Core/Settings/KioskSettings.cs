namespace kids_license.Core.Settings;

/// <summary>
/// 키오스크 전체 설정. 이 클래스가 곧 settings.json의 모양이다(SettingsStore 참고).
///
/// 새 항목을 추가하는 법(13_설정프로그램.md에 같은 내용 더 자세히):
///   1) 적당한 하위 섹션(CameraSettings/ScreenSettings, 또는 새 섹션)에 속성 추가 —
///      기본값은 반드시 프로퍼티 초기화식(`= 값`)으로 지정한다. 옛 설정 파일엔 이 항목이
///      없을 텐데, System.Text.Json은 JSON에 없는 속성을 "초기화식 값 그대로" 둔다.
///   2) 범위가 있는 값이면 SettingsStore.Validate에 검사 추가.
///   3) 실제로 그 값을 읽는 곳(ViewModel 생성자 등)에 설정값을 꽂는다.
///   4) 설정 프로그램 화면(kids_license_config)에 입력 컨트롤 추가.
/// </summary>
public class KioskSettings
{
    /// <summary>
    /// 설정 파일 스키마 버전. 지금은 항목을 추가/삭제해도 그냥 다음 버전에서 자동으로
    /// 따라오지만(위 1번 참고), 나중에 "항목 이름을 바꾼다/의미가 바뀐다"처럼 자동으로
    /// 처리 안 되는 변경이 생기면 이 값으로 옛 파일을 구분해 마이그레이션한다.
    /// </summary>
    public int SchemaVersion { get; set; } = 1;

    public CameraSettings Camera { get; set; } = new();

    public ScreenSettings Screen { get; set; } = new();

    /// <summary>실행 로그·발급 기록(CSV) 저장 위치(FLOWLAB-179).</summary>
    public LogSettings Log { get; set; } = new();

    /// <summary>촬영 원본 저장 위치·형식(FLOWLAB-179).</summary>
    public PhotoStorageSettings PhotoStorage { get; set; } = new();

    /// <summary>오래된 로그·사진을 지우는 기준(FLOWLAB-179).</summary>
    public RetentionSettings Retention { get; set; } = new();
}
