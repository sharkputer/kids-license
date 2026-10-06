using System.Diagnostics;
using System.Threading;

namespace kids_license.Core.Interop;

/// <summary>
/// 동시 실행 방지(FLOWLAB-175 §5) — 키오스크·설정 프로그램 둘 다 자기 자신 중복 실행을
/// 막고, 서로의 실행 여부를 확인하고, 설정 프로그램이 키오스크에 "정상 종료해 줘"를
/// 요청할 수 있어야 한다.
///
/// ■ "실행 중인지" 판단 방법 — 프로세스 이름 비교 대신 이름 있는 Mutex를 쓴 이유
///   (core-b6 지시): exe 파일 이름은 바뀔 수 있지만 커널 객체 이름은 코드에 박혀 있어
///   안 바뀐다. 각 프로그램이 뜨자마자 자기 이름의 Mutex를 만들어 프로세스가 사는 동안
///   들고 있다가, 종료하면(정상이든 강제 종료든) OS가 자동으로 그 핸들을 닫아 커널
///   객체가 사라진다. 그래서 "Mutex.TryOpenExisting이 찾아지는지"만으로 "그 프로그램이
///   지금 떠 있는지"를 알 수 있다 — Wait/Release로 소유권을 다투는 보통의 Mutex 용법과
///   달리 여기서는 "존재 자체"가 신호다(그래서 비정상 종료로 인한 Abandoned 예외 처리가
///   필요 없다).
///   이름에 세션 범위를 주지 않은 이유(Global\ 접두사 안 씀): 키오스크와 설정 프로그램은
///   항상 같은 로그인 세션(같은 데스크톱)에서 돈다는 전제라, 접두사 없는 기본(세션 범위)
///   이름으로 충분하고 Global\ 네임스페이스 권한 문제(일부 환경에서 UnauthorizedAccessException)를
///   피할 수 있다.
///
/// ■ "정상 종료해 줘" 요청 방법 — 전용 리스너 스레드 대신 WM_CLOSE
///   설정 프로그램이 키오스크 창을 Win32 FindWindow로 찾아 WM_CLOSE를 보낸다. WPF는 이걸
///   받으면 평소 창 닫기와 똑같은 경로(Window.Closing → Closed → 기본 ShutdownMode인
///   OnMainWindowClose면 Application.Exit)를 탄다 — 키오스크의 App.xaml.cs가 그 Exit에서
///   카메라를 닫으므로 "정상 종료 경로를 타는지"가 자동으로 보장된다. 이 방식을 고른 이유는
///   키오스크가 "닫아 달라는 신호"를 기다리는 백그라운드 스레드를 평생 띄워 둘 필요가 없어서다
///   — WM_CLOSE는 이미 모든 Win32 창이 받을 줄 아는 표준 메시지다.
///   응답이 없으면(창이 멈춰 있거나 느리면) 일정 시간 뒤 프로세스를 강제 종료한다.
/// </summary>
public static class SingleInstanceGuard
{
    public const string KioskMutexName = "kids_license_kiosk_running";
    public const string ConfigMutexName = "kids_license_config_running";

    /// <summary>키오스크 창 제목 — WM_CLOSE를 보낼 때 FindWindow로 찾는 기준.</summary>
    public const string KioskWindowTitle = "어린이 운전면허발급기";

    /// <summary>
    /// 이 이름의 Mutex를 새로 만들어 돌려준다(이미 떠 있으면 null). 돌려받은 Mutex는 앱이
    /// 사는 동안 어딘가(보통 App 필드)에 들고 있어야 한다 — 지역변수로 두면 GC가 거둬가면서
    /// 존재 신호가 너무 일찍 사라질 수 있다.
    /// </summary>
    public static Mutex? TryAcquire(string name)
    {
        if (Mutex.TryOpenExisting(name, out var existing))
        {
            existing.Dispose();
            return null;
        }

        return new Mutex(initiallyOwned: true, name);
    }

    public static bool IsRunning(string name)
    {
        if (!Mutex.TryOpenExisting(name, out var m)) return false;
        m.Dispose(); // 존재 확인용으로 연 핸들일 뿐, 이 프로세스가 계속 들고 있을 이유는 없다
        return true;
    }

    /// <summary>
    /// 키오스크 창에 WM_CLOSE를 보내고, timeout 안에 사라지면 true. 안 사라지면 프로세스를
    /// 강제 종료하고(카메라가 못 닫혔을 수 있다는 뜻 — 설정 프로그램이 카메라를 열기 전에
    /// 실패했을 가능성을 각오해야 함) 그 결과를 true/false로 돌려준다.
    /// </summary>
    public static bool RequestKioskClose(TimeSpan timeout)
    {
        var hwnd = NativeMethods.FindWindow(null, KioskWindowTitle);
        if (hwnd == IntPtr.Zero)
        {
            // 창은 안 보이는데 Mutex는 살아있는 애매한 상태(예: 시작 직후) — Mutex가
            // 사라질 때까지 그냥 기다려본다.
            Debug.WriteLine("[SingleInstanceGuard] 키오스크 창을 못 찾음 — Mutex 소멸만 대기");
        }
        else
        {
            NativeMethods.PostMessage(hwnd, NativeMethods.WM_CLOSE, 0, 0);
        }

        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (!IsRunning(KioskMutexName)) return true;
            Thread.Sleep(200);
        }

        if (!IsRunning(KioskMutexName)) return true;

        // 정상 종료가 시간 안에 안 끝났다 — 강제 종료. hwnd가 여전히 유효한지 다시 찾는다
        // (그 사이 창이 바뀌었을 수 있어서).
        Debug.WriteLine("[SingleInstanceGuard] 정상 종료 시간 초과 — 강제 종료 시도");
        hwnd = NativeMethods.FindWindow(null, KioskWindowTitle);
        if (hwnd != IntPtr.Zero)
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            try
            {
                using var process = Process.GetProcessById((int)pid);
                process.Kill();
                process.WaitForExit((int)TimeSpan.FromSeconds(5).TotalMilliseconds);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[SingleInstanceGuard] 강제 종료 실패 - {ex}");
            }
        }

        return !IsRunning(KioskMutexName);
    }
}
