using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Muska paneli: yakilmis kontrol noktasinin yaninda C (gamepad RB) ile acilir. Prefab gerekmez, kodla kurulur.
/// Ustte slotlar (2, Kemik Zinciri ile 3), altta tum muskalar (bulunmayanlar "?" olarak). E / Enter: tak-cikar.
/// Oklar / A-D: sec, ESC / C: kapat. Fare ile de calisir. Acikken oyun durur.
/// </summary>
public class CharmUI : MonoBehaviour
{
    private static CharmUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool IsOpen => instance != null && instance.open;

    public static void Open()
    {
        InventoryUI.Close();   // envanter aciksa muska paneli oncelikli
        if (instance == null) instance = new GameObject("CharmUI", typeof(RectTransform)).AddComponent<CharmUI>();
        instance.Show();
    }

    private class Card
    {
        public Charms.Def def;
        public RectTransform root;
        public Image back, icon, mark;
        public Text name;
    }

    private class SlotView
    {
        public Image back, icon;
        public Text label;
    }

    private UITheme theme;
    private bool open;
    private int selected, openFrame;
    private float prevTimeScale = 1f;
    private CanvasGroup group;
    private readonly List<Card> cards = new List<Card>();
    private readonly SlotView[] slots = new SlotView[Charms.MaxSlots];
    private Text infoName, infoDesc, infoStatus, message;
    private float messageUntil;
    private InputAction left, right, toggle, close;

    private Color TextCol => theme != null ? theme.buttonNormal : new Color(0.8f, 0.72f, 0.64f, 1f);
    private Color Highlight => theme != null ? theme.buttonSelected : new Color(1f, 0.8f, 0.48f, 1f);
    private Color TitleCol => theme != null ? theme.titleColor : new Color(1f, 0.62f, 0.3f, 1f);
    private Color HintCol => theme != null ? theme.hintColor : new Color(0.8f, 0.65f, 0.55f, 0.6f);
    private Color Back => theme != null ? theme.hudBarBack : new Color(0.05f, 0.01f, 0.02f, 0.85f);
    private Color Border => theme != null ? theme.hudBarBorder : new Color(0.55f, 0.40f, 0.28f, 0.9f);
    private static readonly Color Bad = new Color(0.95f, 0.35f, 0.25f, 1f);
    private static readonly Color Locked = new Color(0.32f, 0.29f, 0.30f, 1f);

