namespace kids_license.Core.Settings;

/// <summary>
/// 사진 선택 화면의 제한 시간이 다 됐을 때 할 일(FLOWLAB-192).
/// </summary>
public enum PhotoSelectTimeoutAction
{
    /// <summary>
    /// 기본값. 고른 사진으로(아직 안 골랐으면 첫 번째 사진으로) "선택하기"를 누른 것처럼
    /// 발급 중 화면으로 넘어간다 — 쿠폰을 이미 쓰고 사진도 찍은 뒤라 시작 화면으로
    /// 돌려보내면 손님이 다 잃기 때문이다.
    /// </summary>
    AutoAdvance,

    /// <summary>
    /// 시작 화면으로 돌아간다. 무입력 시간이 다 된 것과 같은 처리라 발급 기록에도
    /// "시간 초과"로 남는다.
    /// </summary>
    GoHome,
}
