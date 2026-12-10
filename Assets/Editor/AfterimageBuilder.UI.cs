using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Afterimage.EditorTools
{
    public static partial class AfterimageBuilder
    {
        static TMP_FontAsset font;

        static void BuildUI(MatchDirector director, AudioDirector audio, FeelDirector feel)
        {
            font = TMP_Settings.defaultFontAsset;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            var canvasGo = new GameObject("UI");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var flash = Panel(canvasGo.transform, "Flash", Color.clear);
            Stretch(flash.rectTransform);
            flash.raycastTarget = false;
            feel.flash = flash;

            var safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>();
            safe.SetParent(canvasGo.transform, false);
            Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var shell = canvasGo.AddComponent<ShellView>();
            shell.director = director;
            shell.audioDirector = audio;

            BuildHud(safe, shell);
            BuildTitle(safe, shell);
            BuildPause(safe, shell);
            BuildEnd(safe, shell);
        }

        static void BuildHud(RectTransform safe, ShellView shell)
        {
            var hud = Group(safe, "HUD", false);
            shell.hud = hud;
            var r = hud.transform;

            Label(r, "You Label", "YOU", 30, Palette.You, new Vector2(0, 1), new Vector2(30, -34), new Vector2(300, 40), TextAlignmentOptions.Left);
            shell.yourPips = Pips(r, new Vector2(0, 1), new Vector2(48, -100), 1, Palette.You);

            Label(r, "Foe Label", "OPPONENT  <size=70%><color=#8A93C2>AS SEEN</color></size>", 30, Palette.Foe, new Vector2(1, 1), new Vector2(-150, -34), new Vector2(500, 40), TextAlignmentOptions.Right);
            shell.foePips = Pips(r, new Vector2(1, 1), new Vector2(-150, -100), -1, Palette.Foe);

            shell.roundLabel = Label(r, "Round", "ROUND 1", 30, Palette.Text, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(400, 40), TextAlignmentOptions.Center);
            shell.yourRoundDots = Dots(r, new Vector2(-150, -36), -1, Palette.You);
            shell.foeRoundDots = Dots(r, new Vector2(150, -36), 1, Palette.Foe);
            shell.delayReadout = Label(r, "Delay", "LIGHT DELAY  0.00s", 24, Palette.TextDim, new Vector2(0.5f, 1), new Vector2(0, -76), new Vector2(600, 34), TextAlignmentOptions.Center);

            shell.hint = Label(r, "Hint", "WHAT YOU SEE IS WHERE THEY <b>WERE</b>  ·  LEAD YOUR SHOTS  ·  THE RING SHOWS WHERE THEY COULD BE NOW",
                               24, Palette.TextDim, new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(1700, 36), TextAlignmentOptions.Center);

            shell.banner = Label(r, "Banner", "ROUND 1", 150, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1600, 200), TextAlignmentOptions.Center);
            shell.banner.characterSpacing = 18f;
            shell.banner.raycastTarget = false;

            var pause = Button(r, "Pause Button", "II", new Vector2(1, 1), new Vector2(-62, -62), new Vector2(84, 84), 34);
            shell.pauseButton = pause;
        }

        static void BuildTitle(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Title", true);
            shell.title = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.62f));
            Stretch(dim.rectTransform);

            var t = Label(r, "Title", "AFTERIMAGE", 170, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1700, 220), TextAlignmentOptions.Center);
            t.characterSpacing = 26f;
            t.fontStyle = FontStyles.Bold;
            Label(r, "Tagline", "LIGHT HERE TRAVELS <color=#FFF3D6>8 METRES PER SECOND</color>.  EVERYTHING YOU SEE HAS ALREADY HAPPENED.",
                  30, Palette.TextDim, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1700, 50), TextAlignmentOptions.Center);

            string[] names = { "ROOKIE", "HUNTER", "PHANTOM" };
            string[] desc = { "shoots at what it sees", "predicts where you went", "predicts, dodges, and\nhides in the delay" };
            shell.difficultyButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                var b = Button(r, names[i], $"{names[i]}\n<size=55%><color=#8A93C2>{desc[i]}</color></size>",
                               new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 430, -70), new Vector2(390, 170), 44);
                shell.difficultyButtons[i] = b;
            }

            Label(r, "Controls", "MOVE  WASD / LEFT STICK     AIM  MOUSE / RIGHT STICK     FIRE  CLICK / J / RT     DASH  SPACE / RIGHT-CLICK / LT     PAUSE  ESC",
                  22, Palette.TextDim, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1800, 34), TextAlignmentOptions.Center);
        }

        static void BuildPause(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Pause", false);
            shell.pause = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.7f));
            Stretch(dim.rectTransform);
            var panel = Panel(r, "Panel", Palette.Panel);
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 700));
            Outline(panel, Palette.WithAlpha(Palette.Glass, 0.5f));
            var p = panel.transform;

            Label(p, "Paused", "PAUSED", 72, Palette.Text, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(560, 90), TextAlignmentOptions.Center).characterSpacing = 14f;
            shell.resumeButton = Button(p, "Resume", "RESUME", new Vector2(0.5f, 1), new Vector2(0, -230), new Vector2(400, 84), 34);
            shell.restartButton = Button(p, "Restart", "RESTART MATCH", new Vector2(0.5f, 1), new Vector2(0, -330), new Vector2(400, 84), 34);
            shell.pauseTitleButton = Button(p, "Title", "TITLE", new Vector2(0.5f, 1), new Vector2(0, -430), new Vector2(400, 84), 34);
            shell.musicSlider = Slider(p, "Music", "MUSIC", new Vector2(0, -540));
            shell.sfxSlider = Slider(p, "SFX", "SFX", new Vector2(0, -615));
        }

        static void BuildEnd(RectTransform safe, ShellView shell)
        {
            var g = Group(safe, "Match Over", false);
            shell.end = g;
            var r = g.transform;
            var dim = Panel(r, "Dim", Palette.WithAlpha(Palette.Void, 0.66f));
            Stretch(dim.rectTransform);
            shell.endBanner = Label(r, "Banner", "VICTORY", 170, Palette.You, new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1600, 220), TextAlignmentOptions.Center);
            shell.endBanner.characterSpacing = 26f;
            shell.endBanner.fontStyle = FontStyles.Bold;
            shell.endStats = Label(r, "Stats", "", 34, Palette.Text, new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(1600, 200), TextAlignmentOptions.Center);
            shell.endStats.lineSpacing = 30f;
            shell.rematchButton = Button(r, "Rematch", "REMATCH", new Vector2(0.5f, 0.5f), new Vector2(-220, -170), new Vector2(380, 96), 38);
            shell.endTitleButton = Button(r, "Title", "TITLE", new Vector2(0.5f, 0.5f), new Vector2(220, -170), new Vector2(380, 96), 38);
        }

        // ---------------------------------------------------------------- UI helpers

        static CanvasGroup Group(RectTransform parent, string name, bool active)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var g = go.GetComponent<CanvasGroup>();
            g.alpha = active ? 1f : 0f;
            go.SetActive(active);
            return g;
        }

        static Image Panel(Transform parent, string name, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = square;
            img.color = c;
            return img;
        }

        static void Outline(Image img, Color c)
        {
            var o = img.gameObject.AddComponent<UnityEngine.UI.Outline>();
            o.effectColor = c;
            o.effectDistance = new Vector2(3, -3);
        }

        static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.characterSpacing = 6f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            Place(t.rectTransform, anchor, pos, box, anchor);    // edge-anchored text grows inward
            return t;
        }

        static Button Button(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize)
        {
            var img = Panel(parent, name, Palette.Panel);
            Place(img.rectTransform, anchor, pos, size);
            Outline(img, Palette.WithAlpha(Palette.Glass, 0.55f));
            var b = img.gameObject.AddComponent<Button>();
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.9f, 2.1f, 2.6f, 1f);
            colors.selectedColor = new Color(1.9f, 2.1f, 2.6f, 1f);
            colors.pressedColor = new Color(0.7f, 0.7f, 0.8f, 1f);
            colors.colorMultiplier = 1.4f;
            colors.fadeDuration = 0.08f;
            b.colors = colors;
            var label = Label(img.transform, "Label", text, fontSize, Palette.Text, new Vector2(0.5f, 0.5f), Vector2.zero, size, TextAlignmentOptions.Center);
            label.characterSpacing = 4f;
            label.lineSpacing = -10f;
            return b;
        }

        static Slider Slider(Transform parent, string name, string caption, Vector2 pos)
        {
            Label(parent, name + " Label", caption, 28, Palette.TextDim, new Vector2(0.5f, 1), pos + new Vector2(-200, 0), new Vector2(160, 40), TextAlignmentOptions.Left);
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            Place((RectTransform)root.transform, new Vector2(0.5f, 1), pos + new Vector2(70, 0), new Vector2(340, 28));
            var bg = Panel(root.transform, "Background", Palette.WithAlpha(Palette.Grid, 1f));
            Stretch(bg.rectTransform);
            var fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
            fillArea.SetParent(root.transform, false);
            Stretch(fillArea);
            var fill = Panel(fillArea, "Fill", Palette.You);
            Stretch(fill.rectTransform);
            var handleArea = new GameObject("Handle Area", typeof(RectTransform)).GetComponent<RectTransform>();
            handleArea.SetParent(root.transform, false);
            Stretch(handleArea);
            var handle = Panel(handleArea, "Handle", Palette.Text);
            handle.rectTransform.sizeDelta = new Vector2(22, 44);
            var s = root.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.minValue = 0f; s.maxValue = 1f; s.value = 0.8f;
            return s;
        }

        static Image[] Pips(Transform parent, Vector2 anchor, Vector2 start, int dir, Color c)
        {
            var pips = new Image[Afterimage.Duelist.MaxHp];
            for (int i = 0; i < pips.Length; i++)
            {
                var p = Panel(parent, $"Pip {i}", c);
                Place(p.rectTransform, anchor, start + new Vector2(dir * (i * 48 + 18), 0), new Vector2(34, 34));
                p.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                pips[i] = p;
            }
            return pips;
        }

        static Image[] Dots(Transform parent, Vector2 start, int dir, Color c)
        {
            var dots = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                var d = Panel(parent, $"Round Dot {i}", c);
                d.sprite = circle;
                Place(d.rectTransform, new Vector2(0.5f, 1), start + new Vector2(dir * i * 34, 0), new Vector2(22, 22));
                dots[i] = d;
            }
            return dots;
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
