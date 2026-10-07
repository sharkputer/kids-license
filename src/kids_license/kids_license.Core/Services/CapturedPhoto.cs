using System.Windows.Media.Imaging;

namespace kids_license.Core.Services;

/// <summary>
/// 촬영 1회의 결과 두 가지(FLOWLAB-179로 늘어남):
///   - DisplayPng: 화면(선택·인쇄 미리보기)에 쓰는, 카드 비율로 잘리고 설정에 따라 거울
///     반전까지 끝난 PNG. 기존 CapturePhotoAsync의 반환값 그대로.
///   - RawFrame: 자르기 전 카메라 전체 화면, 거울 반전 없음. 모델 학습용 원본 보관
///     (14_로그와_데이터보관.md §3 "사진 원본")에 쓴다. 저장 형식(BMP/PNG/JPEG)은 설정에서
///     고르므로 여기서는 바이트로 미리 인코딩하지 않고 BitmapSource(Freeze됨 — 어느 스레드에서든
///     인코더에 넘겨도 안전)로 들고 있다가 PhotoArchiveService가 저장 시점에 인코딩한다.
/// 같은 스냅샷에서 함께 만들어야 두 결과가 정확히 같은 셔터 순간을 가리킨다 — 따로 다시
/// 캡처하면(예: 미리보기용 최신 프레임을 나중에 다시 읽기) 그 사이 프레임이 바뀔 수 있다.
/// </summary>
public sealed record CapturedPhoto(byte[] DisplayPng, BitmapSource RawFrame);
