using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Satici penceresi. Vendor acar; prefab gerekmez, ilk acilista kodla kurulur (renk ve font UI Theme'den).
/// Acikken oyun durur. W/S veya oklar: sec, E / Enter: satin al, ESC / Q: kapat. Fare ile de tiklanir.
/// Satin alma: altin yeterli + stok var + cantada yer var (kalici yukseltmeler cantaya girmez, hemen uygulanir).
/// </summary>
public class ShopUI : MonoBehaviour
{
    private static ShopUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool IsOpenFor(Vendor v) => instance != null && instance.vendor == v && instance.open;

    public static void Open(Vendor v)
    {
        if (v == null) return;
        if (instance == null)
        {
            var go = new GameObject("ShopUI", typeof(RectTransform));
            instance = go.AddComponent<ShopUI>();
        }
        instance.Show(v);
    }

    private class Row
    {
        public RectTransform root;
        public Image back, icon;
        public Text name, price, stock;
        public int index;
    }

    private UITheme theme;
    private Vendor vendor;
    private bool open;
    private int selected;
    private int openFrame;
    private float prevTimeScale = 1f;
    private readonly List<Row> rows = new List<Row>();

    private CanvasGroup group;
    private RectTransform list;
    private Text title, greeting, goldText, desc, message, hint;
    private Image descIcon;
    private float messageUntil;

    private InputAction up, down, buy, close;

    private Color Back => theme != null ? theme.hudBarBack : new Color(0.05f, 0.01f, 0.02f, 0.85f);
    private Color Border => theme != null ? theme.hudBarBorder : new Color(0.55f, 0.40f, 0.28f, 0.9f);
    private Color TextCol => theme != null ? theme.buttonNormal : new Color(0.8f, 0.72f, 0.64f, 1f);
    private Color Highlight => theme != null ? theme.buttonSelected : new Color(1f, 0.8f, 0.48f, 1f);
    private Color TitleCol => theme != null ? theme.titleColor : new Color(1f, 0.62f, 0.3f, 1f);
    private Color HintCol => theme != null ? theme.hintColor : new Color(0.8f, 0.65f, 0.55f, 0.6f);
    private static readonly Color Bad = new Color(0.95f, 0.35f, 0.25f, 1f);

    private void Awake()
    {
        theme = UITheme.Default;
        DontDestroyOnLoad(gameObject);   // sahne degisince kaybolmasin; kapali bekler
        up = MakeAction("Up", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
        down = MakeAction("Down", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
        buy = MakeAction("Buy", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth");
        close = MakeAction("Close", "<Keyboard>/escape", "<Keyboard>/q", "<Gamepad>/buttonEast", "<Gamepad>/start");
        Build();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    private static InputAction MakeAction(string name, params string[] paths)
    {
        var a = new InputAction(name, InputActionType.Button);
        foreach (var p in paths) a.AddBinding(p);
        a.Enable();
        return a;
    }

    private void OnDestroy()
    {
        if (open) Hide();
        foreach (var a in new[] { up, down, buy, close }) a?.Dispose();
        if (instance == this) instance = null;
    }

    // ---------------- Ac / kapat ----------------
    private void Show(Vendor v)
    {
        vendor = v;
        if (!open)
        {
            open = true;
            ModalUI.Open();
            prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        openFrame = Time.frameCount;
        selected = 0;
        EnsureEventSystem();
        title.text = v.DisplayName.ToUpperInvariant();
        greeting.text = "“" + v.Greeting + "”";
        message.text = "";
        RebuildRows();
        Refresh();
        group.alpha = 1f;
        group.blocksRaycasts = true;
        group.interactable = true;
    }

    private void Hide()
    {
        if (!open) return;
        open = false;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        Time.timeScale = prevTimeScale;
        ModalUI.Close();
        vendor = null;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // ---------------- Girdi ----------------
    private void Update()
    {
        if (!open) return;
        if (vendor == null) { Hide(); return; }
        if (Time.frameCount == openFrame) return;   // acan E tusu ayni karede satin almasin

        if (close.WasPressedThisFrame()) { Hide(); return; }
        if (rows.Count > 0)
        {
            if (up.WasPressedThisFrame()) Select((selected - 1 + rows.Count) % rows.Count);
            if (down.WasPressedThisFrame()) Select((selected + 1) % rows.Count);
            if (buy.WasPressedThisFrame()) TryBuy(selected);
        }
        if (message.text.Length > 0)
        {
            var c = message.color;
            c.a = Mathf.Clamp01((messageUntil - Time.unscaledTime) / 0.4f);
            message.color = c;
        }
    }

    private void Select(int i)
    {
        selected = Mathf.Clamp(i, 0, Mathf.Max(0, rows.Count - 1));
        Refresh();
    }

    // ---------------- Satin alma ----------------
    private void TryBuy(int i)
    {
        if (vendor == null || i < 0 || i >= vendor.Stock.Count) return;
        var entry = vendor.Stock[i];
        var item = ItemDefinition.Get(entry.itemId);
        if (item == null) { Say("Bu eşya tanımlı değil: " + entry.itemId, Bad); return; }
        int left = vendor.Remaining(i);
        if (left == 0) { Say("Tükendi.", Bad); return; }
        if (Inventory.Count(ItemDefinition.Gold) < entry.price) { Say("Yeterli altının yok.", Bad); GameFeel.PlaySound("FlaskEmpty", 0.6f); return; }
        if (!item.instant && !Inventory.HasRoomFor(item)) { Say("Çantanda yer yok.", Bad); return; }

        if (item.instant)
        {
            var pm = FindAnyObjectByType<PlayerMovement>();
            if (item.IsOwnedCharm) { Say("Bu muska zaten sende.", Bad); return; }
            if (item == ItemDefinition.BoneChain && Charms.SlotCount >= Charms.MaxSlots) { Say("Muska slotların zaten en fazla.", Bad); return; }
            if (!item.Use(ItemUseContext.From(pm))) { Say("Şu an alınamaz.", Bad); return; }
            if (item.id.StartsWith(ItemDefinition.CharmPrefix) && DeathScreen.Instance != null)
                DeathScreen.Instance.ShowBanner("MUSKA ALINDI · " + item.displayName.ToUpperInvariant());
        }
        else if (Inventory.Add(item, 1) > 0) { Say("Çantanda yer yok.", Bad); return; }

        Inventory.Remove(ItemDefinition.Gold, entry.price);
        vendor.MarkSold(i);
        GameFeel.PlaySound("Pickup", 0.9f);
        Say(item.displayName + " alındı.", Highlight);
        Refresh();
    }

    private void Say(string msg, Color col)
    {
        message.text = msg;
        message.color = col;
        messageUntil = Time.unscaledTime + 1.6f;
    }

    // ---------------- Gorunum ----------------
    private void Refresh()
    {
        if (vendor == null) return;
        int gold = Inventory.Count(ItemDefinition.Gold);
        goldText.text = gold.ToString();
        for (int r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var e = vendor.Stock[row.index];
            var item = ItemDefinition.Get(e.itemId);
            int left = vendor.Remaining(row.index);
            bool sel = r == selected;
            bool affordable = gold >= e.price && left != 0;
            row.back.color = sel ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.18f) : new Color(0f, 0f, 0f, 0.25f);
            row.name.color = left == 0 ? HintCol : (sel ? Highlight : TextCol);
            row.price.color = affordable ? Highlight : Bad;
            row.name.text = item != null ? item.displayName : e.itemId;
            row.price.text = e.price + " Altın";
            row.stock.text = left < 0 ? "" : (left == 0 ? "TÜKENDİ" : "x" + left);
            row.icon.sprite = item != null ? item.Icon : null;
            row.icon.enabled = row.icon.sprite != null;
        }
        if (selected >= 0 && selected < rows.Count)
        {
            var item = ItemDefinition.Get(vendor.Stock[rows[selected].index].itemId);
            desc.text = item != null ? item.description : "";
            descIcon.sprite = item != null ? item.Icon : null;
            descIcon.enabled = descIcon.sprite != null;
            int have = item != null && !item.instant ? Inventory.Count(item) : -1;
            if (have > 0) desc.text += "\nÇantanda: " + have;
        }
    }

    private void RebuildRows()
    {
        foreach (var r in rows) if (r.root != null) Destroy(r.root.gameObject);
        rows.Clear();
        if (vendor == null) return;
        const float h = 72f, gap = 8f;
        for (int i = 0; i < vendor.Stock.Count; i++)
        {
            var row = new Row { index = i };
            row.root = NewRect("Row" + i, list);
            row.root.anchorMin = new Vector2(0f, 1f); row.root.anchorMax = new Vector2(1f, 1f); row.root.pivot = new Vector2(0.5f, 1f);
            row.root.sizeDelta = new Vector2(0f, h);
            row.root.anchoredPosition = new Vector2(0f, -i * (h + gap));
            row.back = row.root.gameObject.AddComponent<Image>();
            var btn = row.root.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int captured = rows.Count;
            btn.onClick.AddListener(() => { Select(captured); TryBuy(captured); });
            var trig = row.root.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (selected != captured) Select(captured); });
            trig.triggers.Add(enter);

            var iconRT = NewRect("Icon", row.root);
            iconRT.anchorMin = iconRT.anchorMax = iconRT.pivot = new Vector2(0f, 0.5f);
            iconRT.sizeDelta = new Vector2(56f, 56f);
            iconRT.anchoredPosition = new Vector2(10f, 0f);
            row.icon = iconRT.gameObject.AddComponent<Image>();
            row.icon.preserveAspect = true;
            row.icon.raycastTarget = false;

            row.name = NewText("Name", row.root, 32, TextAnchor.MiddleLeft, TextCol);
            SetSpan(row.name.rectTransform, 80f, -330f);
            row.stock = NewText("Stock", row.root, 24, TextAnchor.MiddleRight, HintCol);
            SetSpan(row.stock.rectTransform, -330f, -200f, true);
            row.price = NewText("Price", row.root, 30, TextAnchor.MiddleRight, Highlight);
            SetSpan(row.price.rectTransform, -190f, -14f, true);
            rows.Add(row);
        }
    }

    // sol kenardan 'left' ... sag kenardan 'right' (negatif = sagdan iceri)
    private static void SetSpan(RectTransform rt, float left, float right, bool fromRight = false)
    {
        if (fromRight)
        {
            rt.anchorMin = new Vector2(1f, 0f); rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(left, 0f); rt.offsetMax = new Vector2(right, 0f);
        }
        else
        {
            rt.anchorMin = new Vector2(0f, 0f); rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(left, 0f); rt.offsetMax = new Vector2(right, 0f);
        }
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;   // HUD ustu, duraklatma alti
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        var rootRT = (RectTransform)transform;
        var dim = NewRect("Dim", rootRT);
        Stretch(dim, 0f);
        var dimImg = dim.gameObject.AddComponent<Image>();
        dimImg.color = theme != null ? theme.pauseOverlay : new Color(0.03f, 0f, 0.01f, 0.65f);

        var panel = NewRect("Panel", rootRT);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.sizeDelta = new Vector2(900f, 720f);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.color = new Color(Back.r, Back.g, Back.b, 0.95f);
        var frame = theme != null ? theme.Get(UITheme.Slot.PausePanel) : null;
        if (frame != null) { pImg.sprite = frame; pImg.type = Image.Type.Sliced; pImg.color = Color.white; }
        else { var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(3f, -3f); }

        title = NewText("Title", panel, 52, TextAnchor.UpperCenter, TitleCol, true);
        Top(title.rectTransform, 28f, 70f);
        greeting = NewText("Greeting", panel, 24, TextAnchor.UpperCenter, HintCol);
        Top(greeting.rectTransform, 100f, 36f);
        greeting.fontStyle = FontStyle.Italic;

        // altin
        var goldRT = NewRect("Gold", panel);
        goldRT.anchorMin = goldRT.anchorMax = goldRT.pivot = new Vector2(1f, 1f);
        goldRT.sizeDelta = new Vector2(220f, 48f);
        goldRT.anchoredPosition = new Vector2(-30f, -34f);
        var gIcon = NewRect("Icon", goldRT);
        gIcon.anchorMin = gIcon.anchorMax = gIcon.pivot = new Vector2(1f, 0.5f);
        gIcon.sizeDelta = new Vector2(40f, 40f);
        gIcon.anchoredPosition = Vector2.zero;
        var gImg = gIcon.gameObject.AddComponent<Image>();
        gImg.sprite = ItemDefinition.Gold.Icon; gImg.preserveAspect = true; gImg.raycastTarget = false;
        goldText = NewText("Amount", goldRT, 34, TextAnchor.MiddleRight, Highlight);
        Stretch(goldText.rectTransform, 0f);
        goldText.rectTransform.offsetMax = new Vector2(-50f, 0f);

        list = NewRect("List", panel);
        list.anchorMin = new Vector2(0f, 1f); list.anchorMax = new Vector2(1f, 1f); list.pivot = new Vector2(0.5f, 1f);
        list.offsetMin = new Vector2(40f, -470f);
        list.offsetMax = new Vector2(-40f, -160f);

        // aciklama kutusu
        var descRT = NewRect("Description", panel);
        descRT.anchorMin = new Vector2(0f, 0f); descRT.anchorMax = new Vector2(1f, 0f); descRT.pivot = new Vector2(0.5f, 0f);
        descRT.offsetMin = new Vector2(40f, 90f); descRT.offsetMax = new Vector2(-40f, 220f);
        var dImg = descRT.gameObject.AddComponent<Image>();
        dImg.color = new Color(0f, 0f, 0f, 0.3f);
        var diRT = NewRect("Icon", descRT);
        diRT.anchorMin = diRT.anchorMax = diRT.pivot = new Vector2(0f, 0.5f);
        diRT.sizeDelta = new Vector2(84f, 84f);
        diRT.anchoredPosition = new Vector2(20f, 0f);
        descIcon = diRT.gameObject.AddComponent<Image>();
        descIcon.preserveAspect = true; descIcon.raycastTarget = false;
        desc = NewText("Text", descRT, 26, TextAnchor.MiddleLeft, TextCol);
        Stretch(desc.rectTransform, 0f);
        desc.rectTransform.offsetMin = new Vector2(124f, 10f);
        desc.rectTransform.offsetMax = new Vector2(-20f, -10f);
        desc.horizontalOverflow = HorizontalWrapMode.Wrap;

        message = NewText("Message", panel, 28, TextAnchor.MiddleCenter, Highlight);
        message.rectTransform.anchorMin = new Vector2(0f, 0f); message.rectTransform.anchorMax = new Vector2(1f, 0f);
        message.rectTransform.pivot = new Vector2(0.5f, 0f);
        message.rectTransform.offsetMin = new Vector2(20f, 48f); message.rectTransform.offsetMax = new Vector2(-20f, 86f);

        hint = NewText("Hint", panel, 22, TextAnchor.MiddleCenter, HintCol);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f); hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.offsetMin = new Vector2(20f, 14f); hint.rectTransform.offsetMax = new Vector2(-20f, 46f);
        hint.text = "W / S  ·  seç        E / Enter  ·  satın al        ESC  ·  kapat";
    }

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
