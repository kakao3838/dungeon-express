using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
public class DungeonReturnPortal : MonoBehaviour
{
    private static bool returning;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (returning || GamePause.IsPaused || MenuManager.IsMenuOpen ||
            TutorialManager.InputLocked || SaveSlotWindow.BlocksGameplayInput)
            return;

        Rigidbody2D body = other.attachedRigidbody;
        if (body == null || !body.CompareTag("Player")) return;

        ReturnToOffice(SaveFlowCoordinator.OfficeScene);
    }

    public static void ReturnToOffice(string sceneName)
    {
        if (returning) return;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"Cannot return to office. Scene '{sceneName}' is missing from the build.");
            return;
        }

        returning = true;
        SceneManager.sceneLoaded += PlacePlayer;
        AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
        {
            SceneManager.sceneLoaded -= PlacePlayer;
            returning = false;
        }

        void PlacePlayer(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != sceneName) return;
            SceneManager.sceneLoaded -= PlacePlayer;
            returning = false;
            var player = PersistentPlayer.Instance != null
                ? PersistentPlayer.Instance.GetComponent<PlayerController>()
                : FindFirstObjectByType<PlayerController>();
            if (player == null) return;

            string checkpointId = SaveCheckpointState.SceneName == sceneName
                ? SaveCheckpointState.CheckpointId
                : string.Empty;
            DeathManager.FindRespawnPosition(player, sceneName, checkpointId, out Vector3 position);
            player.transform.position = position;
            var body = player.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.position = position;
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }
            Physics2D.SyncTransforms();
            CameraFollow.Instance?.SnapToTarget();
        }
    }
}
