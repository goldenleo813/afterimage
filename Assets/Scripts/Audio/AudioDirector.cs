using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Afterimage
{
    // Headless gain layer: every source multiplies its volume through these; the pause menu sets them.
    [AutoStaticsCleanup]
    public static partial class AudioGain
    {
        const string MusicKey = "ai.music", SfxKey = "ai.sfx";
        static float? music, sfx;

        public static float Music
        {
            get => music ??= PlayerPrefs.GetFloat(MusicKey, 0.8f);
            set { music = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicKey, music.Value); }
        }

        public static float Sfx
        {
            get => sfx ??= PlayerPrefs.GetFloat(SfxKey, 0.9f);
            set { sfx = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxKey, sfx.Value); }
        }
    }

    // Sound obeys the same rule as sight: you hear the opponent's shot when its light reaches you
    // (sound "at light speed" is a deliberate simplification: one delay to learn, not two).
    public class AudioDirector : MonoBehaviour
    {
        public MatchDirector director;
        [Range(0f, 1f)] public float ambientVolume = 0.5f;
        public int voices = 12;

        public AudioClip shot, shotFoe, hit, hurt, dash, spark, ping, boom, roundStart, win, lose, click, ambient;

        AudioSource[] pool;
        AudioSource ambientSource;
        int next;
        float duck = 1f;

        void Awake()
        {
            shot = SynthSfx.Shot(false);
            shotFoe = SynthSfx.Shot(true);
            hit = SynthSfx.Hit();
            hurt = SynthSfx.Hurt();
            dash = SynthSfx.Dash();
            spark = SynthSfx.Spark();
            ping = SynthSfx.Ping();
            boom = SynthSfx.Boom();
            roundStart = SynthSfx.Arpeggio("round", new[] { 659.25f, 987.77f }, 0.1f, 0.35f);
            win = SynthSfx.Arpeggio("win", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.16f, 0.42f);
            lose = SynthSfx.Arpeggio("lose", new[] { 392f, 311.13f, 261.63f, 196f }, 0.22f, 0.42f);
            click = SynthSfx.Click();
            ambient = SynthSfx.AmbientBed();

            pool = new AudioSource[voices];
            for (int i = 0; i < voices; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f;
            }
            ambientSource = gameObject.AddComponent<AudioSource>();
            ambientSource.clip = ambient;
            ambientSource.loop = true;
            ambientSource.playOnAwake = false;
        }

        void Start()
        {
            ambientSource.volume = ambientVolume * AudioGain.Music;
            ambientSource.Play();
            director.PauseChanged += p => duck = p ? 0.5f : 1f;
            director.EventSeen += OnEventSeen;
            director.StateChanged += OnState;
        }

        void Update()
        {
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, ambientVolume * AudioGain.Music * duck, Time.unscaledDeltaTime * 2f);
        }

        void OnState(MatchState s)
        {
            if (s == MatchState.Countdown) Play(roundStart, 0.7f, 0f);
            if (s == MatchState.MatchOver) Play(director.YouWonMatch ? win : lose, 0.9f, 0f);
        }

        void OnEventSeen(LightEvent e, double delay)
        {
            if (director.State == MatchState.Title) return;
            float pan = Mathf.Clamp(e.Position.x / Arena.HalfWidth, -1f, 1f) * 0.6f;
            switch (e.Kind)
            {
                case LightEventKind.Shot: Play(e.Owner == 0 ? shot : shotFoe, e.Owner == 0 ? 0.55f : 0.7f, 0.05f, pan); break;
                case LightEventKind.Hit: Play(e.Owner == 0 ? hurt : hit, 0.9f, 0.04f, pan); break;
                case LightEventKind.Death: Play(boom, 1f, 0.02f, pan); break;
                case LightEventKind.Dash: Play(dash, e.Owner == 0 ? 0.45f : 0.6f, 0.08f, pan); break;
                case LightEventKind.WallSpark: Play(spark, 0.25f, 0.15f, pan); break;
            }
        }

        public void Play(AudioClip clip, float volume = 1f, float pitchJitter = 0.06f, float pan = 0f)
        {
            if (clip == null) return;
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            src.panStereo = pan;
            src.PlayOneShot(clip, volume * AudioGain.Sfx);
        }

        public void Click() => Play(click, 0.8f, 0.02f);
        public void Ping(float pan) => Play(ping, 1f, 0.01f, pan);
    }
}
