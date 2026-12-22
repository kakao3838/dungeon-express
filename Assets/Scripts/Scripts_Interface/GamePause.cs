using System.Collections.Generic;
using UnityEngine;

// 대화창, 결과창처럼 게임을 멈춰야 하는 UI가 함께 쓰는 정지 처리입니다.
// Push()로 멈추고 Pop()으로 풉니다. 창이 여러 개 겹쳐도 마지막 창이 닫힐 때 한 번만 풀립니다.
// 시간이 멈춰도 Update의 입력 처리는 계속 돌아서, 플레이어 조작 스크립트도 같이 꺼둡니다.
public static class GamePause
{
    private static int holders = 0;
    private static float prevTimeScale = 1f;
    private static readonly List<Behaviour> disabledInputs = new List<Behaviour>();

    public static bool IsPaused => holders > 0;

    // 에디터에서 도메인 리로드를 끈 경우에도 이전 플레이의 값이 남지 않게 초기화
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        holders = 0;
        prevTimeScale = 1f;
        disabledInputs.Clear();
    }

    public static void Push() => Push(preservePlayerMotion: false);

    public static void Push(bool preservePlayerMotion)
    {
        holders++;
        if (holders > 1) return;

        // 타격 순간 정지(HitFeedback)로 느려진 값을 저장하면 창을 닫은 뒤에도 느린 채로 남으므로 1 미만은 1로 봄
        prevTimeScale = Time.timeScale >= 1f ? Time.timeScale : 1f;
        Time.timeScale = 0f;

        disabledInputs.Clear();
        var player = Object.FindFirstObjectByType<PlayerController>();
        // 맵 전환 시 첫 물리 프레임에 사용할 이동 입력과 점프 유지 상태 보존
        if (!preservePlayerMotion && player != null) player.StopForMenu();
        DisableIfEnabled(player);
        DisableIfEnabled(Object.FindFirstObjectByType<PlayerAttack>());
        DisableIfEnabled(Object.FindFirstObjectByType<PlayerVineClimb>());
    }

    public static void Pop()
    {
        if (holders == 0) return;
        holders--;
        if (holders > 0) return;

        Time.timeScale = prevTimeScale;

        // 원래 켜져 있던 것만 다시 켬 (플레이어가 죽어서 꺼진 상태 등은 그대로 둠)
        foreach (var b in disabledInputs)
        {
            if (b != null) b.enabled = true;
        }
        disabledInputs.Clear();
    }

    static void DisableIfEnabled(Behaviour b)
    {
        if (b == null || !b.enabled) return;
        b.enabled = false;
        disabledInputs.Add(b);
    }
}
