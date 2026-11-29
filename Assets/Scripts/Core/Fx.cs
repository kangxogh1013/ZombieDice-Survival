using System;
using UnityEngine;

namespace ZombieDice
{
    // 효과음 종류. 이름 = Art/Audio/SFX 의 파일 접두어 (예: Footstep_0.wav)
    public enum SoundId
    {
        None,
        Footstep, Land, Swing, Push, HitFlesh, HitHead, HitWall, HitMetal,
        ShotRevolver, ShotShotgun, ShotRifle, ShotSmg, DryFire, ReloadShell, ReloadMag, ShotgunPump,
        DoorHit, DoorBreak, DoorOpen, DoorLocked, MetalDoorPry,
        ZombieGroan, ZombieAttack, ZombieDeath, ZombieScream, HumanShout, HumanDeath,
        PlayerHurt, PlayerBite, Heartbeat,
        Explosion, FireLoop, GlassBreak, CanClatter,
        Pickup, Eat, Bandage, Craft,
        UIClick, UIOpen, DiceRoll, DiceSuccess, DiceFail, LevelUp,
        Siren, TvStatic, RadioStatic, NewsJingle, DistantScream
    }

    // 파티클 / 데칼 종류
    public enum EffectId { None, MuzzleFlash, Blood, BloodPool, Impact, Sparks, Explosion, Fire, GlassShards, Dust }

    // 배경음 분위기
    public enum MusicMood { None, Title, Explore, Night, Combat, Ending }

    /// <summary>
    /// 연출 요청 허브 (소리, 이펙트, 화면 흔들림, 피격 연출).
    /// 게임 로직은 Fx.Play / Fx.Spawn 만 호출하고, 실제 재생은 AudioService / EffectsService / CameraFx 가 구독해서 처리한다.
    /// 구독자가 없어도(서비스가 씬에 없어도) 에러 없이 무시된다.
    /// </summary>
    public static class Fx
    {
        public static event Action<SoundId, Vector3, float> SoundAt;     // 3D 위치 재생
        public static event Action<SoundId, float> Sound2D;               // 화면 소리 (UI, 플레이어 몸)
        public static event Action<EffectId, Vector3, Vector3> EffectAt;  // (종류, 위치, 법선)
        public static event Action<float, float> ShakeRequested;          // (세기, 시간)
        public static event Action<float> PlayerHurt;                     // 피격 세기 0~1
        public static event Action<bool> HitConfirmed;                    // 적 명중 (true = 머리)
        public static event Action<MusicMood> MusicRequested;             // 강제 분위기 (타이틀, 엔딩)
        public static event Action<SoundId, Vector3, float> LoopAt;       // (종류, 위치, 지속 시간) 불길 등

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SoundAt = null;
            Sound2D = null;
            EffectAt = null;
            ShakeRequested = null;
            PlayerHurt = null;
            HitConfirmed = null;
            MusicRequested = null;
            LoopAt = null;
        }

        public static void Play(SoundId id, Vector3 position, float volume = 1f)
        {
            if (id != SoundId.None) SoundAt?.Invoke(id, position, volume);
        }

        public static void Play2D(SoundId id, float volume = 1f)
        {
            if (id != SoundId.None) Sound2D?.Invoke(id, volume);
        }

        /// <summary>지속 시간 동안 반복 재생 (불길 소리 등)</summary>
        public static void PlayLoop(SoundId id, Vector3 position, float duration)
        {
            if (id != SoundId.None && duration > 0f) LoopAt?.Invoke(id, position, duration);
        }

        public static void Spawn(EffectId id, Vector3 position, Vector3 normal)
        {
            if (id != EffectId.None) EffectAt?.Invoke(id, position, normal);
        }

        public static void Spawn(EffectId id, Vector3 position) => Spawn(id, position, Vector3.up);

        public static void Shake(float strength, float duration) => ShakeRequested?.Invoke(strength, duration);
        public static void Hurt(float severity) => PlayerHurt?.Invoke(Mathf.Clamp01(severity));
        public static void ConfirmHit(bool head) => HitConfirmed?.Invoke(head);
        public static void RequestMusic(MusicMood mood) => MusicRequested?.Invoke(mood);
    }
}
