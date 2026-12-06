## 백업 정보

- **한 줄 설명**: 제주 세계자동차박물관 "어린이 국제운전면허증 만들기" 키오스크 프로그램이에요. 쿠폰 넣기 → 이름 입력 → 사진 촬영·선택 → 면허증 카드 발급으로 이어지는 화면 흐름과, 설정 프로그램·설치 파일(MSI)까지 들어 있어요.
- **소속과 시기**: 주식회사 플로우랩 — 제주 세계자동차박물관 어린이 국제운전면허증 발급 키오스크. 커밋 기간 2026-09-21 ~ 2026-10-12.
- **내 기여**: 전체 커밋 46개 중 46개(작성자 `sharkputer`).
- **버전**: 태그 `v0.1.0`(화면 흐름·설치 확인용), `v0.2.0`(웹캠 연동·설정 프로그램·발급일 표시), `v0.3.0`(기록·사진 저장, 무입력 자동 복귀) — 모두 시험판이에요. 자세한 변경 내용은 `CHANGELOG.md`에 있어요.

### 주요 구성

| 위치 | 하는 일 |
|---|---|
| `src/kids_license/kids_license/` | 키오스크 본체(WPF, MVVM). 대기·쿠폰 넣기/인식/실패·이름 입력·사진 촬영/선택·발급 중·완료·인쇄 오류 화면 |
| `src/kids_license/kids_license.Core/` | 공용 라이브러리 — 카메라(웹캠·대체용 Mock), 로그, 설정, 데이터 보관 |
| `src/kids_license/kids_license_config/` | 설정 프로그램 — 카메라·화면·데이터 보관 등 설정 |
| `src/kids_license/installer/` | WiX 설치 패키지(MSI, x64) |
| `build-release.ps1` | 릴리스 빌드 스크립트 — self-contained win-x64 publish → 포터블 zip → MSI |
| `doc/` | 분석 정리, 개발 계획, 사용설명서, 다른 저장소(`kid-driver-license`)에서 넘겨받은 문서 |
| `tools/` | 촬영 카운트다운 GIF 생성·검증용 Python 스크립트 |

### 기술

- C# / WPF, .NET 10 (`net10.0-windows`), 솔루션 파일 `kids_license.slnx`
- CommunityToolkit.Mvvm 8.4.2, XamlAnimatedGif 2.3.2, FlashCap 1.12.0(웹캠 캡처)
- WiX Toolset 5.0.2(MSI 설치 파일)

### 빌드 메모

- 개발 실행: `src/kids_license/kids_license.slnx`를 Visual Studio로 열거나 `dotnet run --project src/kids_license/kids_license`
- 릴리스: 저장소 맨 위에서 `.\build-release.ps1` (필요한 것: .NET SDK, 처음 한 번 NuGet 복원용 인터넷)
- `v0.3.0` 기준으로 쿠폰 인식기·카드 프린터는 아직 연결 전이라 Mock 서비스로 동작해요(Enter 성공, Esc 실패).

### 백업 메모

- 원본 위치: `flowlabcorpDev/kids-license` (회사 GitHub 비공개 저장소)
- 백업일: 2026-12-06 — 브랜치(`master`)·태그(`v0.1.0`~`v0.3.0`)·전체 커밋 이력을 그대로 옮겼어요.
- 이력에서 뺀 파일: 없음. 원래부터 `doc/origin/`(회사 원본 자료)은 git에 넣지 않았어요(`.gitignore`).
- 공개 저장소예요(2026-12-06 공개). 공개 전에 전체 이력에서 비밀번호·키·접속 정보를 검사했고, 걸리는 값이 없어 그대로 공개했어요.

---

# kids-license

제주 세계자동차박물관 "어린이 국제운전면허증 만들기" 키오스크 앱 (flowlab).

## 폴더 구조

```
doc/
├── INDEX.md                     문서 전체 안내 — 여기서 시작
├── origin/                      회사 원본 자료 (읽기 전용, git 미포함 — 로컬 전용)
├── origin_목록.md                위 origin/ 안에 뭐가 있는지 목록 (git 포함, 내용은 로컬에만)
├── 분석정리/                     origin 분석 결과 2차 문서
├── 개발계획/                     코드 작성 계획 — 최신은 05_Figma기준_통합개발계획.md
└── kid-driver-license_인수/      자매 저장소(kid-driver-license) doc 병합분
src/
└── kids_license/                 WPF(.NET, net10.0-windows) 앱 소스
```

## 시작하기

1. `doc/INDEX.md`부터 읽고 전체 구조 파악
2. 디자인·개발 기준은 Figma 원본(`doc/분석정리/08_Figma원본분석.md`) 우선
3. 코드는 `src/kids_license/kids_license.slnx`를 Visual Studio로 열어서 빌드/실행
   (`dotnet run --project src/kids_license/kids_license`도 가능)

여러 세션이 동시에 작업할 수 있는 프로젝트입니다 — `CLAUDE.md`의 세션 역할 안내를 참고하세요.
