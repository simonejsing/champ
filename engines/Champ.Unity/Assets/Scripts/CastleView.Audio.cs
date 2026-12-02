using System.Collections.Generic;
using Champ.Sim;
using UnityEngine;

namespace Champ.Unity
{
    // ---- Sound ----
    //
    // Every sound is synthesised at start-up by SoundSynth in the sim -- no audio files. The view
    // listens for what changed each frame (a swing, a blow, a death, the Gloam starting an attack)
    // and plays the matching sound, quieter the further from the hero it happened.
    public sealed partial class CastleView
    {
        // Voices for one-shot sounds: enough that a brawl does not cut off the Gloam's roar.
        const int SfxVoices = 24;

        // Full volume within this many metres of the hero, silent beyond the second.
        const float HearNear = 9f;
        const float HearFar = 32f;

        const float AmbienceVolume = 0.32f;
        const float DroneVolume = 0.5f;

        AudioSource[] _sfx;
        AudioSource _ambience;
        AudioSource _drone;
        readonly Dictionary<SoundKind, AudioClip> _clips = new Dictionary<SoundKind, AudioClip>();
        readonly Dictionary<SoundKind, float> _lastPlayed = new Dictionary<SoundKind, float>();

        // Last frame's state, to hear what changed.
        float _prevSinceSwing = float.MaxValue;
        bool _prevHeroDead;
        int _prevWaves;
        int _prevLairs;
        bool _prevGloamAlive = true;
        GloamState _prevGloamState;
        GloamAttack _prevGloamAttack;

        // How loud each sound is next to the hero, before distance.
        static float Loudness(SoundKind kind) => kind switch
        {
            SoundKind.Swing => 0.3f,
            SoundKind.Hit => 0.5f,
            SoundKind.HitHeavy => 0.7f,
            SoundKind.HeroHurt => 0.55f,
            SoundKind.Warded => 0.4f,
            SoundKind.HeroDeath => 0.7f,
            SoundKind.Recall => 0.5f,
            SoundKind.MonsterDeath => 0.5f,
            SoundKind.LairRazed => 0.8f,
            SoundKind.Chop => 0.45f,
            SoundKind.Pick => 0.4f,
            SoundKind.Chime => 0.4f,
            SoundKind.Squelch => 0.45f,
            SoundKind.Coin => 0.12f,
            SoundKind.MinionHit => 0.16f,
            SoundKind.Horn => 0.28f,
            SoundKind.MenuOpen => 0.35f,
            SoundKind.Upgrade => 0.55f,
            SoundKind.Denied => 0.4f,
            SoundKind.Announce => 0.4f,
            SoundKind.GloamWake => 0.9f,
            SoundKind.GloamGrowl => 0.6f,
            SoundKind.GloamWindUp => 0.7f,
            SoundKind.GloamSlam => 1f,
            SoundKind.GloamLunge => 0.8f,
            SoundKind.GloamSnuff => 0.8f,
            SoundKind.GloamDeath => 1f,
            SoundKind.Victory => 0.8f,
            _ => 0.5f,
        };

        void CreateAudio()
        {
            if (FindObjectOfType<AudioListener>() == null)
                _camera.gameObject.AddComponent<AudioListener>();

            foreach (SoundKind kind in System.Enum.GetValues(typeof(SoundKind)))
                _clips[kind] = Clip(kind.ToString(), SoundSynth.Create(kind));
            _sfx = new AudioSource[SfxVoices];
            for (var i = 0; i < _sfx.Length; i++)
            {
                _sfx[i] = gameObject.AddComponent<AudioSource>();
                _sfx[i].playOnAwake = false;
            }

            _ambience = Loop("Night", SoundSynth.CreateAmbience(), AmbienceVolume);
            _drone = Loop("Gloam drone", SoundSynth.CreateBossDrone(), 0f);

            _prevWaves = _world.WavesSent;
            _prevLairs = _world.LairsRazed;
            _prevGloamState = _world.Gloam.State;
            _prevGloamAttack = _world.Gloam.Attack;
        }

        static AudioClip Clip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SoundSynth.SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        AudioSource Loop(string name, float[] samples, float volume)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = Clip(name, samples);
            src.loop = true;
            src.volume = volume;
            src.Play();
            return src;
        }

        // M: sound off and on. AudioListener.volume outlives a restart, so the choice sticks.
        static void ToggleMute() => AudioListener.volume = AudioListener.volume > 0f ? 0f : 1f;

        /// <summary>
        /// Plays <paramref name="kind"/>, from <paramref name="at"/> (quieter with distance from the
        /// hero) or, without it, from everywhere. The same sound again within
        /// <paramref name="minGap"/> seconds is dropped, so a swarm does not roar.
        /// </summary>
        void Play(SoundKind kind, Vec2? at = null, float volume = 1f, float pitch = 1f, float minGap = 0.04f)
        {
            if (_sfx == null)
                return;
            var now = Time.unscaledTime;
            if (_lastPlayed.TryGetValue(kind, out var last) && now - last < minGap)
                return;
            var v = Loudness(kind) * volume;
            if (at is Vec2 p)
                v *= Mathf.Clamp01(1f - ((p - _world.Hero).Length - HearNear) / (HearFar - HearNear));
            if (v < 0.01f)
                return;
            _lastPlayed[kind] = now;

            // A free voice if there is one; otherwise cut off whichever has played longest.
            AudioSource voice = null;
            var longest = -1f;
            for (var i = 0; i < _sfx.Length; i++)
            {
                if (!_sfx[i].isPlaying)
                {
                    voice = _sfx[i];
                    break;
                }

                if (_sfx[i].time > longest)
                {
                    longest = _sfx[i].time;
                    voice = _sfx[i];
                }
            }

            voice.clip = _clips[kind];
            voice.volume = v;
            // A touch of pitch wander, so repeats do not sound stamped.
            voice.pitch = pitch * Random.Range(0.95f, 1.05f);
            voice.Play();
        }

