using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PS = UnityEngine.ParticleSystem;

namespace KDMonteal.RewardFX.Editor
{
    /// <summary>
    /// Generates every material, effect prefab and the demo scene of the pack.
    /// Menu: Tools > kdmonteal > Casual Reward FX > Rebuild All
    /// </summary>
    public static class RewardFXBuilder
    {
        const string Root = "Assets/kdmonteal/CasualRewardFX";
        const string TexDir = Root + "/Textures";
        const string MatDir = Root + "/Materials";
        const string RewardDir = Root + "/Prefabs/Reward";
        const string HolidayDir = Root + "/Prefabs/Holiday";
        const string ScenePath = Root + "/Scenes/Demo_RewardFX.unity";
        const int SortOrder = 100;

        static readonly Color Gold = new Color(1f, 0.84f, 0.25f);
        static readonly Color Pink = new Color32(0xFF, 0x5C, 0x9A, 0xFF);
        static readonly Color Yellow = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
        static readonly Color Cyan = new Color32(0x3B, 0xCE, 0xAC, 0xFF);
        static readonly Color Purple = new Color32(0x8C, 0x6B, 0xFF, 0xFF);
        static readonly Color Orange = new Color32(0xFF, 0x9F, 0x1C, 0xFF);
        static readonly Color Blue = new Color32(0x3A, 0x86, 0xFF, 0xFF);
        static readonly Color XRed = new Color32(0xE6, 0x39, 0x46, 0xFF);
        static readonly Color XGreen = new Color32(0x2A, 0x9D, 0x5C, 0xFF);

        static readonly Dictionary<string, Material> s_Mats = new Dictionary<string, Material>();

        [MenuItem("Tools/kdmonteal/Casual Reward FX/Rebuild All (materials, prefabs, demo)")]
        public static void BuildAll()
        {
            s_Mats.Clear();
            EnsureFolders();
            SetupTextures();
            var reward = BuildRewardEffects();
            var holiday = BuildHolidayEffects();
            AssetDatabase.SaveAssets();
            BuildDemoScene(reward, holiday);
            AssetDatabase.Refresh();
            Debug.Log($"[Casual Reward FX] Built {reward.Count + holiday.Count} effects and the demo scene.");
        }

