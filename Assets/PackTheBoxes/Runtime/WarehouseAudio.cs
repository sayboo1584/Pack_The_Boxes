using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace PackTheBoxes
{
    internal sealed class WarehouseAudio : MonoBehaviour
    {
        private const float HearingDistance = 24f;
        private const int VoiceCount = 12;
        private readonly System.Random variation = new();
        private readonly Dictionary<WarehouseSound, WarehouseAudioSettings.Cue> cues = new();
        private readonly AudioSource[] tracks = new AudioSource[2];
        private readonly Voice[] voices = new Voice[VoiceCount];

        private struct Voice
        {
            internal AudioSource Source;
            internal float Strength;
        }

        private const string MusicPreference = "PackTheBoxes.Audio.Music";
        private const string AmbiencePreference = "PackTheBoxes.Audio.Ambience";
        private const string EffectsPreference = "PackTheBoxes.Audio.Effects";
        internal float EffectsLevel { get; private set; } = 1f;
        internal float MusicLevel { get; private set; } = 1f;
        internal float AmbienceLevel { get; private set; } = 1f;

        internal void SetMusicLevel(float value)
        {
            MusicLevel = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MusicPreference, MusicLevel);
        }

        internal void SetAmbienceLevel(float value)
        {
            AmbienceLevel = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(AmbiencePreference, AmbienceLevel);
        }

        internal void SetEffectsLevel(float value)
        {
            EffectsLevel = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(EffectsPreference, EffectsLevel);
            ApplyEffectsLevel();
        }

        private void ApplyEffectsLevel()
        {
            if (ui != null) ui.volume = EffectsLevel;
            if (local != null) local.volume = EffectsLevel;
            for (int i = 0; i < voices.Length; i++)
                if (voices[i].Source != null)
                    voices[i].Source.volume = EffectsLevel;
        }

        internal void SaveLevels() => PlayerPrefs.Save();

        private WarehouseAudioSettings settings;
        private Transform listener;
        private AudioSource ui;
        private AudioSource local;
        private AudioSource environment;
        private int currentTrack;
        private float duckUntil;
        private ShiftController clockShift;
        private double clockDeadline;
        private int previousSeconds;
        private float nextImpact;
        private Impact pendingImpact;
        private float impactPriority;

        internal struct Impact
        {
            internal WarehouseSound Sound;
            internal Vector3 Point;
            internal float Strength;
        }

        internal static WarehouseAudio Active { get; private set; }

        internal void Initialize(WarehouseAudioSettings settings, Transform listener)
        {
            MusicLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicPreference, 1f));
            EffectsLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsPreference, 1f));
            AmbienceLevel = Mathf.Clamp01(PlayerPrefs.GetFloat(AmbiencePreference, 1f));
            this.settings = settings;
            this.listener = listener;
            if (settings == null)
                return;

            Active = this;
            foreach (var cue in settings.cues)
                if (cue != null)
                    cues[cue.sound] = cue;

            ui = NewSource("UI", settings.ui, false);
            local = NewSource("Personal cues", settings.sfx, false);
            environment = NewSource("Warehouse ambience", settings.ambience, false);
            environment.clip = settings.warehouseLoop;
            environment.loop = true;
            environment.volume = 0f;
            for (int i = 0; i < tracks.Length; i++)
            {
                tracks[i] = NewSource("Music", settings.music, false);
                tracks[i].loop = true;
                tracks[i].volume = 0f;
            }
            for (int i = 0; i < voices.Length; i++)
                voices[i].Source = NewSource("Spatial voice", settings.sfx, true);
            ApplyEffectsLevel();
            Tick(null, false);
        }

        internal bool TryGetMenuBeat(out float beat)
        {
            beat = 0f;
            if (settings == null)
                return false;
            AudioSource track = tracks[currentTrack];
            if (track.clip == null || track.clip != settings.menuLoop || !track.isPlaying)
                return false;

            beat = (track.timeSamples / (float)track.clip.frequency - settings.menuBeatOffsetSeconds)
                * settings.menuBpm / 60f;
            return beat >= 0f;
        }

        internal void Tick(ShiftController shift, bool overlay)
        {
            if (settings == null)
                return;

            float delta = Time.unscaledDeltaTime / Mathf.Max(.05f, settings.fadeSeconds);
            AudioClip desired = shift == null ? settings.menuLoop : settings.workLoop;
            if (desired != tracks[currentTrack].clip)
            {
                int next = 1 - currentTrack;
                if (tracks[next].clip != desired)
                {
                    tracks[next].Stop();
                    tracks[next].clip = desired;
                    tracks[next].volume = 0f;
                }
                currentTrack = next;
            }

            AudioSource track = tracks[currentTrack];
            if (track.clip != null && !track.isPlaying)
                track.Play();
            float activity = shift != null && shift.Phase != ShiftPhase.Working ? .55f : 1f;
            float damp = overlay ? .42f : 1f;
            float duck = Time.unscaledTime < duckUntil ? .27f : 1f;
            for (int i = 0; i < tracks.Length; i++)
            {
                AudioSource source = tracks[i];
                float volume = i == currentTrack ? settings.musicVolume * MusicLevel * activity * damp * duck : 0f;
                source.volume = Mathf.MoveTowards(source.volume, volume, delta);
                if (i != currentTrack && source.volume == 0f && source.isPlaying)
                    source.Stop();
            }

            if (shift != null && environment.clip != null && !environment.isPlaying)
                environment.Play();
            environment.volume = Mathf.MoveTowards(environment.volume, shift == null ? 0f : settings.ambienceVolume * AmbienceLevel * damp, delta);
            if (environment.isPlaying && shift == null && environment.volume == 0f)
                environment.Stop();

            TickClock(shift);
        }

        private void TickClock(ShiftController shift)
        {
            if (shift == null || shift.Phase != ShiftPhase.Working)
            {
                if (shift != null && shift == clockShift && shift.Phase == ShiftPhase.Failed)
                {
                    Personal(WarehouseSound.Failed);
                    duckUntil = Time.unscaledTime + 1.3f;
                }
                clockShift = null;
                return;
            }

            double deadline = shift.Current.Deadline;
            int remaining = Mathf.CeilToInt((float)(deadline - shift.Now));
            if (shift != clockShift || deadline != clockDeadline)
            {
                clockShift = shift;
                clockDeadline = deadline;
                previousSeconds = remaining;
                return;
            }

            if (remaining < previousSeconds)
            {
                if (remaining is > 0 and <= 10)
                    Personal(WarehouseSound.ClockTick);
                else if (previousSeconds > 60 && remaining is > 10 and <= 60)
                    Personal(WarehouseSound.ClockWarning);
                previousSeconds = remaining;
            }
        }

        internal void Menu(WarehouseSound sound) => Play(ui, sound);
        internal void Personal(WarehouseSound sound) => Play(local, sound);

        internal void Quota()
        {
            Personal(WarehouseSound.Quota);
            duckUntil = Time.unscaledTime + 1.55f;
        }

        internal void OfferImpact(WarehouseSound sound, Vector3 point, float speed, float weight)
        {
            float priority = speed * Mathf.Sqrt(Mathf.Max(.05f, weight));
            if (priority <= impactPriority)
                return;

            impactPriority = priority;
            pendingImpact = new Impact
            {
                Sound = sound,
                Point = point,
                Strength = Mathf.Clamp(.32f + priority * .045f, .32f, 1f)
            };
        }

        internal bool TryTakeImpact(out Impact impact)
        {
            impact = pendingImpact;
            if (impactPriority <= 0f || Time.unscaledTime < nextImpact)
                return false;

            nextImpact = Time.unscaledTime + .09f;
            impactPriority = 0f;
            return true;
        }

        internal void Spatial(WarehouseSound sound, Vector3 point, float strength = 1f)
        {
            AudioClip previous = null;
            Spatial(sound, point, strength, ref previous);
        }

        internal void Spatial(WarehouseSound sound, Vector3 point, float strength, ref AudioClip previous)
        {
            if (listener == null || !cues.TryGetValue(sound, out var cue) || cue.clips == null || cue.clips.Length == 0)
                return;

            float distance = Vector3.Distance(point, listener.position);
            if (distance >= HearingDistance)
                return;

            float priority = strength * cue.volume * (1f - distance / HearingDistance);
            int best = 0;
            for (int i = 0; i < voices.Length; i++)
            {
                if (!voices[i].Source.isPlaying)
                {
                    best = i;
                    break;
                }
                if (voices[i].Strength < voices[best].Strength)
                    best = i;
            }

            ref Voice voice = ref voices[best];
            if (voice.Source.isPlaying && voice.Strength >= priority)
                return;

            AudioClip clip = ChooseClip(cue.clips, previous);
            if (clip == null)
                return;

            previous = clip;
            voice.Source.Stop();
            voice.Source.transform.position = point;
            voice.Strength = priority;
            Play(voice.Source, cue, clip, strength);
        }

        private void Play(AudioSource source, WarehouseSound sound, float strength = 1f)
        {
            if (!cues.TryGetValue(sound, out var cue) || cue.clips == null || cue.clips.Length == 0)
                return;

            AudioClip clip = ChooseClip(cue.clips, null);
            if (clip != null)
                Play(source, cue, clip, strength);
        }

        private AudioClip ChooseClip(AudioClip[] clips, AudioClip previous)
        {
            int start = variation.Next(clips.Length);
            AudioClip fallback = null;
            for (int offset = 0; offset < clips.Length; offset++)
            {
                AudioClip candidate = clips[(start + offset) % clips.Length];
                if (candidate == null)
                    continue;
                if (candidate != previous)
                    return candidate;
                fallback = candidate;
            }
            return fallback;
        }

        private void Play(AudioSource source, WarehouseAudioSettings.Cue cue, AudioClip clip, float strength)
        {
            source.pitch = 1f + ((float)variation.NextDouble() * 2f - 1f) * cue.pitchVariation;
            source.PlayOneShot(clip, cue.volume * Mathf.Clamp01(strength));
        }

        private AudioSource NewSource(string name, AudioMixerGroup group, bool spatial)
        {
            var node = new GameObject(name);
            node.transform.SetParent(transform, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = spatial ? 1f : 0f;
            source.dopplerLevel = 0f;
            source.minDistance = 1.5f;
            source.maxDistance = HearingDistance;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        private void OnDestroy()
        {
            if (Active == this)
                Active = null;
        }
    }
}
