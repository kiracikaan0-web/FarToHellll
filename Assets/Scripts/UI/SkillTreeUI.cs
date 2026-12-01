using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Yetenek agaci penceresi. ISkillTrainer olan her sey acar (Yetenek Ustasi NPC'si, Tabut); prefab gerekmez, kodla kurulur.
/// 3 sutun (Guc, Dayaniklilik, Ceviklik), her sutunda yukaridan asagi sirayla acilan 4 yetenek.
/// Acikken oyun durur. Oklar / WASD: sec, E / Enter: ac, ESC / Q: kapat. Fare ile de tiklanir.
/// </summary>
public class SkillTreeUI : MonoBehaviour
{
    private static SkillTreeUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool IsOpenFor(ISkillTrainer m) => instance != null && instance.open && ReferenceEquals(instance.master, m);

    public static void Open(ISkillTrainer m)
    {
        if (IsGone(m)) return;
        if (instance == null) instance = new GameObject("SkillTreeUI", typeof(RectTransform)).AddComponent<SkillTreeUI>();
        instance.Show(m);
    }

    private class NodeView
    {
        public SkillTree.Node node;
        public RectTransform root;
        public Image frame, fill, glow;
        public Text label, name, cost;
        public Image connector;   // ustteki dugume giden cizgi
    }

    private const int Columns = 3, Rows = 4;
    private readonly NodeView[,] views = new NodeView[Columns, Rows];

    private UITheme theme;
    private ISkillTrainer master;

    /// <summary>Arayuz uzerinden gelen Unity objesi yok edildiyse de null say.</summary>
    private static bool IsGone(ISkillTrainer m) => m == null || (m is Object o && o == null);
    private bool open;
    private int col, row, openFrame;
    private float prevTimeScale = 1f;

    private CanvasGroup group;
    private Text title, greeting, goldText, infoName, infoDesc, infoStatus, stats, message, hint;
    private float messageUntil;
    private InputAction up, down, left, right, buy, close;

    private Color TextCol => theme != null ? theme.buttonNormal : new Color(0.8f, 0.72f, 0.64f, 1f);
    private Color Highlight => theme != null ? theme.buttonSelected : new Color(1f, 0.8f, 0.48f, 1f);
    private Color TitleCol => theme != null ? theme.titleColor : new Color(1f, 0.62f, 0.3f, 1f);
    private Color HintCol => theme != null ? theme.hintColor : new Color(0.8f, 0.65f, 0.55f, 0.6f);
    private Color Back => theme != null ? theme.hudBarBack : new Color(0.05f, 0.01f, 0.02f, 0.85f);
    private Color Border => theme != null ? theme.hudBarBorder : new Color(0.55f, 0.40f, 0.28f, 0.9f);
    private static readonly Color Bad = new Color(0.95f, 0.35f, 0.25f, 1f);
    private static readonly Color LockedCol = new Color(0.35f, 0.32f, 0.33f, 1f);

    private void Awake()
    {
        theme = UITheme.Default;
        DontDestroyOnLoad(gameObject);
        up = Act("Up", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
        down = Act("Down", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
        left = Act("Left", "<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
        right = Act("Right", "<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
        buy = Act("Buy", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth");
        close = Act("Close", "<Keyboard>/escape", "<Keyboard>/q", "<Gamepad>/buttonEast", "<Gamepad>/start");
        Build();
        SetVisible(false);
    }

    private static InputAction Act(string name, params string[] paths)
    {
        var a = new InputAction(name, InputActionType.Button);
        foreach (var p in paths) a.AddBinding(p);
        a.Enable();
        return a;
    }

    private void OnDestroy()
    {
        if (open) Hide();
        foreach (var a in new[] { up, down, left, right, buy, close }) a?.Dispose();
        if (instance == this) instance = null;
    }

    // ---------------- Ac / kapat ----------------
    private void Show(ISkillTrainer m)
    {
        master = m;
        if (!open)
        {
            open = true;
            ModalUI.Open();
            prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        openFrame = Time.frameCount;
        EnsureEventSystem();
        title.text = m.DisplayName.ToUpperInvariant();
        greeting.text = string.IsNullOrEmpty(m.Greeting) ? "" : "“" + m.Greeting + "”";
        message.text = "";
        SelectFirstAvailable();
        Refresh();
        SetVisible(true);
    }

    private void Hide()
    {
        if (!open) return;
        open = false;
        SetVisible(false);
        Time.timeScale = prevTimeScale;
        ModalUI.Close();
        master = null;
    }

    private void SetVisible(bool v)
    {
        group.alpha = v ? 1f : 0f;
        group.blocksRaycasts = v;
        group.interactable = v;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private void SelectFirstAvailable()
    {
        for (int r = 0; r < Rows; r++)
            for (int c = 0; c < Columns; c++)
            {
                var n = views[c, r]?.node;
                if (n != null && !SkillTree.IsUnlocked(n) && SkillTree.RequirementMet(n)) { col = c; row = r; return; }
            }
        col = 0; row = 0;
    }

    // ---------------- Girdi ----------------
    private void Update()
    {
        if (!open) return;
        if (IsGone(master)) { Hide(); return; }
        if (Time.frameCount == openFrame) return;   // acan E tusu ayni karede yetenek almasin

        if (close.WasPressedThisFrame()) { Hide(); return; }
        if (left.WasPressedThisFrame()) Select((col - 1 + Columns) % Columns, row);
        if (right.WasPressedThisFrame()) Select((col + 1) % Columns, row);
        if (up.WasPressedThisFrame()) Select(col, (row - 1 + Rows) % Rows);
        if (down.WasPressedThisFrame()) Select(col, (row + 1) % Rows);
        if (buy.WasPressedThisFrame()) TryUnlock(col, row);

        if (message.text.Length > 0)
        {
            var c = message.color;
            c.a = Mathf.Clamp01((messageUntil - Time.unscaledTime) / 0.4f);
            message.color = c;
        }
        // secili dugum hafifce parlasin
        var sel = views[col, row];
        if (sel != null && sel.glow != null)
        {
            var g = sel.glow.color;
            g.a = 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 5f);
            sel.glow.color = g;
        }
    }

    private void Select(int c, int r)
    {
        col = Mathf.Clamp(c, 0, Columns - 1);
        row = Mathf.Clamp(r, 0, Rows - 1);
        Refresh();
    }

    private void TryUnlock(int c, int r)
    {
        var n = views[c, r]?.node;
        if (n == null) return;
        if (SkillTree.TryUnlock(n, out string reason))
        {
            GameFeel.PlaySound("Pickup", 0.9f);
            Say(n.name + " açıldı!", Highlight);
            if (views[c, r].root != null) StartCoroutine(Punch(views[c, r].root));
        }
        else
        {
            if (reason == "Yeterli altının yok.") GameFeel.PlaySound("FlaskEmpty", 0.6f);
            Say(reason, Bad);
        }
        Refresh();
    }

    private System.Collections.IEnumerator Punch(RectTransform rt)
    {
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            float s = 1f + 0.2f * Mathf.Sin(t / 0.25f * Mathf.PI);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    private void Say(string msg, Color c)
    {
        message.text = msg;
        message.color = c;
        messageUntil = Time.unscaledTime + 1.6f;
    }

    // ---------------- Gorunum ----------------
    private void Refresh()
    {
        int gold = Inventory.Count(ItemDefinition.Gold);
        goldText.text = gold.ToString();

        for (int c = 0; c < Columns; c++)
            for (int r = 0; r < Rows; r++)
            {
                var v = views[c, r];
                if (v == null) continue;
                var n = v.node;
                bool unlocked = SkillTree.IsUnlocked(n);
                bool available = !unlocked && SkillTree.RequirementMet(n);
                bool selected = c == col && r == row;
                Color bc = SkillTree.BranchColor(n.branch);

                v.fill.color = unlocked ? bc : (available ? new Color(bc.r * 0.35f, bc.g * 0.35f, bc.b * 0.35f, 1f) : new Color(0.12f, 0.1f, 0.11f, 1f));
                v.frame.color = selected ? Highlight : (unlocked || available ? bc : LockedCol);
                v.glow.enabled = selected;
                v.label.color = unlocked ? new Color(0.08f, 0.04f, 0.04f, 1f) : (available ? bc : LockedCol);
                v.name.color = selected ? Highlight : (unlocked ? TextCol : (available ? TextCol : LockedCol));
                v.cost.text = unlocked ? "AÇIK" : n.cost + " Altın";
                v.cost.color = unlocked ? bc : (available && gold >= n.cost ? Highlight : (available ? Bad : LockedCol));
                if (v.connector != null) v.connector.color = unlocked ? bc : LockedCol;
            }

        var s = views[col, row]?.node;
        if (s != null)
        {
            infoName.text = s.name + "   ·   " + SkillTree.BranchName(s.branch);
            infoName.color = SkillTree.BranchColor(s.branch);
            infoDesc.text = s.description;
            if (SkillTree.IsUnlocked(s)) { infoStatus.text = "Açık"; infoStatus.color = SkillTree.BranchColor(s.branch); }
            else if (!SkillTree.RequirementMet(s)) { infoStatus.text = "Kilitli: önce " + SkillTree.Previous(s).name; infoStatus.color = LockedCol; }
            else { infoStatus.text = "Bedel: " + s.cost + " Altın" + (gold >= s.cost ? "   ·   E ile aç" : "   ·   yeterli altın yok"); infoStatus.color = gold >= s.cost ? Highlight : Bad; }
        }

        var pm = FindAnyObjectByType<PlayerMovement>();
        var h = pm != null ? pm.GetComponent<Health>() : null;
        var st = pm != null ? pm.GetComponent<PlayerStamina>() : null;
        var fl = pm != null ? pm.GetComponent<PlayerFlask>() : null;
        stats.text =
            "Hasar  %" + Mathf.RoundToInt(PlayerUpgrades.DamageMultiplier * 100f) +
            "     Can  " + (h != null ? h.Max.ToString() : "-") +
            "     Stamina  " + (st != null ? Mathf.RoundToInt(st.Max).ToString() : "-") +
            "     Kemik  " + (fl != null ? fl.MaxCharges.ToString() : "-") +
            (PlayerUpgrades.LifeSteal > 0 ? "     Kan Emme  +" + PlayerUpgrades.LifeSteal : "");
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        var rootRT = (RectTransform)transform;
        var dim = NewRect("Dim", rootRT);
        Stretch(dim, 0f);
        dim.gameObject.AddComponent<Image>().color = theme != null ? theme.pauseOverlay : new Color(0.03f, 0f, 0.01f, 0.65f);

        var panel = NewRect("Panel", rootRT);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(1240f, 900f);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.color = new Color(Back.r, Back.g, Back.b, 0.95f);
        var frameSprite = theme != null ? theme.Get(UITheme.Slot.PausePanel) : null;
        if (frameSprite != null) { pImg.sprite = frameSprite; pImg.type = Image.Type.Sliced; pImg.color = Color.white; }
        else { var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(3f, -3f); }

        title = NewText("Title", panel, 52, TextAnchor.UpperCenter, TitleCol, true);
        Top(title.rectTransform, 24f, 70f);
        greeting = NewText("Greeting", panel, 24, TextAnchor.UpperCenter, HintCol);
        greeting.fontStyle = FontStyle.Italic;
        Top(greeting.rectTransform, 94f, 34f);

        // altin
        var goldRT = NewRect("Gold", panel);
        goldRT.anchorMin = goldRT.anchorMax = goldRT.pivot = new Vector2(1f, 1f);
        goldRT.sizeDelta = new Vector2(220f, 48f);
        goldRT.anchoredPosition = new Vector2(-34f, -34f);
        var gIcon = NewRect("Icon", goldRT);
        gIcon.anchorMin = gIcon.anchorMax = gIcon.pivot = new Vector2(1f, 0.5f);
        gIcon.sizeDelta = new Vector2(40f, 40f);
        var gImg = gIcon.gameObject.AddComponent<Image>();
        gImg.sprite = ItemDefinition.Gold.Icon; gImg.preserveAspect = true; gImg.raycastTarget = false;
        goldText = NewText("Amount", goldRT, 34, TextAnchor.MiddleRight, Highlight);
        Stretch(goldText.rectTransform, 0f);
        goldText.rectTransform.offsetMax = new Vector2(-50f, 0f);

        // sutunlar
        const float colW = 370f, top = -150f, nodeSize = 76f, step = 108f;
        float startX = -colW;   // panel ortasina gore: -370, 0, +370
        var circle = PlaceholderIcons.Circle();
        var nodesByBranch = new List<SkillTree.Node>[Columns];
        for (int c = 0; c < Columns; c++) nodesByBranch[c] = new List<SkillTree.Node>();
        foreach (var n in SkillTree.Nodes) nodesByBranch[(int)n.branch].Add(n);

        for (int c = 0; c < Columns; c++)
        {
            var branch = (SkillTree.Branch)c;
            var colRT = NewRect("Dal_" + SkillTree.BranchName(branch), panel);
            colRT.anchorMin = colRT.anchorMax = new Vector2(0.5f, 1f);
            colRT.pivot = new Vector2(0.5f, 1f);
            colRT.sizeDelta = new Vector2(colW - 20f, 4f * step + 60f);
            colRT.anchoredPosition = new Vector2(startX + c * colW, top);

            var head = NewText("Baslik", colRT, 30, TextAnchor.UpperLeft, SkillTree.BranchColor(branch), true);
            head.text = SkillTree.BranchName(branch);
            head.rectTransform.anchorMin = new Vector2(0f, 1f); head.rectTransform.anchorMax = new Vector2(1f, 1f);
            head.rectTransform.pivot = new Vector2(0f, 1f);
            head.rectTransform.offsetMin = new Vector2(10f, -40f); head.rectTransform.offsetMax = new Vector2(0f, 0f);

            nodesByBranch[c].Sort((a, b) => a.tier.CompareTo(b.tier));
            for (int r = 0; r < Rows && r < nodesByBranch[c].Count; r++)
            {
                var n = nodesByBranch[c][r];
                var v = new NodeView { node = n };
                float y = -56f - r * step;

                if (r > 0)
                {
                    var line = NewRect("Cizgi", colRT);
                    line.anchorMin = line.anchorMax = new Vector2(0f, 1f);
                    line.pivot = new Vector2(0.5f, 0f);
                    line.sizeDelta = new Vector2(6f, step - nodeSize);
                    line.anchoredPosition = new Vector2(10f + nodeSize * 0.5f, y);
                    v.connector = line.gameObject.AddComponent<Image>();
                    v.connector.raycastTarget = false;
                }

                v.root = NewRect("Yetenek_" + n.id, colRT);
                v.root.anchorMin = v.root.anchorMax = new Vector2(0f, 1f);
                v.root.pivot = new Vector2(0f, 1f);
                v.root.sizeDelta = new Vector2(colW - 30f, nodeSize);
                v.root.anchoredPosition = new Vector2(10f, y);
                var hit = v.root.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);   // fare icin gorunmez tiklama alani
                var btn = v.root.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                int cc = c, rr = r;
                btn.onClick.AddListener(() => { Select(cc, rr); TryUnlock(cc, rr); });
                var trig = v.root.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => { if (col != cc || row != rr) Select(cc, rr); });
                trig.triggers.Add(enter);

                var glowRT = NewRect("Parilti", v.root);
                glowRT.anchorMin = glowRT.anchorMax = glowRT.pivot = new Vector2(0f, 0.5f);
                glowRT.sizeDelta = new Vector2(nodeSize + 22f, nodeSize + 22f);
                glowRT.anchoredPosition = new Vector2(-11f, 0f);
                v.glow = glowRT.gameObject.AddComponent<Image>();
                v.glow.sprite = circle; v.glow.raycastTarget = false;
                v.glow.color = new Color(Highlight.r, Highlight.g, Highlight.b, 0.4f);

                var frameRT = NewRect("Cerceve", v.root);
                frameRT.anchorMin = frameRT.anchorMax = frameRT.pivot = new Vector2(0f, 0.5f);
                frameRT.sizeDelta = new Vector2(nodeSize, nodeSize);
                v.frame = frameRT.gameObject.AddComponent<Image>();
                v.frame.sprite = circle; v.frame.raycastTarget = false;

                var fillRT = NewRect("Dolgu", frameRT);
                Stretch(fillRT, 6f);
                v.fill = fillRT.gameObject.AddComponent<Image>();
                v.fill.sprite = circle; v.fill.raycastTarget = false;

                v.label = NewText("Seviye", fillRT, 30, TextAnchor.MiddleCenter, TextCol, true);
                Stretch(v.label.rectTransform, 0f);
                v.label.text = Roman(r + 1);

                v.name = NewText("Ad", v.root, 26, TextAnchor.UpperLeft, TextCol);
                v.name.rectTransform.anchorMin = new Vector2(0f, 0f); v.name.rectTransform.anchorMax = new Vector2(1f, 1f);
                v.name.rectTransform.offsetMin = new Vector2(nodeSize + 16f, 0f); v.name.rectTransform.offsetMax = new Vector2(0f, -8f);
                v.name.text = n.name;

                v.cost = NewText("Bedel", v.root, 22, TextAnchor.LowerLeft, Highlight);
                v.cost.rectTransform.anchorMin = new Vector2(0f, 0f); v.cost.rectTransform.anchorMax = new Vector2(1f, 1f);
                v.cost.rectTransform.offsetMin = new Vector2(nodeSize + 16f, 10f); v.cost.rectTransform.offsetMax = new Vector2(0f, 0f);

                views[c, r] = v;
            }
        }

        // secili yetenek bilgisi
        var info = NewRect("Bilgi", panel);
        info.anchorMin = new Vector2(0f, 0f); info.anchorMax = new Vector2(1f, 0f); info.pivot = new Vector2(0.5f, 0f);
        info.offsetMin = new Vector2(40f, 130f); info.offsetMax = new Vector2(-40f, 250f);
        info.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.3f);
        infoName = NewText("Ad", info, 30, TextAnchor.UpperLeft, Highlight, true);
        Stretch(infoName.rectTransform, 0f);
        infoName.rectTransform.offsetMin = new Vector2(20f, 0f); infoName.rectTransform.offsetMax = new Vector2(-20f, -10f);
        infoDesc = NewText("Aciklama", info, 26, TextAnchor.MiddleLeft, TextCol);
        Stretch(infoDesc.rectTransform, 0f);
        infoDesc.rectTransform.offsetMin = new Vector2(20f, 0f); infoDesc.rectTransform.offsetMax = new Vector2(-20f, 0f);
        infoDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        infoStatus = NewText("Durum", info, 24, TextAnchor.LowerLeft, Highlight);
        Stretch(infoStatus.rectTransform, 0f);
        infoStatus.rectTransform.offsetMin = new Vector2(20f, 10f); infoStatus.rectTransform.offsetMax = new Vector2(-20f, 0f);

        stats = NewText("Degerler", panel, 24, TextAnchor.MiddleCenter, TextCol);
        Bottom(stats.rectTransform, 88f, 34f);
        message = NewText("Mesaj", panel, 28, TextAnchor.MiddleCenter, Highlight);
        Bottom(message.rectTransform, 50f, 36f);
        hint = NewText("Ipucu", panel, 22, TextAnchor.MiddleCenter, HintCol);
        Bottom(hint.rectTransform, 14f, 32f);
        hint.text = "Oklar / WASD  ·  seç        E / Enter  ·  aç        ESC  ·  kapat";
    }

    private static string Roman(int i) => i == 1 ? "I" : i == 2 ? "II" : i == 3 ? "III" : i == 4 ? "IV" : i.ToString();

    // ---------------- Yardimcilar ----------------
    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(pad, pad); rt.offsetMax = new Vector2(-pad, -pad);
    }

    private static void Top(RectTransform rt, float y, float height)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(20f, -(y + height)); rt.offsetMax = new Vector2(-20f, -y);
    }

    private static void Bottom(RectTransform rt, float y, float height)
    {
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(20f, y); rt.offsetMax = new Vector2(-20f, y + height);
    }

    private Text NewText(string name, RectTransform parent, int size, TextAnchor align, Color color, bool titleFont = false)
    {
        var t = NewRect(name, parent).gameObject.AddComponent<Text>();
        Font f = theme != null ? (titleFont && theme.titleFont != null ? theme.titleFont : theme.buttonFont) : null;
        t.font = f != null ? f : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(2f, -2f);
        return t;
    }
}