    private void Awake()
    {
        theme = UITheme.Default;
        DontDestroyOnLoad(gameObject);
        left = Act("Left", "<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
        right = Act("Right", "<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
        toggle = Act("Toggle", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth");
        close = Act("Close", "<Keyboard>/escape", "<Keyboard>/c", "<Gamepad>/buttonEast", "<Gamepad>/rightShoulder", "<Gamepad>/start");
        Build();
        SetVisible(false);
        Charms.Changed += Refresh;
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
        Charms.Changed -= Refresh;
        if (open) Hide();
        foreach (var a in new[] { left, right, toggle, close }) a?.Dispose();
        if (instance == this) instance = null;
    }

    private void Show()
    {
        if (!open)
        {
            open = true;
            ModalUI.Open();
            prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        openFrame = Time.frameCount;
        EnsureEventSystem();
        message.text = "";
        selected = Mathf.Max(0, cards.FindIndex(c => Charms.Owns(c.def.id)));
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

    private void Update()
    {
        if (!open) return;
        if (Time.frameCount == openFrame) return;   // acan tus ayni karede islem yapmasin
        if (close.WasPressedThisFrame()) { Hide(); return; }
        if (left.WasPressedThisFrame()) Select((selected - 1 + cards.Count) % cards.Count);
        if (right.WasPressedThisFrame()) Select((selected + 1) % cards.Count);
        if (toggle.WasPressedThisFrame()) Toggle(selected);
        if (message.text.Length > 0)
        {
            var c = message.color;
            c.a = Mathf.Clamp01((messageUntil - Time.unscaledTime) / 0.4f);
            message.color = c;
        }
    }

    private void Select(int i) { selected = Mathf.Clamp(i, 0, cards.Count - 1); Refresh(); }

    private void Toggle(int i)
    {
        if (i < 0 || i >= cards.Count) return;
        var d = cards[i].def;
        if (!Charms.Owns(d.id)) { Say("Bu muskayı henüz bulmadın.", Bad); return; }
        bool wasOn = Charms.IsEquipped(d.id);
        if (Charms.Toggle(d.id))
        {
            GameFeel.PlaySound(wasOn ? "FlaskEmpty" : "Pickup", 0.7f);
            Say(d.name + (wasOn ? " çıkarıldı." : " takıldı."), Highlight);
        }
        else Say("Slotlar dolu. Önce bir muskayı çıkar" + (Charms.SlotCount < Charms.MaxSlots ? " ya da satıcıdan Kemik Zinciri al." : "."), Bad);
    }

    private void Say(string msg, Color c)
    {
        message.text = msg;
        message.color = c;
        messageUntil = Time.unscaledTime + 1.8f;
    }

    private void Refresh()
    {
        if (cards.Count == 0) return;
        for (int s = 0; s < slots.Length; s++)
        {
            var v = slots[s];
            bool unlocked = s < Charms.SlotCount;
            string id = s < Charms.Equipped.Count ? Charms.Equipped[s] : null;
            var def = id != null ? Charms.Get(id) : null;
            v.icon.sprite = def != null ? def.Icon : null;
            v.icon.enabled = v.icon.sprite != null;
            v.back.color = unlocked ? new Color(0f, 0f, 0f, 0.45f) : new Color(0f, 0f, 0f, 0.2f);
            v.label.text = unlocked ? (def != null ? "" : "BOŞ") : "KİLİTLİ";
            v.label.color = unlocked ? HintCol : Locked;
        }
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            bool owns = Charms.Owns(c.def.id);
            bool on = Charms.IsEquipped(c.def.id);
            bool sel = i == selected;
            c.icon.sprite = c.def.Icon;
            c.icon.color = owns ? Color.white : new Color(0f, 0f, 0f, 0.85f);   // bulunmayan: siluet
            c.name.text = owns ? c.def.name : "?";
            c.name.color = sel ? Highlight : (owns ? TextCol : Locked);
            c.back.color = sel ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.2f) : new Color(0f, 0f, 0f, 0.3f);
            c.mark.enabled = on;
        }
        var d = cards[selected].def;
        bool o = Charms.Owns(d.id);
        infoName.text = o ? d.name : "Bilinmeyen muska";
        infoDesc.text = o ? d.description : "Haritada bir yerde ya da bir satıcıda.";
        if (!o) { infoStatus.text = ""; }
        else if (Charms.IsEquipped(d.id)) { infoStatus.text = "Takılı   ·   E ile çıkar"; infoStatus.color = Highlight; }
        else if (Charms.EquippedCount >= Charms.SlotCount) { infoStatus.text = "Slotlar dolu"; infoStatus.color = Bad; }
        else { infoStatus.text = "E ile tak"; infoStatus.color = Highlight; }
    }

    // ---------------- Kurulum ----------------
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

        var root = (RectTransform)transform;
        var dim = NewRect("Dim", root); Stretch(dim, 0f);
        dim.gameObject.AddComponent<Image>().color = theme != null ? theme.pauseOverlay : new Color(0.03f, 0f, 0.01f, 0.65f);

        var panel = NewRect("Panel", root);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(1160f, 760f);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.color = new Color(Back.r, Back.g, Back.b, 0.95f);
        var frame = theme != null ? theme.Get(UITheme.Slot.PausePanel) : null;
        if (frame != null) { pImg.sprite = frame; pImg.type = Image.Type.Sliced; pImg.color = Color.white; }
        else { var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(3f, -3f); }

        var title = NewText("Baslik", panel, 52, TextAnchor.UpperCenter, TitleCol, true);
        Top(title.rectTransform, 24f, 70f);
        title.text = "MUSKALAR";
        var sub = NewText("Alt", panel, 24, TextAnchor.UpperCenter, HintCol);
        Top(sub.rectTransform, 92f, 32f);
        sub.text = "Ateşin başında tak, çıkar. Takılı muskalar her zaman etkili.";
        sub.fontStyle = FontStyle.Italic;

        // slotlar
        const float slotSize = 110f, slotGap = 30f;
        float sw = Charms.MaxSlots * slotSize + (Charms.MaxSlots - 1) * slotGap;
        for (int s = 0; s < Charms.MaxSlots; s++)
        {
            var rt = NewRect("Slot" + (s + 1), panel);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(slotSize, slotSize);
            rt.anchoredPosition = new Vector2(-sw * 0.5f + s * (slotSize + slotGap), -150f);
            var v = new SlotView();
            v.back = rt.gameObject.AddComponent<Image>();
            var ol = rt.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(2f, -2f);
            var ic = NewRect("Ikon", rt); Stretch(ic, 14f);
            v.icon = ic.gameObject.AddComponent<Image>(); v.icon.preserveAspect = true; v.icon.raycastTarget = false;
            v.label = NewText("Yazi", rt, 22, TextAnchor.MiddleCenter, HintCol); Stretch(v.label.rectTransform, 0f);
            slots[s] = v;
        }

        // tum muskalar
        const float cardW = 190f, cardH = 200f, cardGap = 16f;
        int n = Charms.All.Length;
        float cw = n * cardW + (n - 1) * cardGap;
        for (int i = 0; i < n; i++)
        {
            var c = new Card { def = Charms.All[i] };
            c.root = NewRect("Muska_" + c.def.id, panel);
            c.root.anchorMin = c.root.anchorMax = new Vector2(0.5f, 1f);
            c.root.pivot = new Vector2(0f, 1f);
            c.root.sizeDelta = new Vector2(cardW, cardH);
            c.root.anchoredPosition = new Vector2(-cw * 0.5f + i * (cardW + cardGap), -300f);
            c.back = c.root.gameObject.AddComponent<Image>();
            var btn = c.root.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int idx = i;
            btn.onClick.AddListener(() => { Select(idx); Toggle(idx); });
            var trig = c.root.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (selected != idx) Select(idx); });
            trig.triggers.Add(enter);

            var ic = NewRect("Ikon", c.root);
            ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 1f);
            ic.sizeDelta = new Vector2(120f, 110f);
            ic.anchoredPosition = new Vector2(0f, -16f);
            c.icon = ic.gameObject.AddComponent<Image>(); c.icon.preserveAspect = true; c.icon.raycastTarget = false;

            c.name = NewText("Ad", c.root, 22, TextAnchor.LowerCenter, TextCol);
            c.name.rectTransform.anchorMin = new Vector2(0f, 0f); c.name.rectTransform.anchorMax = new Vector2(1f, 0f);
            c.name.rectTransform.pivot = new Vector2(0.5f, 0f);
            c.name.rectTransform.offsetMin = new Vector2(6f, 12f); c.name.rectTransform.offsetMax = new Vector2(-6f, 62f);
            c.name.horizontalOverflow = HorizontalWrapMode.Wrap;

            var mk = NewRect("Takili", c.root);
            mk.anchorMin = mk.anchorMax = mk.pivot = new Vector2(1f, 1f);
            mk.sizeDelta = new Vector2(26f, 26f);
            mk.anchoredPosition = new Vector2(-8f, -8f);
            c.mark = mk.gameObject.AddComponent<Image>();
            c.mark.sprite = PlaceholderIcons.Circle(); c.mark.color = Highlight; c.mark.raycastTarget = false;
            cards.Add(c);
        }

