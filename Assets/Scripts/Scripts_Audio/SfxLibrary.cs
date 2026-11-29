using System;
using UnityEngine;
using UnityEngine.Audio;

// 효과음 종류. 새로 추가할 때는 맨 아래에 붙이세요 (순서가 바뀌면 SfxLibrary 설정이 어긋남)
public enum Sfx
{
    Jump,
    Land,
    Swing,
    Hit,
    Hurt,
    Death,
    Pickup,
    UiClick,
    QuestAccept,
    Save
}

// 효과음 파일 목록 (Assets/Resources/SfxLibrary.asset).
// 더 좋은 음원이 생기면 이 에셋의 Clip만 바꾸면 됩니다.
public class SfxLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public Sfx id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("재생할 때마다 음높이를 이 비율만큼 무작위로 바꿔 반복감을 줄임")]
        [Range(0f, 0.2f)] public float pitchVariation;
    }

    [Tooltip("설정창의 효과음 음량이 적용되는 믹서 그룹 (GameAudioMixer의 SFX)")]
    public AudioMixerGroup output;
    public Entry[] entries;

    public Entry Find(Sfx id)
    {
        if (entries == null) return null;
        foreach (var entry in entries)
        {
            if (entry != null && entry.id == id) return entry;
        }
        return null;
    }
}
