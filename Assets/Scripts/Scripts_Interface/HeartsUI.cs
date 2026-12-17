using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class HeartsUI : MonoBehaviour
{
    [Header("연결")]
    public PlayerHealth playerHealth;
    public Image heartIconPrefab;   // 하트 한 칸짜리 UI Image 프리팹
    public Transform heartsContainer; // Horizontal Layout Group이 붙은 부모 오브젝트

    [Header("스프라이트 (나중에 실제 하트 이미지가 생기면 여기만 교체하세요)")]
    public Sprite fullHeartSprite;  // 비워두면 기본 원형 스프라이트 그대로 사용됩니다
    public Sprite emptyHeartSprite;

    private readonly List<Image> heartIcons = new List<Image>();

    void Awake()
    {
        // 씬이 바뀌어도(Player는 DontDestroyOnLoad로 유지됨) 자동으로 연결되도록 함
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
        }
    }

    void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += UpdateDisplay;
        }
    }

    void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= UpdateDisplay;
        }
    }

    void Start()
    {
        // Awake 때 Player가 아직 없었다면(씬 단독 테스트 등) 여기서 한 번 더 찾아서 연결
        if (playerHealth == null)
        {
            playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerHealth != null) playerHealth.OnHealthChanged += UpdateDisplay;
        }

        if (playerHealth == null) return;
        BuildHearts(playerHealth.maxHearts);
        UpdateDisplay(playerHealth.CurrentHearts, playerHealth.maxHearts);
    }

    // 하트 개수(max)만큼 아이콘을 새로 생성
    void BuildHearts(int max)
    {
        foreach (Transform child in heartsContainer)
        {
            Destroy(child.gameObject);
        }
        heartIcons.Clear();

        for (int i = 0; i < max; i++)
        {
            Image icon = Instantiate(heartIconPrefab, heartsContainer);
            heartIcons.Add(icon);
        }
    }

    void UpdateDisplay(int current, int max)
    {
        if (heartsContainer == null || heartIconPrefab == null) return;

        if (heartIcons.Count != max)
            BuildHearts(max);

        for (int i = 0; i < heartIcons.Count; i++)
        {
            bool filled = i < current;
            heartIcons[i].gameObject.SetActive(true);

            Sprite sprite = filled ? fullHeartSprite : emptyHeartSprite;
            if (sprite != null)
                heartIcons[i].sprite = sprite;

            heartIcons[i].color = Color.white;
        }
    }
}