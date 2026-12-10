using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Afterimage
{
    // HUD plus the game shell (title, pause, match over), all driven by MatchDirector's state.
    public class ShellView : MonoBehaviour
    {
        public MatchDirector director;
        public AudioDirector audioDirector;

        [Header("HUD")]
        public CanvasGroup hud;
        public Image[] yourPips, foePips;
        public Image[] yourRoundDots, foeRoundDots;
        public TextMeshProUGUI roundLabel, delayReadout, hint;
        public TextMeshProUGUI banner;
        public Button pauseButton;

        [Header("Title")]
        public CanvasGroup title;
        public Button[] difficultyButtons;

        [Header("Pause")]
        public CanvasGroup pause;
        public Button resumeButton, restartButton, pauseTitleButton;
        public Slider musicSlider, sfxSlider;

        [Header("Match over")]
        public CanvasGroup end;
        public TextMeshProUGUI endBanner, endStats;
        public Button rematchButton, endTitleButton;

        Coroutine bannerRoutine;
        float hintTimer;

        void Start()
        {
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                int level = i;
                difficultyButtons[i].onClick.AddListener(() => { audioDirector.Click(); director.StartMatch(level); });
            }
            pauseButton.onClick.AddListener(() => { audioDirector.Click(); director.TogglePause(); });
            resumeButton.onClick.AddListener(() => { audioDirector.Click(); director.SetPaused(false); });
            restartButton.onClick.AddListener(() => { audioDirector.Click(); director.Rematch(); });
            pauseTitleButton.onClick.AddListener(() => { audioDirector.Click(); director.BackToTitle(); });
            rematchButton.onClick.AddListener(() => { audioDirector.Click(); director.Rematch(); });
            endTitleButton.onClick.AddListener(() => { audioDirector.Click(); director.BackToTitle(); });
            musicSlider.SetValueWithoutNotify(AudioGain.Music);
            sfxSlider.SetValueWithoutNotify(AudioGain.Sfx);
            musicSlider.onValueChanged.AddListener(v => AudioGain.Music = v);
            sfxSlider.onValueChanged.AddListener(v => AudioGain.Sfx = v);

            director.StateChanged += OnState;
            director.PauseChanged += OnPause;
            Show(title, true, instant: true);
            Show(hud, false, instant: true);
            Show(pause, false, instant: true);
            Show(end, false, instant: true);
            banner.alpha = 0f;
            Select(difficultyButtons.Length > 1 ? difficultyButtons[1] : difficultyButtons[0]);
        }

        void OnState(MatchState s)
        {
            Show(title, s == MatchState.Title);
            Show(hud, s == MatchState.Countdown || s == MatchState.Fighting || s == MatchState.RoundOver);
            Show(end, s == MatchState.MatchOver);
            switch (s)
            {
                case MatchState.Title: Select(difficultyButtons[1]); break;
                case MatchState.Countdown:
                    Banner($"ROUND {director.Round}", Palette.Text, director.countdownSeconds * 0.55f, "FIGHT", Palette.Gold);
                    if (director.Round == 1) hintTimer = 9f;
                    break;
                case MatchState.RoundOver:
                    var w = director.LastRoundWinner;
                    Banner(w == 0 ? "ROUND WON" : w == 1 ? "ROUND LOST" : "DRAW", w == 0 ? Palette.You : w == 1 ? Palette.Foe : Palette.Text, 1.6f, null, default);
                    break;
                case MatchState.MatchOver:
                    endBanner.text = director.YouWonMatch ? "VICTORY" : "DEFEAT";
                    endBanner.color = director.YouWonMatch ? Palette.You : Palette.Foe;
                    int pct = director.ShotsFired > 0 ? Mathf.RoundToInt(100f * director.ShotsLanded / director.ShotsFired) : 0;
                    endStats.text =
                        $"{AIProfile.ForLevel(director.Difficulty).Name}   ·   ROUNDS {director.YourRounds} – {director.FoeRounds}\n" +
                        $"ACCURACY  {pct}%  ({director.ShotsLanded}/{director.ShotsFired})\n" +
                        (director.LongestDelayHit > 0f ? $"LONGEST-DELAY HIT  {director.LongestDelayHit:0.00}s  <size=70%><color=#{ColorUtility.ToHtmlStringRGB(Palette.TextDim)}>(you hit an image that old)</color></size>" : "NO HITS LANDED");
                    StartCoroutine(SelectLater(rematchButton, 0.8f));
                    break;
            }
        }

        void OnPause(bool paused)
        {
            Show(pause, paused);
            if (paused) Select(resumeButton);
        }

        void Update()
        {
            if (director.State == MatchState.Title || director.State == MatchState.MatchOver) return;
            for (int i = 0; i < yourPips.Length; i++) yourPips[i].color = i < director.You.Hp ? Palette.You : Palette.WithAlpha(Palette.YouDeep, 0.35f);
            for (int i = 0; i < foePips.Length; i++) foePips[i].color = i < director.KnownFoeHp ? Palette.Foe : Palette.WithAlpha(Palette.FoeDeep, 0.35f);
            for (int i = 0; i < yourRoundDots.Length; i++) yourRoundDots[i].color = i < director.YourRounds ? Palette.You : Palette.WithAlpha(Palette.TextDim, 0.25f);
            for (int i = 0; i < foeRoundDots.Length; i++) foeRoundDots[i].color = i < director.FoeRounds ? Palette.Foe : Palette.WithAlpha(Palette.TextDim, 0.25f);
            roundLabel.text = $"ROUND {director.Round}";

            var s = director.SeeFoe();
            delayReadout.text = s.Visible ? $"LIGHT DELAY  <color=#{ColorUtility.ToHtmlStringRGB(Palette.LightWhite)}>{s.Delay:0.00}s</color>" : "LIGHT DELAY  —";

            hintTimer -= Time.unscaledDeltaTime;
            hint.alpha = Mathf.Clamp01(hintTimer / 1.5f) * 0.9f;
        }

        void Banner(string first, Color c1, float hold, string second, Color c2)
        {
            if (bannerRoutine != null) StopCoroutine(bannerRoutine);
            bannerRoutine = StartCoroutine(BannerRoutine(first, c1, hold, second, c2));
        }

        IEnumerator BannerRoutine(string first, Color c1, float hold, string second, Color c2)
        {
            yield return Pop(first, c1);
            yield return new WaitForSeconds(hold);
            if (second != null) { yield return Pop(second, c2); yield return new WaitForSeconds(0.45f); }
            yield return Ease.Tween(0.3f, t => banner.alpha = 1f - t, Ease.OutCubic, unscaled: false);
        }

        IEnumerator Pop(string text, Color c)
        {
            banner.text = text;
            banner.color = c;
            var rt = banner.rectTransform;
            yield return Ease.Tween(0.25f, t => { banner.alpha = t; rt.localScale = Vector3.one * Mathf.LerpUnclamped(1.4f, 1f, t); }, Ease.OutBack, unscaled: false);
        }

        void Show(CanvasGroup g, bool on, bool instant = false)
        {
            g.interactable = on;
            g.blocksRaycasts = on;
            if (instant) { g.alpha = on ? 1f : 0f; g.gameObject.SetActive(on); return; }
            if (on) g.gameObject.SetActive(true);
            StartCoroutine(Fade(g, on));
        }

        IEnumerator Fade(CanvasGroup g, bool on)
        {
            float from = g.alpha, to = on ? 1f : 0f;
            yield return Ease.Tween(0.25f, t => g.alpha = Mathf.Lerp(from, to, t), Ease.OutCubic);
            if (!on && !g.interactable) g.gameObject.SetActive(false);
        }

        IEnumerator SelectLater(Selectable s, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Select(s);
        }

        static void Select(Selectable s)
        {
            if (EventSystem.current != null && s != null) EventSystem.current.SetSelectedGameObject(s.gameObject);
        }
    }
}