        var info = NewRect("Bilgi", panel);
        info.anchorMin = new Vector2(0f, 0f); info.anchorMax = new Vector2(1f, 0f); info.pivot = new Vector2(0.5f, 0f);
        info.offsetMin = new Vector2(40f, 100f); info.offsetMax = new Vector2(-40f, 230f);
        info.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.3f);
        infoName = NewText("Ad", info, 30, TextAnchor.UpperLeft, Highlight, true);
        Stretch(infoName.rectTransform, 0f); infoName.rectTransform.offsetMin = new Vector2(20f, 0f); infoName.rectTransform.offsetMax = new Vector2(-20f, -10f);
        infoDesc = NewText("Aciklama", info, 26, TextAnchor.MiddleLeft, TextCol);
        Stretch(infoDesc.rectTransform, 0f); infoDesc.rectTransform.offsetMin = new Vector2(20f, 0f); infoDesc.rectTransform.offsetMax = new Vector2(-20f, 0f);
        infoDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        infoStatus = NewText("Durum", info, 24, TextAnchor.LowerLeft, Highlight);
        Stretch(infoStatus.rectTransform, 0f); infoStatus.rectTransform.offsetMin = new Vector2(20f, 10f); infoStatus.rectTransform.offsetMax = new Vector2(-20f, 0f);

        message = NewText("Mesaj", panel, 28, TextAnchor.MiddleCenter, Highlight);
        Bottom(message.rectTransform, 54f, 36f);
        var hint = NewText("Ipucu", panel, 22, TextAnchor.MiddleCenter, HintCol);
        Bottom(hint.rectTransform, 16f, 32f);
        hint.text = "A / D  ·  seç        E / Enter  ·  tak / çıkar        ESC / C  ·  kapat";
    }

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

    private static void Top(RectTransform rt, float y, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(20f, -(y + h)); rt.offsetMax = new Vector2(-20f, -y);
    }

    private static void Bottom(RectTransform rt, float y, float h)
    {
        rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
        rt.offsetMin = new Vector2(20f, y); rt.offsetMax = new Vector2(-20f, y + h);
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
