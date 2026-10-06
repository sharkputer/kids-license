namespace kids_license.Core.Settings;

public enum ScreenMode
{
    /// <summary>개발용. 1920x1080 창을 화면 가운데에 띄운다(기존 기본 동작).</summary>
    Windowed,

    /// <summary>설치용. 테두리 없음 + 화면 꽉 채움 + 항상 위 + 마우스 커서 숨김.</summary>
    Fullscreen,
}
