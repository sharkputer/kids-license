# 배경 에셋 11장 (버튼제거버전, 2026-09-16 export)

- 출처: Figma 파일 `HURYNVYDRKdajt6X3b0zHv`, Section "PC(1920×1080)" > "버튼제거버전"
  (`08_Figma원본분석.md` §6-1 참고)
- 추출 방법: `mcp__figma__get_screenshot`(maxDimension=1920, 프레임 자체가 1920×1080이라 실제로는
  네이티브 해상도 그대로 렌더링됨 — 업/다운스케일 없음), PNG.
- 각 프레임은 배경·문구·일러스트만 있고 인터랙티브 버튼·키보드 개별 키 라벨은 빠져 있음(코드로
  구현할 부분). 상세는 `05_Figma기준_통합개발계획.md` §4 "화면(View)별 고정 배경 vs 동적 오버레이" 참고.
- NameInput은 한/영 배경 구분이 없어 공용 1장(`07_NameInput.png`)뿐 — 키보드 낱자가 원래 빈칸이라
  언어별 배경 차이가 없음.

## 파일 목록 (View 매핑)

| 파일 | View | Figma 프레임(버튼제거버전) |
|---|---|---|
| 01_Waiting.png | Waiting | `19:5811` m01_intro |
| 02_CouponInsert.png | CouponInsert | `19:5852` m02_coupon |
| 03_CouponFail.png | CouponFail | `19:5890` m02-1_coupon-error |
| 04_CouponAccepted.png | CouponAccepted | `19:5930` m03_confirmed |
| 05_PhotoCapture_Ready.png | PhotoCapture(준비) | `19:5969` m04_ready |
| 06_PhotoCapture_Photo.png | PhotoCapture(촬영/카운트) | `19:6002` m05_photo |
| 07_NameInput.png | NameInput(공용, kr/en 동일) | `19:6026` m06_name |
| 08_PhotoSelect.png | PhotoSelect | `19:6081` m07_select |
| 09_Issuing.png | Issuing | `19:6129` m08_print |
| 10_PrintError.png | PrintError | `19:6182` m08-1_print-error |
| 11_Complete.png | Complete | `19:6204` m09_end |

## 주의

- 이 폴더는 **작업용 스테이징 위치**다. 실제 WPF 프로젝트(`src/kids_license/`)의 Assets 폴더
  구조·리소스 등록 방식은 코드 작업 세션에서 결정할 것 — 이 폴더 파일을 그대로 복사해서 쓰면 됨.
- Figma는 세션 중에도 계속 편집되는 살아있는 소스다(`08_Figma원본분석.md` §6-10 참고). 디자인이
  더 바뀌면 재추출 필요.
- `doc/origin/`은 이 작업과 무관하게 건드리지 않았음.