        [InitializeOnLoadMethod]
        static void AutoBuildOnFirstImport()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (!AssetDatabase.IsValidFolder(Root)) return;
                if (File.Exists(RewardDir + "/FX_CoinBurst.prefab")) return;
                BuildAll();
            };
        }

        // ------------------------------------------------------------------ setup

        static void EnsureFolders()
        {
            foreach (var p in new[] { MatDir, RewardDir, HolidayDir, Root + "/Scenes" })
            {
                if (AssetDatabase.IsValidFolder(p)) continue;
                var parent = Path.GetDirectoryName(p).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
            }
        }

        static void SetupTextures()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir });
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (imp == null) continue;
                bool isUI = path.Contains("/UI/");
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = !isUI;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 256;
                imp.textureCompression = TextureImporterCompression.Compressed;
                var settings = new TextureImporterSettings();
                imp.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(settings);
                string file = Path.GetFileNameWithoutExtension(path);
                if (file == "UI_Button") imp.spriteBorder = new Vector4(40, 40, 40, 40);
                else if (file == "UI_Panel") imp.spriteBorder = new Vector4(48, 48, 48, 48);
                imp.SaveAndReimport();
            }
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}.png");
        static Sprite Spr(string path) => AssetDatabase.LoadAssetAtPath<Sprite>($"{TexDir}/{path}.png");

        /// <summary>Material for a texture. additive = glow look, otherwise alpha blended.</summary>
        static Material Mat(string tex, bool additive)
        {
            string key = $"M_{tex.Replace("FX_", "")}_{(additive ? "Add" : "Alpha")}";
            if (s_Mats.TryGetValue(key, out var cached)) return cached;
            string path = $"{MatDir}/{key}.mat";
            var shader = Shader.Find("KDM/FX/ParticleUnlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_MainTex", Tex(tex));
            m.SetColor("_TintColor", Color.white);
            m.SetFloat("_Intensity", 1f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.renderQueue = 3000;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            s_Mats[key] = m;
            return m;
        }

        // ------------------------------------------------------------------ particle helpers

        static PS Sys(string name, Transform parent, Material mat, int orderOffset = 0)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<PS>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = true;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.startSize = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 300;
            var em = ps.emission;
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = SortOrder + orderOffset;
            r.maxParticleSize = 3f;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (mat == null) r.enabled = false;
            return ps;
        }

        /// <summary>Empty root system (no particles) used to group child effects.</summary>
        static PS Container(string name, float duration = 1f)
        {
            var ps = Sys(name, null, null);
            var em = ps.emission; em.enabled = false;
            var main = ps.main; main.duration = duration;
            return ps;
        }

        static void Burst(PS ps, int count, float time = 0f)
        {
            var em = ps.emission;
            var list = new List<PS.Burst>();
            for (int i = 0; i < em.burstCount; i++) list.Add(em.GetBurst(i));
            list.Add(new PS.Burst(time, new PS.MinMaxCurve(count)));
            em.SetBursts(list.ToArray());
        }

        static PS.MinMaxCurve R(float a, float b) => new PS.MinMaxCurve(a, b);
        static PS.MinMaxCurve Deg(float a, float b) => new PS.MinMaxCurve(a * Mathf.Deg2Rad, b * Mathf.Deg2Rad);

        static Gradient Grad(Color a, Color b, float fadeInEnd = 0f, float fadeOutStart = 0.7f)
        {
            var g = new Gradient();
            var alphas = new List<GradientAlphaKey>();
            if (fadeInEnd > 0f) { alphas.Add(new GradientAlphaKey(0f, 0f)); alphas.Add(new GradientAlphaKey(1f, fadeInEnd)); }
            else alphas.Add(new GradientAlphaKey(1f, 0f));
            alphas.Add(new GradientAlphaKey(1f, Mathf.Max(fadeInEnd + 0.01f, fadeOutStart)));
            alphas.Add(new GradientAlphaKey(0f, 1f));
            g.SetKeys(new[] { new GradientColorKey(a, 0f), new GradientColorKey(b, 1f) }, alphas.ToArray());
            return g;
        }

        static PS.MinMaxGradient Palette(params Color[] colors)
        {
            var g = new Gradient { mode = GradientMode.Fixed };
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / colors.Length);
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return new PS.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
        }

        static void ColorLife(PS ps, Gradient g)
        {
            var col = ps.colorOverLifetime; col.enabled = true; col.color = new PS.MinMaxGradient(g);
        }

        static void Fade(PS ps, float fadeOutStart = 0.7f, float fadeInEnd = 0f) => ColorLife(ps, Grad(Color.white, Color.white, fadeInEnd, fadeOutStart));

        static AnimationCurve Curve(params float[] tv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i + 1 < tv.Length; i += 2) c.AddKey(new Keyframe(tv[i], tv[i + 1]));
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        static void SizeLife(PS ps, AnimationCurve c)
        {
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new PS.MinMaxCurve(1f, c);
        }

        static AnimationCurve Shrink => Curve(0f, 1f, 1f, 0f);
        static AnimationCurve PopInOut => Curve(0f, 0f, 0.2f, 1f, 1f, 0f);
        static AnimationCurve Grow => Curve(0f, 0.2f, 1f, 1f);

        static void ConeUp(PS ps, float angle, float radius = 0.05f)
        {
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = angle; sh.radius = radius; sh.rotation = new Vector3(-90f, 0f, 0f);
        }

        static void Circle(PS ps, float radius, float thickness = 1f)
        {
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle;
            sh.radius = radius; sh.radiusThickness = thickness; sh.rotation = Vector3.zero;
        }

        static void Box(PS ps, Vector3 size, Vector3 pos)
        {
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            // A zero Z scale also zeroes the emission direction, so particles would not move.
            if (size.z <= 0f) size.z = 1f;
            sh.scale = size; sh.position = pos; sh.rotation = Vector3.zero;
        }

        static void Drag(PS ps, float limit, float dampen)
        {
            var l = ps.limitVelocityOverLifetime; l.enabled = true; l.limit = limit; l.dampen = dampen;
        }

        static void Spin(PS ps, float minDeg, float maxDeg)
        {
            var r = ps.rotationOverLifetime; r.enabled = true; r.z = Deg(minDeg, maxDeg);
        }

        static void Noise(PS ps, float strength, float freq)
        {
            var n = ps.noise; n.enabled = true; n.strength = strength; n.frequency = freq; n.scrollSpeed = 0.3f;
            n.quality = ParticleSystemNoiseQuality.Medium;
        }

        static void Velocity(PS ps, Vector2 minV, Vector2 maxV)
        {
            var v = ps.velocityOverLifetime; v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = R(minV.x, maxV.x); v.y = R(minV.y, maxV.y); v.z = R(0f, 0f);
        }

        static void Flip3D(PS ps)
        {
            // Coin / confetti "spinning" look: squash X over time.
            var s = ps.sizeOverLifetime; s.enabled = true; s.separateAxes = true;
            var a = Curve(0f, 1f, 0.25f, 0.15f, 0.5f, 1f, 0.75f, 0.15f, 1f, 1f);
            var b = Curve(0f, 0.15f, 0.25f, 1f, 0.5f, 0.15f, 0.75f, 1f, 1f, 0.15f);
            s.x = new PS.MinMaxCurve(1f, a, b);
            s.y = new PS.MinMaxCurve(1f);
            s.z = new PS.MinMaxCurve(1f);
        }

        static PS Flash(Transform parent, Color c, float size = 3f, float life = 0.3f, float delay = 0f)
        {
            var ps = Sys("Flash", parent, Mat("FX_SoftGlow", true), -1);
            var m = ps.main; m.startLifetime = life; m.startSize = size; m.startColor = c; m.startDelay = delay;
            Burst(ps, 1);
            SizeLife(ps, Curve(0f, 0.4f, 1f, 1f));
            Fade(ps, 0.2f);
            return ps;
        }

        static PS Sparkles(Transform parent, int count, Color a, Color b, float speedMin = 2f, float speedMax = 5f, float sizeMin = 0.2f, float sizeMax = 0.45f)
        {
            var ps = Sys("Sparkles", parent, Mat("FX_Sparkle", true), 2);
            var m = ps.main; m.startLifetime = R(0.4f, 0.8f); m.startSpeed = R(speedMin, speedMax);
            m.startSize = R(sizeMin, sizeMax); m.startColor = new PS.MinMaxGradient(a, b); m.startRotation = Deg(0, 360);
            Circle(ps, 0.2f);
            Burst(ps, count);
            Drag(ps, 0.5f, 0.12f);
            SizeLife(ps, Shrink);
            return ps;
        }

        static PS RingWave(Transform parent, Color c, float size, float life, float delay = 0f)
        {
            var ps = Sys("Ring", parent, Mat("FX_Ring", true), 1);
            var m = ps.main; m.startLifetime = life; m.startSize = size; m.startColor = c; m.startDelay = delay;
            Burst(ps, 1);
            SizeLife(ps, Curve(0f, 0.1f, 1f, 1f));
            Fade(ps, 0.3f);
            return ps;
        }

        static PS Coins(Transform parent, string name, int count, float speedMin, float speedMax, float size = 0.55f)
        {
            var ps = Sys(name, parent, Mat("FX_Coin", false), 3);
            var m = ps.main; m.startLifetime = R(0.9f, 1.3f); m.startSpeed = R(speedMin, speedMax);
            m.startSize = R(size * 0.8f, size * 1.2f); m.gravityModifier = 0.45f;
            ConeUp(ps, 35f, 0.1f);
            Burst(ps, count);
            Flip3D(ps);
            Fade(ps, 0.8f);
            return ps;
        }

        static GameObject Save(PS root, string dir)
        {
            var go = root.gameObject;
            if (go.GetComponent<FXAutoReturn>() == null) go.AddComponent<FXAutoReturn>();
            string path = $"{dir}/{go.name}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ REWARD EFFECTS

        static List<GameObject> BuildRewardEffects()
        {
            var list = new List<GameObject>();

            // 1. Coin Burst
            {
                var root = Coins(null, "FX_CoinBurst", 18, 5f, 9f);
                Flash(root.transform, Gold, 3f);
                Sparkles(root.transform, 10, Color.white, Yellow);
                list.Add(Save(root, RewardDir));
            }
            // 2. Coin Rain
            {
                var root = Sys("FX_CoinRain", null, Mat("FX_Coin", false), 3);
                var m = root.main; m.duration = 1.5f; m.startLifetime = 3f; m.startSpeed = R(0f, 1f);
                m.startSize = R(0.45f, 0.65f); m.gravityModifier = 0.25f;
                Box(root, new Vector3(9f, 0.1f, 0f), new Vector3(0f, 5.4f, 0f));
                var em = root.emission; em.rateOverTime = 26f;
                Flip3D(root);
                Fade(root, 0.85f);
                list.Add(Save(root, RewardDir));
            }
            // 3. Star Burst
            {
                var root = Sys("FX_StarBurst", null, Mat("FX_Star", false), 3);
                var m = root.main; m.startLifetime = R(0.7f, 1f); m.startSpeed = R(4f, 7f);
                m.startSize = R(0.4f, 0.75f); m.startColor = new PS.MinMaxGradient(Gold, Yellow); m.startRotation = Deg(-30, 30);
                Circle(root, 0.1f);
                Burst(root, 12);
                Drag(root, 0.5f, 0.15f);
                Spin(root, -180, 180);
                SizeLife(root, Curve(0f, 0.6f, 0.15f, 1.15f, 0.6f, 1f, 1f, 0f));
                Flash(root.transform, Gold, 3.2f);
                RingWave(root.transform, Yellow, 4f, 0.45f);
                list.Add(Save(root, RewardDir));
            }
            // 4. Sparkle Twinkle (loop)
            {
                var root = Sys("FX_SparkleTwinkle", null, Mat("FX_Sparkle", true), 2);
                var m = root.main; m.loop = true; m.duration = 2f; m.startLifetime = R(0.6f, 1f);
                m.startSize = R(0.45f, 0.95f); m.startRotation = Deg(0, 90); m.startColor = new PS.MinMaxGradient(Color.white, Yellow);
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                Circle(root, 1.3f);
                var em = root.emission; em.rateOverTime = 20f;
                Burst(root, 6);
                SizeLife(root, PopInOut);
                list.Add(Save(root, RewardDir));
            }
            // 5. Confetti Burst
            {
                var root = Confetti(null, "FX_ConfettiBurst", 60, Palette(Pink, Yellow, Cyan, Purple, Orange), 60f, 7f, 12f);
                var dots = Confetti(root.transform, "Dots", 30, Palette(Pink, Yellow, Cyan, Purple, Orange), 60f, 6f, 11f, true);
                Flash(root.transform, Color.white, 2.5f, 0.2f);
                list.Add(Save(root, RewardDir));
            }
            // 6. Confetti Cannon (two cannons from the bottom)
            {
                var root = Container("FX_ConfettiCannon", 1f);
                var pal = Palette(Pink, Yellow, Cyan, Purple, Orange);
                for (int side = -1; side <= 1; side += 2)
                {
                    var c = Confetti(root.transform, side < 0 ? "CannonLeft" : "CannonRight", 55, pal, 12f, 11f, 15f);
                    c.transform.localPosition = new Vector3(4.2f * side, -4.6f, 0f);
                    c.transform.localRotation = Quaternion.Euler(0f, 0f, 20f * side);
                    var d = Confetti(c.transform, "Dots", 25, pal, 12f, 10f, 14f, true);
                    d.transform.localPosition = Vector3.zero;
                }
                list.Add(Save(root, RewardDir));
            }
            // 7. Level Up
            {
                var root = Sys("FX_LevelUp", null, Mat("FX_Streak", true), 1);
                var m = root.main; m.duration = 0.8f; m.startLifetime = R(0.6f, 1f); m.startSpeed = 0f;
                m.startSize3D = true; m.startSizeX = R(0.25f, 0.4f); m.startSizeY = R(1.4f, 2.4f); m.startSizeZ = 1f;
                m.startColor = new PS.MinMaxGradient(Gold, Color.white);
                Box(root, new Vector3(2f, 0.1f, 0f), new Vector3(0f, -1f, 0f));
                Velocity(root, new Vector2(0f, 4f), new Vector2(0f, 7f));
                var em = root.emission; em.rateOverTime = 26f;
                // Streak texture is already vertical: plain billboards read as a rising light pillar.
                Fade(root, 0.5f, 0.15f);
                var ring = RingWave(root.transform, Gold, 4.5f, 0.6f);
                ring.transform.localPosition = new Vector3(0f, -1f, 0f);
                var sp = Sparkles(root.transform, 22, Color.white, Gold, 2f, 4f);
                var sps = sp.shape; sps.shapeType = ParticleSystemShapeType.Box; sps.scale = new Vector3(2f, 0.1f, 1f); sps.position = new Vector3(0, -1f, 0); sps.rotation = Vector3.zero;
                var spm = sp.main; spm.startLifetime = R(0.8f, 1.3f); spm.startSpeed = 0f;
                Velocity(sp, new Vector2(-0.3f, 2f), new Vector2(0.3f, 4.5f));
                var lv = sp.limitVelocityOverLifetime; lv.enabled = false;
                Noise(sp, 0.5f, 1f);
                Flash(root.transform, Gold, 3.5f, 0.4f);
                list.Add(Save(root, RewardDir));
            }
            // 8. Combo Ring
            {
                var root = RingWave(null, Orange, 5f, 0.45f);
                root.gameObject.name = "FX_ComboRing";
                RingWave(root.transform, Pink, 3.5f, 0.4f, 0.08f);
                Flash(root.transform, Orange, 2.6f, 0.25f);
                var dots = Sys("Streaks", root.transform, Mat("FX_Circle", true), 2);
                var m = dots.main; m.startLifetime = R(0.25f, 0.35f); m.startSpeed = R(7f, 10f); m.startSize = R(0.1f, 0.16f);
                m.startColor = new PS.MinMaxGradient(Yellow, Orange);
                Circle(dots, 0.3f, 0f);
                Burst(dots, 16);
                var dr = dots.GetComponent<ParticleSystemRenderer>(); dr.renderMode = ParticleSystemRenderMode.Stretch; dr.velocityScale = 0.08f; dr.lengthScale = 1f;
                SizeLife(dots, Shrink);
                list.Add(Save(root, RewardDir));
            }
            // 9. Heart Pop
            {
                var root = Sys("FX_HeartPop", null, Mat("FX_Heart", false), 3);
                var m = root.main; m.startLifetime = R(1.1f, 1.5f); m.startSpeed = R(2f, 4f); m.startSize = R(0.35f, 0.6f);
                m.startColor = new PS.MinMaxGradient(Pink, new Color32(0xFF, 0x3B, 0x6B, 0xFF)); m.gravityModifier = -0.04f;
                m.startRotation = Deg(-20, 20);
                ConeUp(root, 45f, 0.2f);
                Burst(root, 10);
                Drag(root, 0.8f, 0.1f);
                SizeLife(root, Curve(0f, 0f, 0.15f, 1.2f, 0.3f, 1f, 1f, 0.8f));
                Fade(root, 0.6f);
                Noise(root, 0.3f, 0.8f);
                Sparkles(root.transform, 8, Color.white, Pink);
                list.Add(Save(root, RewardDir));
            }
            // 10. Gem Shine (loop)
            {
                var root = Sys("FX_GemShine", null, Mat("FX_SoftGlow", true), -1);
                var m = root.main; m.loop = true; m.duration = 2f; m.startLifetime = 1f; m.startSize = 2.4f;
                m.startColor = new Color(0.4f, 0.9f, 1f, 0.7f); m.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = root.emission; em.rateOverTime = 1.6f;
                Burst(root, 1);
                SizeLife(root, Curve(0f, 0.7f, 1f, 1f));
                Fade(root, 0.5f, 0.3f);
                var sp = Sys("Glints", root.transform, Mat("FX_Sparkle", true), 2);
                var sm = sp.main; sm.loop = true; sm.duration = 2f; sm.startLifetime = R(0.4f, 0.6f); sm.startSize = R(0.35f, 0.7f);
                sm.startRotation = Deg(0, 45); sm.simulationSpace = ParticleSystemSimulationSpace.Local;
                Circle(sp, 0.7f);
                var sem = sp.emission; sem.rateOverTime = 8f;
                SizeLife(sp, PopInOut);
                list.Add(Save(root, RewardDir));
            }
            // 11. Chest Open
            {
                var root = Sys("FX_ChestOpen", null, Mat("FX_Rays", true), -2);
                var m = root.main; m.duration = 1.2f; m.startLifetime = 1.4f; m.startSize = 6f; m.startColor = new Color(1f, 0.88f, 0.4f, 0.9f);
                m.startRotation = Deg(0, 360);
                Burst(root, 1);
                Spin(root, 30, 30);
                SizeLife(root, Curve(0f, 0f, 0.25f, 1f, 1f, 1.1f));
                Fade(root, 0.55f);
                Flash(root.transform, Gold, 4f, 0.5f);
                var c = Coins(root.transform, "Coins", 12, 6f, 9f, 0.5f);
                var cm = c.main; cm.startDelay = 0.1f;
                Sparkles(root.transform, 16, Color.white, Gold, 3f, 6f);
                list.Add(Save(root, RewardDir));
            }
            // 12. Pickup Glint
            {
                var root = Sys("FX_PickupGlint", null, Mat("FX_Sparkle", true), 2);
                var m = root.main; m.startLifetime = 0.3f; m.startSize = 1.3f; m.startRotation = Deg(0, 45);
                Burst(root, 1);
                SizeLife(root, Curve(0f, 0.2f, 0.3f, 1f, 1f, 0f));
                Flash(root.transform, new Color(1f, 0.95f, 0.7f, 0.8f), 1.4f, 0.2f);
                var d = Sys("Dots", root.transform, Mat("FX_Circle", true), 1);
                var dm = d.main; dm.startLifetime = R(0.25f, 0.35f); dm.startSpeed = R(2.5f, 4f); dm.startSize = R(0.06f, 0.1f);
                dm.startColor = new PS.MinMaxGradient(Color.white, Yellow);
                Circle(d, 0.1f);
                Burst(d, 6);
                SizeLife(d, Shrink);
                list.Add(Save(root, RewardDir));
            }
            // 13. Magic Trail (loop, attach to a moving object)
            {
                var root = Sys("FX_MagicTrail", null, Mat("FX_Sparkle", true), 2);
                var m = root.main; m.loop = true; m.duration = 2f; m.startLifetime = R(0.5f, 0.8f); m.startSpeed = R(0f, 0.4f);
                m.startSize = R(0.25f, 0.5f); m.startRotation = Deg(0, 90);
                m.startColor = new PS.MinMaxGradient(Purple, Cyan);
                Circle(root, 0.15f);
                var em = root.emission; em.rateOverTime = 10f; em.rateOverDistance = 14f;
                SizeLife(root, Shrink);
                Noise(root, 0.4f, 1.2f);
                var head = Sys("Head", root.transform, Mat("FX_SoftGlow", true), -1);
                var hm = head.main; hm.loop = true; hm.duration = 2f; hm.startLifetime = 0.15f; hm.startSize = 0.9f;
                hm.startColor = new Color(0.7f, 0.6f, 1f, 0.8f); hm.simulationSpace = ParticleSystemSimulationSpace.Local;
                var hem = head.emission; hem.rateOverTime = 25f;
                list.Add(Save(root, RewardDir));
            }
            // 14. Button Click Pop
            {
                var root = RingWave(null, Color.white, 1.4f, 0.3f);
                root.gameObject.name = "FX_ButtonClickPop";
                var d = Sys("Dots", root.transform, Mat("FX_Circle", true), 2);
                var dm = d.main; dm.startLifetime = R(0.2f, 0.3f); dm.startSpeed = R(3f, 4.5f); dm.startSize = R(0.08f, 0.13f);
                dm.startColor = new PS.MinMaxGradient(Color.white, Yellow);
                Circle(d, 0.2f, 0f);
                Burst(d, 8);
                var dr = d.GetComponent<ParticleSystemRenderer>(); dr.renderMode = ParticleSystemRenderMode.Stretch; dr.velocityScale = 0.06f;
                SizeLife(d, Shrink);
                list.Add(Save(root, RewardDir));
            }
            // 15. Reward Glow (loop, behind an item)
            {
                var root = Sys("FX_RewardGlowLoop", null, Mat("FX_Rays", true), -3);
                var m = root.main; m.loop = true; m.duration = 4f; m.startLifetime = 4f; m.startSize = 5f;
                m.startColor = new Color(1f, 0.85f, 0.35f, 0.6f); m.startRotation = Deg(0, 360);
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                var em = root.emission; em.rateOverTime = 0.5f;
                Burst(root, 1);
                Spin(root, 20, 20);
                Fade(root, 0.75f, 0.12f);
                var glow = Sys("Glow", root.transform, Mat("FX_SoftGlow", true), -2);
                var gm = glow.main; gm.loop = true; gm.duration = 2f; gm.startLifetime = 1.2f; gm.startSize = 3.4f;
                gm.startColor = new Color(1f, 0.8f, 0.3f, 0.5f); gm.simulationSpace = ParticleSystemSimulationSpace.Local;
                var gem = glow.emission; gem.rateOverTime = 1.5f;
                Burst(glow, 1);
                SizeLife(glow, Curve(0f, 0.8f, 1f, 1f));
                Fade(glow, 0.5f, 0.3f);
                var orb = Sys("Orbit", root.transform, Mat("FX_Sparkle", true), 2);
                var om = orb.main; om.loop = true; om.duration = 2f; om.startLifetime = 1.2f; om.startSize = R(0.25f, 0.45f);
                om.simulationSpace = ParticleSystemSimulationSpace.Local; om.startColor = new PS.MinMaxGradient(Color.white, Yellow);
                Circle(orb, 1.5f, 0f);
                var oem = orb.emission; oem.rateOverTime = 8f;
                var vel = orb.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = 0f; vel.y = 0f; vel.z = 0f; vel.orbitalZ = 1.2f;
                SizeLife(orb, PopInOut);
                list.Add(Save(root, RewardDir));
            }
            return list;
        }

        static PS Confetti(Transform parent, string name, int count, PS.MinMaxGradient colors, float angle, float speedMin, float speedMax, bool dots = false)
        {
            var ps = Sys(name, parent, Mat(dots ? "FX_ConfettiDot" : "FX_ConfettiRect", false), dots ? 4 : 3);
            var m = ps.main; m.startLifetime = R(2.2f, 3f); m.startSpeed = R(speedMin, speedMax);
            m.startColor = colors; m.gravityModifier = 0.35f; m.maxParticles = 400;
            if (dots) m.startSize = R(0.1f, 0.16f);
            else { m.startSize3D = true; m.startSizeX = R(0.12f, 0.16f); m.startSizeY = R(0.22f, 0.3f); m.startSizeZ = 1f; }
            m.startRotation3D = true;
            m.startRotationX = Deg(0, 360); m.startRotationY = Deg(0, 360); m.startRotationZ = Deg(0, 360);
            ConeUp(ps, angle, 0.1f);
            Burst(ps, count);
            Drag(ps, 2.2f, 0.12f);
            Noise(ps, 0.6f, 0.8f);
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
            rot.x = Deg(-400, 400); rot.y = Deg(-400, 400); rot.z = Deg(-200, 200);
            Fade(ps, 0.8f);
            return ps;
        }

        // ------------------------------------------------------------------ HOLIDAY EFFECTS

        static List<GameObject> BuildHolidayEffects()
        {
            var list = new List<GameObject>();
            var xmas = Palette(XRed, XGreen, Gold, Color.white);
            var fire = Palette(Pink, Yellow, Cyan, Purple, Orange, XRed, XGreen);

            list.Add(Save(Firework("FX_FireworkBurst", fire, false), HolidayDir));
            list.Add(Save(Firework("FX_FireworkShow", fire, true), HolidayDir));

            // Snowfall (loop)
            {
                var root = Sys("FX_Snowfall", null, Mat("FX_Snowflake", false), 5);
                var m = root.main; m.loop = true; m.prewarm = true; m.duration = 5f; m.startLifetime = 8f;
                m.startSize = R(0.12f, 0.32f); m.startRotation = Deg(0, 360); m.maxParticles = 500;
                m.startColor = new Color(1f, 1f, 1f, 0.9f);
                Box(root, new Vector3(20f, 0.2f, 0f), Vector3.zero);
                var em = root.emission; em.rateOverTime = 32f;
                Velocity(root, new Vector2(-0.2f, -1.6f), new Vector2(0.3f, -0.8f));
                Noise(root, 0.45f, 0.3f);
                Spin(root, -40, 40);
                Fade(root, 0.9f, 0.05f);
                list.Add(Save(root, HolidayDir));
            }
            // Snow Puff
            {
                var root = Sys("FX_SnowPuff", null, Mat("FX_Snowflake", false), 3);
                var m = root.main; m.startLifetime = R(0.8f, 1.2f); m.startSpeed = R(2f, 5f); m.startSize = R(0.2f, 0.4f);
                m.startRotation = Deg(0, 360); m.gravityModifier = 0.08f;
                Circle(root, 0.2f);
                Burst(root, 24);
                Drag(root, 0.6f, 0.15f);
                Spin(root, -120, 120);
                SizeLife(root, Curve(0f, 1f, 0.7f, 0.9f, 1f, 0f));
                Flash(root.transform, new Color(0.85f, 0.95f, 1f, 0.8f), 2.6f, 0.35f);
                list.Add(Save(root, HolidayDir));
            }
            // Gift Open
            {
                var root = Sys("FX_GiftOpen", null, Mat("FX_Rays", true), -2);
                var m = root.main; m.duration = 1.2f; m.startLifetime = 1.3f; m.startSize = 5.5f; m.startColor = new Color(1f, 0.9f, 0.6f, 0.8f);
                m.startRotation = Deg(0, 360);
                Burst(root, 1);
                Spin(root, 35, 35);
                SizeLife(root, Curve(0f, 0f, 0.25f, 1f, 1f, 1.1f));
                Fade(root, 0.5f);
                Flash(root.transform, Color.white, 3.5f, 0.35f);
                var candy = Sys("Candy", root.transform, Mat("FX_CandyCane", false), 4);
                var cm = candy.main; cm.startLifetime = R(1f, 1.4f); cm.startSpeed = R(5f, 8f); cm.startSize = R(0.45f, 0.65f);
                cm.startRotation = Deg(0, 360); cm.gravityModifier = 0.5f;
                ConeUp(candy, 40f, 0.2f); Burst(candy, 6); Spin(candy, -300, 300); Fade(candy, 0.8f);
                var stars = Sys("Stars", root.transform, Mat("FX_Star", false), 4);
                var sm = stars.main; sm.startLifetime = R(0.8f, 1.1f); sm.startSpeed = R(4f, 7f); sm.startSize = R(0.3f, 0.5f);
                sm.startColor = new PS.MinMaxGradient(Gold, Yellow);
                ConeUp(stars, 55f, 0.2f); Burst(stars, 8); Drag(stars, 0.6f, 0.12f); Spin(stars, -200, 200); SizeLife(stars, Shrink);
                var conf = Confetti(root.transform, "Confetti", 40, xmas, 45f, 7f, 11f);
                list.Add(Save(root, HolidayDir));
            }
            // Candy Burst
            {
                var root = Sys("FX_CandyBurst", null, Mat("FX_CandyCane", false), 4);
                var m = root.main; m.startLifetime = R(1f, 1.4f); m.startSpeed = R(4f, 8f); m.startSize = R(0.45f, 0.7f);
                m.startRotation = Deg(0, 360); m.gravityModifier = 0.45f;
                Circle(root, 0.2f);
                Burst(root, 14);
                Spin(root, -360, 360);
                Fade(root, 0.8f);
                var dots = Sys("Dots", root.transform, Mat("FX_Circle", false), 3);
                var dm = dots.main; dm.startLifetime = R(0.6f, 0.9f); dm.startSpeed = R(3f, 6f); dm.startSize = R(0.1f, 0.18f);
                dm.startColor = Palette(XRed, Color.white); dm.gravityModifier = 0.3f;
                Circle(dots, 0.2f); Burst(dots, 20); SizeLife(dots, Shrink);
                Flash(root.transform, new Color(1f, 0.6f, 0.65f, 0.8f), 2.5f, 0.25f);
                list.Add(Save(root, HolidayDir));
            }
            // Holiday Confetti (celebration rain)
            {
                var root = Confetti(null, "FX_HolidayConfetti", 0, xmas, 0f, 0f, 1f);
                var m = root.main; m.duration = 1.4f; m.startLifetime = R(3f, 4f); m.gravityModifier = 0.25f;
                var em = root.emission; em.SetBursts(new PS.Burst[0]); em.rateOverTime = 70f;
                Box(root, new Vector3(11f, 0.1f, 0f), new Vector3(0f, 5.8f, 0f));
                var flakes = Sys("Snowflakes", root.transform, Mat("FX_Snowflake", false), 5);
                var fm = flakes.main; fm.duration = 1.4f; fm.startLifetime = R(3f, 4f); fm.startSize = R(0.2f, 0.35f);
                fm.gravityModifier = 0.1f; fm.startRotation = Deg(0, 360);
                Box(flakes, new Vector3(11f, 0.1f, 0f), new Vector3(0f, 5.8f, 0f));
                var fem = flakes.emission; fem.rateOverTime = 14f;
                Spin(flakes, -90, 90); Noise(flakes, 0.5f, 0.5f); Fade(flakes, 0.85f);
                list.Add(Save(root, HolidayDir));
            }
            return list;
        }

        static PS Firework(string name, PS.MinMaxGradient colors, bool show)
        {
            var root = Sys(name, null, Mat("FX_SoftGlow", true), 2);
            var m = root.main; m.startLifetime = show ? R(0.8f, 1f) : 0.9f; m.startSpeed = show ? R(8f, 10f) : 9.5f;
            m.startSize = 0.35f; m.startColor = colors; m.gravityModifier = 0.25f;
            m.duration = show ? 3f : 1f; m.loop = show;
            if (show)
            {
                Box(root, new Vector3(7f, 0.1f, 0f), new Vector3(0f, -4.8f, 0f));
                m.startSpeed = 0f;
                Velocity(root, new Vector2(-0.4f, 8f), new Vector2(0.4f, 10f));
                var em = root.emission; em.rateOverTime = 2.2f;
                Burst(root, 1);
            }
            else
            {
                ConeUp(root, 4f, 0.05f);
                var sh = root.shape; sh.position = new Vector3(0f, -4.8f, 0f);
                Burst(root, 1);
            }
            var trails = root.trails; trails.enabled = true; trails.ratio = 1f; trails.lifetime = 0.35f;
            trails.widthOverTrail = new PS.MinMaxCurve(1f, Curve(0f, 0.25f, 1f, 0f)); trails.inheritParticleColor = true;
            trails.dieWithParticles = true; trails.minVertexDistance = 0.05f;
            root.GetComponent<ParticleSystemRenderer>().trailMaterial = Mat("FX_Circle", true);

            var boom = Sys("Explosion", root.transform, Mat("FX_Sparkle", true), 3);
            var bm = boom.main; bm.startLifetime = R(1f, 1.4f); bm.startSpeed = R(2.8f, 4.2f); bm.startSize = R(0.18f, 0.3f);
            bm.gravityModifier = 0.12f; bm.maxParticles = 1000; bm.startRotation = Deg(0, 90);
            var bsh = boom.shape; bsh.enabled = true; bsh.shapeType = ParticleSystemShapeType.Sphere; bsh.radius = 0.05f;
            Burst(boom, 70);
            Drag(boom, 1.2f, 0.06f);
            var bt = boom.trails; bt.enabled = true; bt.ratio = 0.6f; bt.lifetime = 0.25f; bt.inheritParticleColor = true;
            bt.widthOverTrail = new PS.MinMaxCurve(0.12f, Curve(0f, 1f, 1f, 0f)); bt.dieWithParticles = true;
            boom.GetComponent<ParticleSystemRenderer>().trailMaterial = Mat("FX_Circle", true);
            ColorLife(boom, Grad(Color.white, Color.white, 0f, 0.6f));
            SizeLife(boom, Curve(0f, 1f, 0.8f, 0.8f, 1f, 0f));

            var flash = Sys("BoomFlash", root.transform, Mat("FX_SoftGlow", true), 1);
            var fm = flash.main; fm.startLifetime = 0.25f; fm.startSize = 3f;
            Burst(flash, 1);
            Fade(flash, 0.2f);
            SizeLife(flash, Curve(0f, 0.5f, 1f, 1f));

            var subs = root.subEmitters; subs.enabled = true;
            subs.AddSubEmitter(boom, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor);
            subs.AddSubEmitter(flash, ParticleSystemSubEmitterType.Death, ParticleSystemSubEmitterProperties.InheritColor);
            return root;
        }

        // ------------------------------------------------------------------ DEMO SCENE

        static void BuildDemoScene(List<GameObject> reward, List<GameObject> holiday)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x24, 0x1A, 0x3D, 0xFF);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 5f;
            canvas.sortingOrder = 0;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var es = new GameObject("EventSystem", typeof(EventSystem));
            var inputModule = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            if (inputModule != null) es.AddComponent(inputModule); else es.AddComponent<StandaloneInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif

            var demoGo = new GameObject("RewardFX Demo");
            var demo = demoGo.AddComponent<RewardFXDemo>();
            demo.canvas = canvas;
            demo.worldCamera = cam;
            demo.rewardEffects = reward.ToArray();
            demo.holidayEffects = holiday.ToArray();
            demo.coinArrivalFX = reward.Find(p => p.name == "FX_PickupGlint");
            demo.starFX = reward.Find(p => p.name == "FX_StarBurst");
            demo.claimFX = reward.Find(p => p.name == "FX_ButtonClickPop");
            demo.snowfallFX = holiday.Find(p => p.name == "FX_Snowfall");
            demo.coinSprite = Spr("FX_Coin");
            demo.starSprite = Spr("FX_Star");
            demo.buttonSprite = Spr("UI/UI_Button");
            demo.panelSprite = Spr("UI/UI_Panel");
            demo.shineSprite = Spr("UI/UI_ShineBand");

            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
        }
    }
}
