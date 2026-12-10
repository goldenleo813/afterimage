using System.IO;
using System.Linq;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Afterimage.EditorTools
{
    // Builds Assets/Scenes/Duel.unity from code: generated sprites, arena, duelists, post-processing,
    // UI and wiring. Menu: Afterimage > Rebuild Scene. Safe to re-run; it replaces the scene.
    [NoAutoStaticsCleanup]
    public static partial class AfterimageBuilder
    {
        const string ArtDir = "Assets/Art";
        const string ScenePath = "Assets/Scenes/Duel.unity";

        static Sprite square, circle, ring, glow, streak, notch, grid, crosshair;
        static Material spriteMat, particleMat;

        [MenuItem("Afterimage/Rebuild Scene")]
        public static string Build()
        {
            EnsureTmp();
            Directory.CreateDirectory(ArtDir);
            MakeArt();
            EnableHdr();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = BuildCamera();
            BuildPost();
            BuildArena();

            var director = new GameObject("Match Director").AddComponent<MatchDirector>();
            var input = director.gameObject.AddComponent<PlayerInputBridge>();
            input.director = director;
            input.worldCamera = cam.GetComponent<Camera>();
            director.input = input;

            var audio = new GameObject("Audio").AddComponent<AudioDirector>();
            audio.director = director;

            var you = BuildYou(director, input);
            var foe = BuildFoe(director);
            var bullets = BuildBullets(director);
            var rings = BuildRings(director, audio);
            var feel = BuildFeel(director, cam.GetComponent<CameraShake>());
            BuildUI(director, audio, feel);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Afterimage";
            PlayerSettings.companyName = "goldenleo813";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
            return $"Built {ScenePath}";
        }

        // ---------------------------------------------------------------- art

        static void MakeArt()
        {
            square = MakeSprite("Square", 8, 8, (x, y) => Color.white, FilterMode.Point);
            circle = MakeSprite("Circle", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64));
                return new Color(1, 1, 1, Mathf.Clamp01(63f - d));
            });
            ring = MakeSprite("Ring", 256, 256, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(128, 128));
                return new Color(1, 1, 1, Mathf.Min(Mathf.Clamp01(127f - d), Mathf.Clamp01(d - 123f)));
            });
            glow = MakeSprite("Glow", 128, 128, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64, 64)) / 64f;
                float a = Mathf.Clamp01(1f - d);
                return new Color(1, 1, 1, a * a * a);
            });
            streak = MakeSprite("Streak", 64, 16, (x, y) =>
            {
                // A capsule that is brightest at the head (right) and fades into a tail.
                float u = (x + 0.5f) / 64f, v = Mathf.Abs((y + 0.5f) / 16f - 0.5f) * 2f;
                float body = Mathf.Clamp01((1f - v) * 3f);
                return new Color(1, 1, 1, body * Mathf.Pow(u, 1.6f));
            }, FilterMode.Bilinear, 64f / 0.6f);
            notch = MakeSprite("Notch", 64, 64, (x, y) =>
            {
                // Arrowhead pointing right.
                float u = (x + 0.5f) / 64f, v = Mathf.Abs((y + 0.5f) / 64f - 0.5f) * 2f;
                return new Color(1, 1, 1, Mathf.Clamp01(((1f - u) - v) * 24f));
            });
            grid = MakeSprite("Grid", 64, 64, (x, y) =>
            {
                bool line = x == 0 || y == 0;
                bool dot = x <= 1 && y <= 1;
                return new Color(1, 1, 1, dot ? 1f : line ? 0.55f : 0f);
            }, FilterMode.Point, 32f, wrap: true);
            crosshair = MakeSprite("Crosshair", 64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32));
                bool ringPx = d > 22f && d < 25f;
                bool tick = (Mathf.Abs(x - 31.5f) < 1.6f && (y < 12 || y > 51)) || (Mathf.Abs(y - 31.5f) < 1.6f && (x < 12 || x > 51));
                bool gap = (Mathf.Abs(x - 31.5f) < 9f && Mathf.Abs(y - 31.5f) < 30f && (y > 20 && y < 43)) && ringPx && Mathf.Abs(x - 31.5f) < 4f;
                return new Color(1, 1, 1, (ringPx && !gap) || tick ? 1f : 0f);
            });

            spriteMat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            particleMat = AssetDatabase.LoadAssetAtPath<Material>($"{ArtDir}/Particles.mat");
            if (particleMat == null)
            {
                particleMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = glow.texture };
                AssetDatabase.CreateAsset(particleMat, $"{ArtDir}/Particles.mat");
            }
        }

        static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> px,
                                 FilterMode filter = FilterMode.Bilinear, float ppu = -1f, bool wrap = false)
        {
            string path = $"{ArtDir}/{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, px(x, y));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu > 0f ? ppu : w;      // default: the sprite is 1 unit wide
            imp.filterMode = filter;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.wrapMode = wrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(settings);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static SpriteRenderer Sprite(Transform parent, string name, Sprite s, Color c, Vector2 pos, Vector2 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s;
            r.color = c;
            r.sortingOrder = order;
            if (spriteMat != null) r.sharedMaterial = spriteMat;
            return r;
        }

        // ---------------------------------------------------------------- render setup

        static void EnableHdr()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.supportsHDR = true;
                EditorUtility.SetDirty(urp);
            }
        }

        static GameObject BuildCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var rig = new GameObject("Camera Rig");
            rig.transform.position = new Vector3(0f, 0.35f, -10f);
            go.transform.SetParent(rig.transform, false);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 9.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.Void;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            go.AddComponent<AudioListener>();
            go.AddComponent<CameraShake>();
            return go;
        }

        static void BuildPost()
        {
            string path = $"{ArtDir}/DuelPost.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            foreach (var c in profile.components.ToArray()) { profile.Remove(c.GetType()); Object.DestroyImmediate(c, true); }
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.72f);
            bloom.intensity.Override(1.7f);
            bloom.scatter.Override(0.72f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.28f);
            vignette.smoothness.Override(0.5f);
            var grain = profile.Add<FilmGrain>(true);
            grain.intensity.Override(0.12f);
            foreach (var c in profile.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, profile); }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var vol = new GameObject("Post Processing").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static void BuildArena()
        {
            var root = new GameObject("Arena").transform;
            float w = Arena.HalfWidth * 2f, h = Arena.HalfHeight * 2f;
            Sprite(root, "Floor", square, Palette.Floor, Vector2.zero, new Vector2(w, h), -30);
            var g = Sprite(root, "Grid", grid, Palette.Grid, Vector2.zero, Vector2.one, -29);
            g.drawMode = SpriteDrawMode.Tiled;
            g.size = new Vector2(w, h);
            g.transform.localPosition = new Vector2(0f, 0f);

            // Walls: a dim body and a brighter inner edge.
            float t = 0.14f;
            void Wall(string n, Vector2 p, Vector2 s)
            {
                Sprite(root, n, square, Palette.Wall, p, s, -20);
                Sprite(root, n + " Glow", glow, Palette.WithAlpha(Palette.Glass, 0.10f), p, s + new Vector2(1.2f, 1.2f), -21);
            }
            Wall("Wall Top", new Vector2(0f, Arena.HalfHeight + t * 0.5f), new Vector2(w + t * 2f, t));
            Wall("Wall Bottom", new Vector2(0f, -Arena.HalfHeight - t * 0.5f), new Vector2(w + t * 2f, t));
            Wall("Wall Left", new Vector2(-Arena.HalfWidth - t * 0.5f, 0f), new Vector2(t, h));
            Wall("Wall Right", new Vector2(Arena.HalfWidth + t * 0.5f, 0f), new Vector2(t, h));

            // Glass pillars: light passes through, so they are drawn as clear lenses.
            float d = Arena.PillarRadius * 2f;
            for (int i = 0; i < Arena.Pillars.Length; i++)
            {
                var p = Arena.Pillars[i];
                var pillar = new GameObject($"Glass Pillar {i}").transform;
                pillar.SetParent(root, false);
                pillar.localPosition = p;
                Sprite(pillar, "Lens", circle, Palette.WithAlpha(Palette.Glass, 0.10f), Vector2.zero, new Vector2(d, d), -12);
                Sprite(pillar, "Rim", ring, Palette.WithAlpha(Palette.Glass, 0.75f), Vector2.zero, new Vector2(d, d), -11);
                Sprite(pillar, "Halo", glow, Palette.WithAlpha(Palette.Glass, 0.12f), Vector2.zero, new Vector2(d * 1.9f, d * 1.9f), -13);
                Sprite(pillar, "Glint", circle, Palette.WithAlpha(Color.white, 0.55f), new Vector2(-0.35f, 0.4f), new Vector2(0.16f, 0.16f), -10);
            }

            // Spawn marks.
            Sprite(root, "Spawn You", ring, Palette.WithAlpha(Palette.You, 0.22f), DuelSim.SpawnYou, new Vector2(1.6f, 1.6f), -18);
            Sprite(root, "Spawn Foe", ring, Palette.WithAlpha(Palette.Foe, 0.22f), DuelSim.SpawnFoe, new Vector2(1.6f, 1.6f), -18);
        }

        // ---------------------------------------------------------------- duelists

        static Transform Duelist(string name, Color color, Color deep, out Transform body, out Transform aimPivot, out SpriteRenderer[] tinted)
        {
            var root = new GameObject(name).transform;
            body = new GameObject("Body").transform;
            body.SetParent(root, false);
            float dia = Afterimage.Duelist.Radius * 2f;
            Sprite(body, "Halo", glow, Palette.WithAlpha(color, 0.45f), Vector2.zero, new Vector2(2.6f, 2.6f), 4);
            var shell = Sprite(body, "Shell", circle, color, Vector2.zero, new Vector2(dia, dia), 6);
            Sprite(body, "Inner", circle, deep, Vector2.zero, new Vector2(dia * 0.62f, dia * 0.62f), 7);
            Sprite(body, "Core", circle, Color.white, Vector2.zero, new Vector2(dia * 0.28f, dia * 0.28f), 8);
            aimPivot = new GameObject("Aim").transform;
            aimPivot.SetParent(body, false);
            var n = Sprite(aimPivot, "Notch", notch, color, new Vector2(0.72f, 0f), new Vector2(0.34f, 0.34f), 6);
            tinted = new[] { shell, n };
            return root;
        }

        static YouView BuildYou(MatchDirector director, PlayerInputBridge input)
        {
            var root = Duelist("You", Palette.You, Palette.YouDeep, out var body, out var aim, out var tinted);
            var view = root.gameObject.AddComponent<YouView>();
            view.director = director;
            view.input = input;
            view.body = body;
            view.aimPivot = aim;
            view.tinted = tinted;
            view.color = Palette.You;
            view.reticle = Sprite(null, "Reticle", crosshair, Palette.WithAlpha(Palette.You, 0.85f), Vector2.zero, new Vector2(0.75f, 0.75f), 40);

            var trail = new GameObject("Dash Trail").AddComponent<ParticleSystem>();
            trail.transform.SetParent(root, false);
            var main = trail.main;
            main.duration = Afterimage.Duelist.DashTime;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.35f;
            main.startSpeed = 0f;
            main.startSize = 0.7f;
            main.startColor = Palette.WithAlpha(Palette.You, 0.5f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = trail.emission; em.rateOverTime = 90f;
            var shape = trail.shape; shape.enabled = false;
            var sol = trail.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));
            var col = trail.colorOverLifetime; col.enabled = true;
            col.color = new Gradient { alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }, colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) } };
            var pr = trail.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = particleMat; pr.sortingOrder = 3;
            view.dashTrail = trail;
            return view;
        }

        static FoeView BuildFoe(MatchDirector director)
        {
            var root = Duelist("Foe (as seen)", Palette.Foe, Palette.FoeDeep, out var body, out var aim, out var tinted);
            var view = root.gameObject.AddComponent<FoeView>();
            view.director = director;
            view.body = body;
            view.aimPivot = aim;
            view.tinted = tinted;
            view.color = Palette.Foe;

            var echoRoot = new GameObject("Foe Echoes").transform;
            float dia = Afterimage.Duelist.Radius * 2f;
            view.echoes = new SpriteRenderer[6];
            for (int i = 0; i < view.echoes.Length; i++)
                view.echoes[i] = Sprite(echoRoot, $"Echo {i}", circle, Palette.WithAlpha(Palette.Foe, 0.2f), Vector2.zero, new Vector2(dia, dia), 2);

            view.possibilityRing = Sprite(root, "Possibility Ring", ring, Palette.WithAlpha(Palette.Foe, 0.25f), Vector2.zero, Vector2.one, 1);

            var label = new GameObject("Delay Label").AddComponent<TextMeshPro>();
            label.text = "-0.00s";
            label.fontSize = 4.4f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Palette.WithAlpha(Palette.Foe, 0.9f);
            label.rectTransform.sizeDelta = new Vector2(4f, 1f);
            label.GetComponent<MeshRenderer>().sortingOrder = 45;
            view.delayLabel = label;
            return view;
        }

        static BulletView BuildBullets(MatchDirector director)
        {
            var view = new GameObject("Bullets (as seen)").AddComponent<BulletView>();
            view.director = director;
            view.yourColor = Palette.You;
            view.foeColor = Palette.Foe;
            var proto = Sprite(view.transform, "Bullet Prototype", streak, Color.white, Vector2.zero, Vector2.one, 20);
            proto.gameObject.SetActive(false);
            view.prefab = proto;
            return view;
        }

        static LightRingView BuildRings(MatchDirector director, AudioDirector audio)
        {
            var view = new GameObject("Light Rings").AddComponent<LightRingView>();
            view.director = director;
            view.audioDirector = audio;
            var proto = Sprite(view.transform, "Ring Prototype", ring, Color.white, Vector2.zero, Vector2.one, 0);
            proto.gameObject.SetActive(false);
            view.prefab = proto;
            return view;
        }

        static FeelDirector BuildFeel(MatchDirector director, CameraShake shake)
        {
            var feel = new GameObject("Feel").AddComponent<FeelDirector>();
            feel.director = director;
            feel.shake = shake;

            var ps = new GameObject("Sparks").AddComponent<ParticleSystem>();
            ps.transform.SetParent(feel.transform, false);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.dampen = 0.12f; limit.limit = 0.5f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var pr = ps.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = particleMat; pr.sortingOrder = 30;
            feel.sparks = ps;

            var callout = new GameObject("Callout Prototype").AddComponent<TextMeshPro>();
            callout.transform.SetParent(feel.transform, false);
            callout.fontSize = 4.5f;
            callout.fontStyle = FontStyles.Bold;
            callout.alignment = TextAlignmentOptions.Center;
            callout.rectTransform.sizeDelta = new Vector2(10f, 2f);
            callout.GetComponent<MeshRenderer>().sortingOrder = 50;
            callout.gameObject.SetActive(false);
            feel.calloutPrefab = callout;
            return feel;
        }

        static void EnsureTmp()
        {
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null) return;
            TMP_PackageResourceImporter.ImportResources(true, false, false);
            AssetDatabase.Refresh();
        }
    }
}
