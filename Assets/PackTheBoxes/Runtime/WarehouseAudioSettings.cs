using System;
using UnityEngine;
using UnityEngine.Audio;

namespace PackTheBoxes
{
    public enum WarehouseSound : byte
    {
        Hover, Click, Pickup, Slot, Charge, CancelCharge, Throw, Cardboard, Tape, Reopen,
        Dispatch, WrongDispatch, Quota, ClockWarning, ClockTick, Step, Run, Land,
        Punch, PunchHit, ImpactHard, ImpactSoft, ImpactFragile, Intake, Reroll, Purchase, Failed, Belt
    }

    [CreateAssetMenu(menuName = "Pack the Boxes/Audio")]
    public sealed class WarehouseAudioSettings : ScriptableObject
    {
        [Serializable]
        public sealed class Cue
        {
            public WarehouseSound sound;
            public AudioClip[] clips = Array.Empty<AudioClip>();
            [Range(0f, 1f)] public float volume = .6f;
            [Range(0f, .25f)] public float pitchVariation = .04f;
        }

        public AudioMixerGroup music;
        public AudioMixerGroup ui;
        public AudioMixerGroup sfx;
        public AudioMixerGroup ambience;
        public AudioClip menuLoop;
        [Min(1f)] public float menuBpm = 120f;
        public float menuBeatOffsetSeconds;
        public AudioClip workLoop;
        public AudioClip warehouseLoop;
        [Range(0f, 1f)] public float musicVolume = .38f;
        [Range(0f, 1f)] public float ambienceVolume = .19f;
        [Min(.05f)] public float fadeSeconds = 1.1f;
        public Cue[] cues = Array.Empty<Cue>();
    }
}
