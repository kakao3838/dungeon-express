using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class ChestScrollReward
{
    public MagicScrollData scroll;
    public int amount = 1;
}

// 마법 스크롤과 돈이 들어 있는 보물상자. Box Collider 2D + Is Trigger와 함께 배치하세요.
// 가까이 가서 F키를 누르면 열리고, 안에 든 돈과 스크롤을 얻습니다. (한 번만 열림)
public class TreasureChest : MonoBehaviour
{
    [Tooltip("상자마다 다른 고유 ID (예: chest_jungle_1_2). 연 상자를 기억하는 데 쓰니 정하면 바꾸지 마세요.")]
    public string chestId;

    [Header("내용물")]
    public int gold;
    public List<ChestScrollReward> scrolls = new List<ChestScrollReward>();

    [Header("보이는 것")]
    [Tooltip("플레이어가 가까이 있을 때만 보이는 'F' 안내 말풍선")]
    public GameObject promptRoot;
    public SpriteRenderer spriteRenderer;
    [Tooltip("열린 상자 그림 (없으면 어둡게만 표시)")]
    public Sprite openedSprite;

    private bool inRange;
    private bool opened;
    private PlayerWallet wallet;
    private PlayerScrolls scrollStore;

    void Start()
    {
        if (promptRoot != null) promptRoot.SetActive(false);
        if (string.IsNullOrEmpty(chestId))
            Debug.LogWarning("[TreasureChest] chestId가 비어 있어서, 다시 들어오면 상자가 다시 열려요.", this);
        RefreshOpenedState();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        inRange = true;
        wallet = other.GetComponentInParent<PlayerWallet>();
        scrollStore = other.GetComponentInParent<PlayerScrolls>();
        RefreshOpenedState();
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        inRange = false;
        if (promptRoot != null) promptRoot.SetActive(false);
    }

    void Update()
    {
        bool canOpen = inRange && !opened
            && !SaveSlotWindow.BlocksGameplayInput
            && !GamePause.IsPaused
            && !(NPCDialogueMenu.Instance != null && NPCDialogueMenu.Instance.IsOpen);

        if (promptRoot != null && promptRoot.activeSelf != canOpen) promptRoot.SetActive(canOpen);
        if (!canOpen) return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.fKey.wasPressedThisFrame) Open();
    }

    void Open()
    {
        bool hasScrolls = scrolls != null && scrolls.Count > 0;
        if (hasScrolls && scrollStore == null)
        {
            Debug.LogWarning("[TreasureChest] Player에 PlayerScrolls 컴포넌트가 없어서 열 수 없어요.", this);
            return;
        }
        if (gold > 0 && wallet == null)
        {
            Debug.LogWarning("[TreasureChest] Player에 PlayerWallet 컴포넌트가 없어서 열 수 없어요.", this);
            return;
        }

        if (gold > 0)
        {
            wallet.AddGold(gold);
            PickupNotice.Show("+ " + gold.ToString("N0") + " 골드");
        }

        if (hasScrolls)
        {
            foreach (var reward in scrolls)
            {
                if (reward.scroll == null || reward.amount <= 0) continue;
                scrollStore.Add(reward.scroll, reward.amount);
                string times = reward.amount > 1 ? " x" + reward.amount : "";
                PickupNotice.Show("+ " + reward.scroll.scrollName + times);
            }
        }

        opened = true;
        if (scrollStore != null) scrollStore.MarkChestOpened(chestId);
        ApplyOpenedVisual();
    }

    // 이미 연 상자면 열린 모습으로 보이게 (씬에 다시 들어왔을 때)
    void RefreshOpenedState()
    {
        if (opened) return;
        if (scrollStore == null) scrollStore = FindFirstObjectByType<PlayerScrolls>();
        if (scrollStore != null && scrollStore.HasOpenedChest(chestId))
        {
            opened = true;
            ApplyOpenedVisual();
        }
    }

    void ApplyOpenedVisual()
    {
        if (promptRoot != null) promptRoot.SetActive(false);
        if (spriteRenderer == null) return;
        if (openedSprite != null) spriteRenderer.sprite = openedSprite;
        else spriteRenderer.color = new Color(0.5f, 0.5f, 0.5f, 1f);
    }
}