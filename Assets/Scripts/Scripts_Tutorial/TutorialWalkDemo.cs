using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TutorialWalkDemo : MonoBehaviour
{
    [SerializeField] float startOffsetX = 250f;
    [SerializeField] float duration = 1.1666667f;
    [SerializeField] Sprite idleSprite;

    RectTransform rectTransform;
    Image image;
    Animator animator;
    Vector2 restingPosition;
    Coroutine movement;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        image = GetComponent<Image>();
        animator = GetComponent<Animator>();
        if (rectTransform != null)
            restingPosition = rectTransform.anchoredPosition;
    }

    void OnEnable()
    {
        if (rectTransform == null)
            rectTransform = GetComponent<RectTransform>();
        if (image == null)
            image = GetComponent<Image>();
        if (animator == null)
            animator = GetComponent<Animator>();
        if (rectTransform == null)
            return;

        if (animator != null)
        {
            animator.enabled = true;
            animator.Play("Base Layer.player_right_walk", 0, 0f);
        }

        if (movement != null)
            StopCoroutine(movement);
        movement = StartCoroutine(MoveAcross());
    }

    void OnDisable()
    {
        if (movement != null)
        {
            StopCoroutine(movement);
            movement = null;
        }
        if (rectTransform != null)
            rectTransform.anchoredPosition = restingPosition;
    }

    IEnumerator MoveAcross()
    {
        Vector2 start = restingPosition - Vector2.right * startOffsetX;
        Vector2 end = restingPosition + Vector2.right * startOffsetX;
        rectTransform.anchoredPosition = start;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            rectTransform.anchoredPosition = Vector2.Lerp(start, end, t);
            yield return null;
        }

        rectTransform.anchoredPosition = end;
        movement = null;
        if (animator != null)
            animator.enabled = false;
        if (image != null && idleSprite != null)
            image.sprite = idleSprite;
    }
}