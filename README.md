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