        // Everything worth hearing that happened over this frame's ticks.
        void HearFrame(Vec2 before, bool announced)
        {
            var w = _world;

            if (w.SinceSwing < _prevSinceSwing)
                Play(SoundKind.Swing, minGap: 0.1f);
            _prevSinceSwing = w.SinceSwing;

            for (var i = 0; i < _frameHits.Count; i++)
            {
                var hit = _frameHits[i];
                if (hit.Warded)
                    Play(SoundKind.Warded, hit.At);
                else if (hit.OnHero)
                    Play(hit.Amount >= 25f ? SoundKind.HitHeavy : SoundKind.HeroHurt, hit.At, minGap: 0.08f);
                else if (hit.OnMinion || hit.ByMinion)
                    Play(SoundKind.MinionHit, hit.At, minGap: 0.07f);
                else
                    Play(hit.Amount >= 40f ? SoundKind.HitHeavy : SoundKind.Hit, hit.At, minGap: 0.06f);
            }

            for (var i = 0; i < _frameGains.Count; i++)
            {
                var g = _frameGains[i];
                // The hero's own work rings out; minions' gathering is a faint patter.
                if ((g.At - w.Hero).Length < 1.5f)
                {
                    Play(g.Kind switch
                    {
                        ResourceKind.Wood => SoundKind.Chop,
                        ResourceKind.Moonstone => SoundKind.Chime,
                        ResourceKind.Ghostcap => SoundKind.Squelch,
                        _ => SoundKind.Pick,
                    }, g.At);
                }
                else
                {
                    Play(SoundKind.Coin, g.At, minGap: 0.09f);
                }
            }

            if (w.HeroDead && !_prevHeroDead)
                Play(SoundKind.HeroDeath);
            // Landed home from a recall (a respawn lands too, but the death already spoke).
            else if (!w.HeroDead && !_prevHeroDead && (w.Hero - before).Length > CastleWorld.Speed * Time.deltaTime + 5f)
                Play(SoundKind.Recall);
            _prevHeroDead = w.HeroDead;

            if (w.WavesSent > _prevWaves)
                Play(SoundKind.Horn, minGap: 0.5f);
            _prevWaves = w.WavesSent;
            if (w.LairsRazed > _prevLairs)
                Play(SoundKind.LairRazed);
            _prevLairs = w.LairsRazed;

            var gloam = w.Gloam;
            var gloamSpoke = false;
            if (_prevGloamState == GloamState.Idle && gloam.State == GloamState.Fight)
            {
                Play(SoundKind.GloamWake, gloam.Position);
                gloamSpoke = true;
            }

            if (_prevGloamAlive && !gloam.Alive)
            {
                // Heard across the map: the night lifting is for everyone.
                Play(SoundKind.GloamDeath);
                gloamSpoke = true;
            }

            if (gloam.Attack != _prevGloamAttack)
            {
                // Wind-ups are stretched to their actual length, which enrage shortens.
                switch (gloam.Attack)
                {
                    case GloamAttack.Slam:
                        Play(SoundKind.GloamWindUp, gloam.Position, pitch: Balance.GloamSlamWindUp / Mathf.Max(0.1f, gloam.AttackTimer));
                        break;
                    case GloamAttack.LungeWindUp:
                        Play(SoundKind.GloamGrowl, gloam.Position);
                        break;
                    case GloamAttack.Lunging:
                        Play(SoundKind.GloamLunge, gloam.Position);
                        break;
                    case GloamAttack.Snuff:
                        Play(SoundKind.GloamSnuff, gloam.Position, pitch: Balance.GloamSnuffWindUp / Mathf.Max(0.1f, gloam.AttackTimer));
                        break;
                    case GloamAttack.None when _prevGloamAttack == GloamAttack.Slam && gloam.Alive:
                        Play(SoundKind.GloamSlam, gloam.Position);
                        break;
                }
            }

            _prevGloamAlive = gloam.Alive;
            _prevGloamState = gloam.State;
            _prevGloamAttack = gloam.Attack;

            if (announced && !gloamSpoke)
                Play(SoundKind.Announce, minGap: 0.3f);
        }

        // The night always; the Gloam's drone swelling in while it fights and ebbing after.
        void TickMusic()
        {
            if (_drone == null)
                return;
            var target = _world.Rallying ? DroneVolume : 0f;
            _drone.volume = Mathf.MoveTowards(_drone.volume, target, Time.unscaledDeltaTime * 0.25f);
            _ambience.volume = AmbienceVolume * (1f - 0.6f * _drone.volume / DroneVolume);
        }
    }
}
