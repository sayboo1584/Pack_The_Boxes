using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace KDMonteal.RewardFX
{
    /// <summary>
    /// Demo scene controller. Builds the showcase UI at runtime from the effect lists,
    /// so the scene stays tiny and easy to read. Not needed in your game.
    /// </summary>
    public class RewardFXDemo : MonoBehaviour
    {
        [Header("Effects")]
        public GameObject[] rewardEffects;
        public GameObject[] holidayEffects;
        public GameObject coinArrivalFX;
        public GameObject starFX;
        public GameObject claimFX;
        public GameObject snowfallFX;

        [Header("Sprites")]
        public Sprite coinSprite;
        public Sprite starSprite;
        public Sprite buttonSprite;
        public Sprite panelSprite;
        public Sprite shineSprite;

        [Header("Scene")]
        public Canvas canvas;
        public Camera worldCamera;
        public Vector3 playPosition = new Vector3(3f, 0f, 0f);
        public float loopPreviewSeconds = 5f;

        static readonly Color kPurple = new Color32(0x6C, 0x4B, 0xF5, 0xFF);
        static readonly Color kPink = new Color32(0xFF, 0x5C, 0x9A, 0xFF);
        static readonly Color kGreen = new Color32(0x2E, 0xC4, 0x7A, 0xFF);
        static readonly Color kOrange = new Color32(0xFF, 0x9F, 0x1C, 0xFF);
        static readonly Color kRed = new Color32(0xE6, 0x39, 0x46, 0xFF);
        static readonly Color kPanel = new Color32(0x33, 0x27, 0x55, 0xF0);

        Font m_Font;
        RectTransform m_Root, m_Grid, m_CoinTarget, m_ClaimButton, m_PlusButton;
        UICountUp m_Counter;
        UIFlyToTarget m_Fly;
        UIStarRating m_Stars;
        GameObject m_StarPanel;
        Text m_Caption;
        ParticleSystem m_Snow;
        Coroutine m_LoopRoutine;
        ParticleSystem m_CurrentLoop;
        Button m_TabReward, m_TabHoliday;

        void Start()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            m_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            m_Root = (RectTransform)canvas.transform;
            BuildUI();
            ShowTab(true);
        }

        // ---------- UI construction ----------

        void BuildUI()
        {
            var title = MakeText(m_Root, "Casual Reward & UI Juice FX", 46, Color.white, TextAnchor.UpperLeft);
            Anchor(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -30), new Vector2(900, 60));
            var sub = MakeText(m_Root, "kdmonteal.studio  ·  click any effect", 26, new Color(1, 1, 1, 0.6f), TextAnchor.UpperLeft);
            Anchor(sub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(42, -88), new Vector2(900, 40));

            // Left panel
            var panel = MakePanel(m_Root, kPanel);
            Anchor(panel, new Vector2(0, 0), new Vector2(0, 1), new Vector2(40, 40), Vector2.zero);
            panel.offsetMin = new Vector2(40, 40);
            panel.offsetMax = new Vector2(760, -140);

            var tabs = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            tabs.SetParent(panel, false);
            Anchor(tabs, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -20), new Vector2(-40, 70));
            var hl = tabs.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 16; hl.childForceExpandWidth = true; hl.childControlWidth = true; hl.childControlHeight = true;
            m_TabReward = MakeButton(tabs, "Reward FX", kPurple, () => ShowTab(true)).GetComponent<Button>();
            m_TabHoliday = MakeButton(tabs, "Holiday FX", kRed, () => ShowTab(false)).GetComponent<Button>();

            var gridGo = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup));
            m_Grid = (RectTransform)gridGo.transform;
            m_Grid.SetParent(panel, false);
            m_Grid.anchorMin = new Vector2(0, 0); m_Grid.anchorMax = new Vector2(1, 1);
            m_Grid.offsetMin = new Vector2(20, 20); m_Grid.offsetMax = new Vector2(-20, -110);
            var grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(330, 64); grid.spacing = new Vector2(20, 14);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;

            // Coin counter (top right)
            var counter = MakePanel(m_Root, kPanel);
            Anchor(counter, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -30), new Vector2(330, 90));
            counter.pivot = new Vector2(1, 1);
            var coinIcon = MakeImage(counter, coinSprite, Color.white);
            Anchor(coinIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(55, 0), new Vector2(76, 76));
            m_CoinTarget = coinIcon.rectTransform;
            var counterText = MakeText(counter, "0", 50, Color.white, TextAnchor.MiddleRight);
            Anchor(counterText.rectTransform, new Vector2(0, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            counterText.rectTransform.offsetMin = new Vector2(100, 0); counterText.rectTransform.offsetMax = new Vector2(-28, 0);
            m_Counter = counter.gameObject.AddComponent<UICountUp>();
            m_Counter.targetText = counterText;
            m_Counter.value = 1250;

            m_Fly = gameObject.AddComponent<UIFlyToTarget>();
            m_Fly.iconSprite = coinSprite;
            m_Fly.defaultTarget = m_CoinTarget;
            m_Fly.arrivalFX = coinArrivalFX;
            m_Fly.count = 14;

            // Juice buttons (bottom right)
            var juice = new GameObject("Juice", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            juice.SetParent(m_Root, false);
            Anchor(juice, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 40), new Vector2(1060, 96));
            juice.pivot = new Vector2(1, 0);
            var jl = juice.GetComponent<HorizontalLayoutGroup>();
            jl.spacing = 18; jl.childControlWidth = true; jl.childControlHeight = true; jl.childForceExpandWidth = true;
            m_ClaimButton = MakeButton(juice, "Claim 100", kGreen, ClaimReward);
            var shine = m_ClaimButton.gameObject.AddComponent<UIShine>();
            shine.shineSprite = shineSprite;
            var pulse = m_ClaimButton.Find("Label").gameObject.AddComponent<UIPulse>();
            pulse.scaleAmount = 0.05f;
            MakeButton(juice, "3 Stars", kOrange, ShowStars);
            m_PlusButton = MakeButton(juice, "+50 Text", kPink, FloatingText);
            MakeButton(juice, "Snow", new Color32(0x3A, 0x86, 0xFF, 0xFF), ToggleSnow);

            // Star panel (hidden)
            var sp = MakePanel(m_Root, new Color32(0x4A, 0x37, 0x8C, 0xFF));
            Anchor(sp, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(300, 120), new Vector2(620, 300));
            m_StarPanel = sp.gameObject;
            var lc = MakeText(sp, "LEVEL COMPLETE!", 44, Color.white, TextAnchor.MiddleCenter);
            Anchor(lc.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(600, 60));
            m_Stars = sp.gameObject.AddComponent<UIStarRating>();
            m_Stars.starFX = starFX;
            m_Stars.stars = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var st = MakeImage(sp, starSprite, Color.white);
                float y = i == 1 ? -10 : -40;
                Anchor(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 160, y), new Vector2(i == 1 ? 150 : 120, i == 1 ? 150 : 120));
                m_Stars.stars[i] = st;
            }
            m_StarPanel.SetActive(false);

            m_Caption = MakeText(m_Root, "", 34, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter);
            Anchor(m_Caption.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(300, 170), new Vector2(900, 50));
        }

        void ShowTab(bool reward)
        {
            for (int i = m_Grid.childCount - 1; i >= 0; i--) Destroy(m_Grid.GetChild(i).gameObject);
            var list = reward ? rewardEffects : holidayEffects;
            var color = reward ? kPurple : kRed;
            if (list != null)
                foreach (var fx in list)
                {
                    if (fx == null) continue;
                    var prefab = fx;
                    MakeButton(m_Grid, Pretty(fx.name), color, () => PlayEffect(prefab));
                }
            m_TabReward.transform.localScale = Vector3.one * (reward ? 1f : 0.92f);
            m_TabHoliday.transform.localScale = Vector3.one * (reward ? 0.92f : 1f);
        }

        static string Pretty(string n) => n.StartsWith("FX_") ? n.Substring(3) : n;

        // ---------- Actions ----------

        void PlayEffect(GameObject prefab)
        {
            if (prefab == snowfallFX) { ToggleSnow(); return; }
            if (m_LoopRoutine != null) { StopCoroutine(m_LoopRoutine); m_LoopRoutine = null; }
            if (m_CurrentLoop != null) { RewardFX.Stop(m_CurrentLoop); m_CurrentLoop = null; }

            var ps = RewardFX.Play(prefab, playPosition);
            m_Caption.text = Pretty(prefab.name);
            UIPunchScale.PunchTarget(m_Caption.transform, 0.15f);
            if (ps != null && ps.main.loop && prefab != snowfallFX)
                m_LoopRoutine = StartCoroutine(PreviewLoop(ps, prefab.name.Contains("Trail")));
        }

        IEnumerator PreviewLoop(ParticleSystem ps, bool move)
        {
            m_CurrentLoop = ps;
            float t = 0f;
            while (t < loopPreviewSeconds)
            {
                t += Time.deltaTime;
                if (move)
                    ps.transform.position = playPosition + new Vector3(Mathf.Cos(t * 3f) * 2.2f, Mathf.Sin(t * 6f) * 1.2f, 0);
                yield return null;
            }
            RewardFX.Stop(ps);
            m_CurrentLoop = null;
            m_LoopRoutine = null;
        }

        void ClaimReward()
        {
            if (claimFX != null) RewardFX.PlayAtUI(claimFX, m_ClaimButton, worldCamera, 0.8f);
            m_Fly.Play(m_ClaimButton, m_CoinTarget, 14, null);
            StartCoroutine(AddCoinsDelayed());
            m_Caption.text = "UIFlyToTarget + UICountUp";
        }

        IEnumerator AddCoinsDelayed()
        {
            yield return Ease.Wait(m_Fly.burstDuration + m_Fly.flyDuration * 0.8f);
            m_Counter.Add(100);
        }

        void ShowStars()
        {
            m_StarPanel.SetActive(true);
            UIPunchScale.PunchTarget(m_StarPanel.transform, 0.08f);
            m_Stars.Show(3);
            m_Caption.text = "UIStarRating";
            CancelInvoke(nameof(HideStars));
            Invoke(nameof(HideStars), 3.2f);
        }

        void HideStars() => m_StarPanel.SetActive(false);

        void FloatingText()
        {
            UIFloatingText.Spawn(m_PlusButton, "+50", new Color32(0xFF, 0xE0, 0x66, 0xFF), m_Font);
            m_Caption.text = "UIFloatingText";
        }

        void ToggleSnow()
        {
            if (m_Snow != null && m_Snow.isEmitting) { RewardFX.Stop(m_Snow); m_Snow = null; return; }
            if (snowfallFX != null) m_Snow = RewardFX.Play(snowfallFX, new Vector3(0, 6f, 0));
            m_Caption.text = "Snowfall (loop)";
        }

        // ---------- UI helpers ----------

        static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = min; rt.anchorMax = max;
            rt.pivot = new Vector2(min.x == max.x ? min.x : 0.5f, min.y == max.y ? min.y : 0.5f);
            if (min.x == 0.5f && max.x == 0.5f && min.y == 0.5f && max.y == 0.5f) rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        Text MakeText(Transform parent, string s, int size, Color c, TextAnchor a)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = s; t.font = m_Font; t.fontSize = size; t.color = c; t.alignment = a;
            t.fontStyle = FontStyle.Bold; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        Image MakeImage(Transform parent, Sprite s, Color c)
        {
            var go = new GameObject("Image", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = s; img.color = c; img.preserveAspect = true; img.raycastTarget = false;
            return img;
        }

        RectTransform MakePanel(Transform parent, Color c)
        {
            var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = panelSprite; img.type = Image.Type.Sliced; img.color = c;
            return (RectTransform)go.transform;
        }

        RectTransform MakeButton(Transform parent, string label, Color c, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = buttonSprite; img.type = Image.Type.Sliced; img.color = c;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(onClick);
            btn.onClick.AddListener(() => UIPunchScale.PunchTarget(go.transform, 0.12f));
            var t = MakeText(go.transform, label, 28, Color.white, TextAnchor.MiddleCenter);
            t.name = "Label";
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(0, 4); rt.offsetMax = Vector2.zero;
            return (RectTransform)go.transform;
        }
    }
}
