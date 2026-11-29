using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 효과음 재생 담당. 첫 씬이 뜰 때 자동으로 만들어지고 씬이 바뀌어도 유지됩니다.
// 게임 코드에서는 AudioManager.Play(Sfx.Jump)처럼 부르면 됩니다.
// UI 버튼 클릭 소리와 의뢰 접수 소리는 여기서 알아서 냅니다.
public class AudioManager : MonoBehaviour
{
    private const string LibraryPath = "SfxLibrary";
    private const int VoiceCount = 8;
    private const float SameSoundGap = 0.05f; // 같은 소리가 한꺼번에 겹쳐 나지 않게 하는 최소 간격(초)

    private static AudioManager instance;

    private SfxLibrary library;
    private AudioSource[] voices;
    private int nextVoice;
    private readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private QuestManager subscribedQuests;
    private AudioListener ownListener;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;

        var found = Resources.Load<SfxLibrary>(LibraryPath);
        if (found == null)
        {
            Debug.LogWarning("[AudioManager] Resources/" + LibraryPath + " 에셋을 찾을 수 없어 효과음 없이 실행합니다.");
            return;
        }

        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AudioManager>();
        instance.Build(found);
    }

    public static void Play(Sfx id)
    {
        if (instance != null) instance.PlayInternal(id);
    }

    private void Build(SfxLibrary source)
    {
        library = source;
        voices = new AudioSource[VoiceCount];
        for (int i = 0; i < VoiceCount; i++)
        {
            var voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.outputAudioMixerGroup = library.output;
            voices[i] = voice;
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        ApplySavedVolumes();
        EnsureListener();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (subscribedQuests != null) subscribedQuests.OnQuestStarted -= OnQuestStarted;
        if (instance == this) instance = null;
    }

    private void PlayInternal(Sfx id)
    {
        var entry = library.Find(id);
        if (entry == null || entry.clip == null) return;

        float now = Time.unscaledTime;
        float last;
        if (lastPlayed.TryGetValue(id, out last) && now - last < SameSoundGap) return;
        lastPlayed[id] = now;

        var voice = voices[nextVoice];
        nextVoice = (nextVoice + 1) % voices.Length;
        voice.pitch = 1f + Random.Range(-entry.pitchVariation, entry.pitchVariation);
        voice.PlayOneShot(entry.clip, entry.volume);
    }

    // 설정창(AudioSettingsManager)은 열었을 때만 음량을 적용하므로, 게임 시작 때 저장된 값을 먼저 적용
    private void ApplySavedVolumes()
    {
        if (library.output == null) return;
        AudioMixer mixer = library.output.audioMixer;
        Apply(mixer, "MasterVolume", 100f);
        Apply(mixer, "BGMVolume", 80f);
        Apply(mixer, "SFXVolume", 80f);
    }

    private static void Apply(AudioMixer mixer, string name, float fallback)
    {
        float normalized = Mathf.Clamp01(PlayerPrefs.GetFloat(name, fallback) / 100f);
        mixer.SetFloat(name, normalized <= 0f ? -80f : Mathf.Log10(normalized) * 20f);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureListener();
    }

    // 소리를 들으려면 AudioListener가 하나 필요함. 씬에 없으면 여기 것을 켜고, 있으면 끔
    private void EnsureListener()
    {
        bool sceneHasListener = false;
        foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (listener != ownListener && listener.enabled) sceneHasListener = true;
        }

        if (!sceneHasListener && ownListener == null) ownListener = gameObject.AddComponent<AudioListener>();
        if (ownListener != null) ownListener.enabled = !sceneHasListener;
    }

    private void Update()
    {
        SubscribeQuests();
        PlayUiClick();
    }

    private void SubscribeQuests()
    {
        var quests = QuestManager.Instance;
        if (quests == subscribedQuests) return;

        if (subscribedQuests != null) subscribedQuests.OnQuestStarted -= OnQuestStarted;
        subscribedQuests = quests;
        if (subscribedQuests != null) subscribedQuests.OnQuestStarted += OnQuestStarted;
    }

    private void OnQuestStarted(QuestData quest)
    {
        PlayInternal(Sfx.QuestAccept);
    }

    // 마우스를 누른 곳의 맨 위 UI가 눌 수 있는 버튼이면 클릭 소리
    private void PlayUiClick()
    {
        var mouse = Mouse.current;
        var events = EventSystem.current;
        if (mouse == null || events == null || !mouse.leftButton.wasPressedThisFrame) return;

        var pointer = new PointerEventData(events) { position = mouse.position.ReadValue() };
        uiHits.Clear();
        events.RaycastAll(pointer, uiHits);
        if (uiHits.Count == 0) return;

        var button = uiHits[0].gameObject.GetComponentInParent<Button>();
        if (button != null && button.IsInteractable()) PlayInternal(Sfx.UiClick);
    }
}
