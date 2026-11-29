using System.Collections;
using UnityEngine;

// 공격이 맞았을 때의 타격감: 아주 짧은 순간 정지(히트 스톱)와 화면 흔들림.
// 씬에 배치하지 않아도 처음 쓸 때 자동으로 만들어집니다.
public class HitFeedback : MonoBehaviour
{
    private const float StopDuration = 0.05f;   // 실제 시간 기준(초)
    private const float StopTimeScale = 0.05f;
    private const float ShakeStrength = 0.09f;  // 월드 단위
    private const float ShakeDuration = 0.12f;

    private static HitFeedback instance;
    private Coroutine stopRoutine;

    public static void Impact()
    {
        if (GamePause.IsPaused) return;

        if (instance == null)
        {
            var go = new GameObject("HitFeedback");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HitFeedback>();
        }

        if (CameraFollow.Instance != null) CameraFollow.Instance.Shake(ShakeStrength, ShakeDuration);

        if (instance.stopRoutine != null) instance.StopCoroutine(instance.stopRoutine);
        instance.stopRoutine = instance.StartCoroutine(instance.HitStop());
    }

    IEnumerator HitStop()
    {
        Time.timeScale = StopTimeScale;
        yield return new WaitForSecondsRealtime(StopDuration);
        // 그 사이에 창이 열려 게임이 멈췄으면 GamePause가 시간을 관리하므로 건드리지 않음
        if (!GamePause.IsPaused) Time.timeScale = 1f;
        stopRoutine = null;
    }
}
