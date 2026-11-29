using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieDice
{
    [Serializable]
    public class SoundEntry
    {
        public SoundId id;
        [Tooltip("여러 개면 무작위로 하나 재생")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("재생마다 무작위 음높이 (최소, 최대)")]
        public Vector2 pitch = new Vector2(0.94f, 1.06f);
        [Tooltip("이 거리(m)에서 소리가 사라진다 (3D)")]
        [Min(1f)] public float maxDistance = 30f;
    }

    [Serializable]
    public class MusicEntry
    {
        public MusicMood mood;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.7f;
    }

    /// <summary>
    /// 효과음 / 배경음 목록. Setup Window 가 Art/Audio 폴더의 파일 이름으로 자동 채운다.
    /// 에셋 스토어 사운드로 바꾸려면 해당 SoundId 의 clips 에 넣기만 하면 된다.
    /// </summary>
    [CreateAssetMenu(menuName = "ZombieDice/Audio Library", fileName = "AudioLibrary")]
    public class AudioLibrary : ScriptableObject
    {
        [SerializeField] private List<SoundEntry> sounds = new List<SoundEntry>();
        [SerializeField] private List<MusicEntry> music = new List<MusicEntry>();
        [Tooltip("항상 깔리는 환경음 (바람, 먼 도시 소음)")]
        [SerializeField] private AudioClip ambience;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.35f;

        private Dictionary<SoundId, SoundEntry> map;

        public AudioClip Ambience => ambience;
        public float AmbienceVolume => ambienceVolume;

        public SoundEntry Get(SoundId id)
        {
            if (map == null)
            {
                map = new Dictionary<SoundId, SoundEntry>();
                foreach (var s in sounds) if (s != null) map[s.id] = s;
            }
            return map.TryGetValue(id, out var e) ? e : null;
        }

        public MusicEntry GetMusic(MusicMood mood)
        {
            foreach (var m in music) if (m != null && m.mood == mood) return m;
            return null;
        }

        private void OnValidate() => map = null;
    }
}
