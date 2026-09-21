# 07. GIF 재생 PoC 결과

> `06_GIF재생_PoC계획.md` 기준 실행 결과. Waiting 화면 1개만 대상(나머지 9개 화면·상태 머신
> 연결·Mock 하드웨어는 이번 범위 아님). PoC 코드는 임시/실험용 — 마일스톤 3 본작업 때 정식 구조로
> 다시 작성할 것(`Assets/gif/`, `Colors.xaml`/`Styles.xaml` 등).

## 1. 라이브러리 — `XamlAnimatedGif 2.3.2`, .NET 10에서 됨

- 최초 시도한 `XamlAnimatedGif`(다운로드 수 440만, `WpfAnimatedGif`보다 최신 API)를 그대로 씀 —
  대체 라이브러리(`WpfAnimatedGif`) 검토까지 갈 필요는 없었음.
- `dotnet add package XamlAnimatedGif --version 2.3.2` → `net10.0-windows`에서 설치·빌드 모두
  문제없음(Debug/Release 둘 다 빌드 성공, 경고 0개).

## 2. 겪은 문제 — pack URI 스킴, 해결됨

- **1차 시도 실패**: `gif:AnimationBehavior.SourceUri="/Assets/파일.gif"`(선행 슬래시) → 빌드·실행은
  되지만 화면이 흰색만 나옴. 원인: 선행 슬래시가 있는 상대 URI는 WPF에서
  `pack://application:,,,/`(어셈블리에 `Resource`로 임베드된 파일) 스킴으로 해석되는데, 이 GIF는
  `Content`(빌드 출력 폴더에 실제 디스크 파일로 복사되는 방식)라 스킴이 안 맞았음.
- **해결**: `pack://siteoforigin:,,,/Assets/파일.gif` (실행 파일 기준 디스크의 실제 파일을 가리키는
  스킴)로 변경 → 정상 렌더링.
- **검증 중 다른 함정**: WPF는 하드웨어 가속 렌더링이라 `PrintWindow` API(다른 창에 가려진 상태의
  캡처)로는 GIF 영역이 항상 흰 화면으로 나옴 — 이게 "GIF가 안 뜬다"는 오진단을 한 번 유발했다.
  실제 확인은 창을 빈 화면 영역으로 옮긴 뒤 일반 `CopyFromScreen`으로 캡처해야 정확했음.

## 3. 됐다 — 반복 재생·버튼 클릭 둘 다 확인

- **반복 재생**: 1.2초 간격으로 2번 캡처해 MD5 해시가 다름을 확인, 픽셀 diff(3px 간격 샘플링)로
  화면 전체(배경 장식 블롭 등)에 걸쳐 변화가 있음을 확인 — GIF가 정지 이미지가 아니라 실제로
  프레임이 넘어가고 있음.
- **버튼 클릭**: START 버튼이 GIF 배경 위에서 정상적으로 클릭 이벤트를 받음(GIF가 히트테스트를
  가로채지 않음) — `System.Windows.Automation`으로 버튼 `Invoke` 호출 → 상태 텍스트가
  `Waiting` → `CouponInsert`로 정상 전이되는 것을 UI Automation으로 직접 읽어 확인.
  (마우스 좌표 클릭 시뮬레이션은 다른 세션이 쓰던 Visual Studio가 포그라운드를 계속 가져가서
  실패했음 — UI Automation Invoke로 전환해 다른 세션 창을 건드리지 않고 검증.)
- **사소한 문제**: 초기 로딩 지연은 체감 안 됨(즉시 재생 시작). 별도 XAML 속성 추가 요구 없이
  `AnimationBehavior.SourceUri` 하나로 충분.

## 4. 성능 — CPU 사용량이 예상보다 높음, 주의 필요

| 빌드 | WorkingSet | CPU(1코어=100%, 3초 측정) |
|---|---|---|
| Debug | ~135~144MB | 약 92% |
| Release | ~130MB | 약 108% |

- 메모리는 문제없는 수준(배포 대상 8GB RAM 기준 여유 충분).
- **CPU는 화면 1개, GIF 1개 재생만으로 논리 코어 1개를 거의 다 씀** — Debug/Release 차이가
  거의 없어서 빌드 모드 문제가 아니라 GIF 디코딩·1920×1080 프레임 렌더링 자체의 비용으로 보임
  (92프레임/2.76초 ≈ 초당 33프레임을 계속 디코딩).
- 배포 대상 PC(i3-10105, **4코어 8스레드**) 기준으로는 전체 CPU의 약 1/8(≈12%) 수준이라
  당장 시스템이 멈추는 수준은 아니지만, 무인 키오스크는 하루 종일 이 화면을 계속 띄워둘 수 있고
  하드웨어 통신(쿠폰인식기·프린터) 등 다른 작업과 CPU를 나눠 써야 한다는 점을 고려하면
  "가볍다"고 말하기는 어려운 수치다.

## 5. 핵심 코드

**csproj**(원본은 안 건드리고 Link로만 포함):
```xml
<PackageReference Include="XamlAnimatedGif" Version="2.3.2" />

<ItemGroup>
  <Content Include="..\..\..\doc\origin\naver_works\디자인\gif+cta\m01_intro.gif"
           Link="Assets\test_m01_intro.gif" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

**MainWindow.xaml**:
```xml
<Window xmlns:gif="https://github.com/XamlAnimatedGif/XamlAnimatedGif" ...>
  <Grid>
    <Image gif:AnimationBehavior.SourceUri="pack://siteoforigin:,,,/Assets/test_m01_intro.gif"
           Stretch="Uniform"/>
    <StackPanel HorizontalAlignment="Center" VerticalAlignment="Center">
      <TextBlock Text="{Binding CurrentState}" .../>
      <Button Content="START" Command="{Binding NextCommand}" Click="StartButton_Click"
              Background="#FFDB32" FontWeight="Bold" Padding="32,12"/>
    </StackPanel>
  </Grid>
</Window>
```

## 6. 최종 판단

**동작은 확인됐지만, CPU 사용량 때문에 "그대로 9개 화면 전부 확장"은 조건부로 권장한다.**
기능적으로는 막힘 없이 됐고(재생·클릭 둘 다 정상), 이번 PoC 목적(XamlAnimatedGif가 .NET 10에서
되는지)은 통과했다. 다만 화면 1개만으로 논리 코어 1개를 거의 다 쓰는 수치는 무인 키오스크의
장시간 구동 특성상 무시하기엔 크다 — 마일스톤 3 착수 전에 **실제 배포 PC(i3-10105)에서 같은
측정을 재현**하거나, 프레임레이트/해상도를 낮추는 최적화 여지를 먼저 확인하는 걸 권장한다.
"안 된다"는 결론은 아니지만 "그냥 확장"보다는 "확인 하나 더 거치고 확장"이 정직한 결론이다.
