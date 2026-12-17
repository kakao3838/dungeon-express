using UnityEngine;
using UnityEngine.SceneManagement;

public static class JungleCameraBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Initialize()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "JungleDungeonScene") return;

        // Camera.main은 막 사라지는 이전 씬의 카메라를 가리킬 수 있어서(같은 씬을 다시 불러올 때 등)
        // 방금 열린 씬 안의 메인 카메라를 직접 찾음
        Camera mainCamera = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera candidate in root.GetComponentsInChildren<Camera>(true))
            {
                if (!candidate.CompareTag("MainCamera")) continue;
                mainCamera = candidate;
                break;
            }
            if (mainCamera != null) break;
        }
        if (mainCamera == null) return;

        if (mainCamera.GetComponent<CameraFollow>() == null)
        {
            mainCamera.gameObject.AddComponent<CameraFollow>();
        }
    }
}
