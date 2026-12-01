using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Kamp atesinde dinlenirken sag ustte acilan menu. Prefab gerekmez, kodla kurulur (renk ve font UI Theme'den).
/// Oyunu durdurmaz (ates ve karakter canli kalir) ama oyuncu kontrollerini kilitler (ModalUI).
/// W/S veya oklar: sec, E / Enter: sec, ESC / Q: "Kalk" (son secenek). Fareyle de tiklanir.
/// Baska bir pencere (envanter, muskalar) acikken menu gizlenir ve girdi almaz; o kapaninca geri gelir.
///
/// Kullanim: RestMenuUI.Open("KAMP ATEŞİ", new[] { "Dinlen", "Kalk" }, secim => { ... });  RestMenuUI.Close();
/// </summary>
public class RestMenuUI : MonoBehaviour
{
    private static RestMenuUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool IsOpen => instance != null && instance.open;

    public static void Open(string title, string[] options, Action<int> onChoose)
    {
        if (instance == null) instance = new GameObject("RestMenuUI", typeof(RectTransform)).AddComponent<RestMenuUI>();
        instance.Show(title, options, onChoose);
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    private const int MaxOptions = 6;
    private const float SlideTime = 0.25f;

    private UITheme theme;
    private bool open;
    private string[] options = new string[0];
    private Action<int> onChoose;
    private int selected, openFrame, otherWindowFrame = -10;
    private float shownAt;

    private CanvasGroup group;
    private RectTransform panel;
    private Text title, hint;
    private readonly Text[] optionTexts = new Text[MaxOptions];
    private InputAction up, down, choose, cancel;

    private Color Back => theme != null ? theme.hudBarBack : new Color(0.05f, 0.01f, 0.02f, 0.85f);
    private Color Border => theme != null ? theme.hudBarBorder : new Color(0.55f, 0.40f, 0.28f, 0.9f);
    private Color TextCol => theme != null ? theme.buttonNormal : new Color(0.8f, 0.72f, 0.64f, 1f);
    private Color Highlight => theme != null ? theme.buttonSelected : new Color(1f, 0.8f, 0.48f, 1f);
    private Color TitleCol => theme != null ? theme.titleColor : new Color(1f, 0.62f, 0.3f, 1f);
    private Color HintCol => theme != null ? theme.hintColor : new Color(0.8f, 0.65f, 0.55f, 0.6f);

    private void Awake()
    {
        theme = UITheme.Default;
        DontDestroyOnLoad(gameObject);
        up = MakeAction("Up", "<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
        down = MakeAction("Down", "<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
        choose = MakeAction("Choose", "<Keyboard>/e", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonSouth");
        cancel = MakeAction("Cancel", "<Keyboard>/escape", "<Keyboard>/q", "<Gamepad>/buttonEast");
        Build();
        SetVisible(0f);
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
        foreach (var a in new[] { up, down, choose, cancel }) a?.Dispose();
        if (instance == this) instance = null;
    }

    // ---------------- Ac / kapat ----------------
    private void Show(string t, string[] opts, Action<int> callback)
    {
        if (!open) { open = true; ModalUI.Open(); shownAt = Time.unscaledTime; }
        onChoose = callback;
        options = opts ?? new string[0];
        selected = 0;
        openFrame = Time.frameCount;
        EnsureEventSystem();
        title.text = t;
        float h = 96f + options.Length * 58f + 44f;
        panel.sizeDelta = new Vector2(440f, h);
        Refresh();
    }

    private void Hide()
    {
        if (!open) return;
        open = false;
        SetVisible(0f);
        ModalUI.Close();
        onChoose = null;
    }

    private void SetVisible(float a)
    {
        group.alpha = a;
        group.blocksRaycasts = a > 0.5f;
        group.interactable = a > 0.5f;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // ---------------- Girdi ----------------
    /// <summary>Envanter / muska / duraklatma penceresi ustte mi (o an ve kapandigi karede menu girdi almaz).</summary>
    private bool OtherWindowOpen
    {
        get
        {
            bool other = InventoryUI.IsOpenOrJustClosed || CharmUI.IsOpen || PauseMenu.IsPaused;
            if (other) otherWindowFrame = Time.frameCount;
            return other || Time.frameCount <= otherWindowFrame + 1;
        }
    }

    private void Update()
    {
        if (!open) return;

        bool hidden = OtherWindowOpen;
        // saga dogru kayarak gelme + diger pencere acikken gizlenme
        float k = Mathf.Clamp01((Time.unscaledTime - shownAt) / SlideTime);
        float e = 1f - (1f - k) * (1f - k);
        panel.anchoredPosition = new Vector2(Mathf.Lerp(480f, -40f, e), -40f);
        SetVisible(hidden ? 0f : e);
        if (hidden || Time.frameCount == openFrame) return;

        if (cancel.WasPressedThisFrame()) { Choose(options.Length - 1); return; }
        if (options.Length == 0) return;
        if (up.WasPressedThisFrame()) { selected = (selected - 1 + options.Length) % options.Length; Refresh(); }
        if (down.WasPressedThisFrame()) { selected = (selected + 1) % options.Length; Refresh(); }
        if (choose.WasPressedThisFrame()) Choose(selected);
    }

    private void Choose(int i)
    {
        if (!open || i < 0 || i >= options.Length) return;
        selected = i;
        Refresh();
        openFrame = Time.frameCount;   // ayni karede ikinci kez secilmesin
        onChoose?.Invoke(i);
    }

    private void Refresh()
    {
        for (int i = 0; i < MaxOptions; i++)
        {
            bool has = i < options.Length;
            optionTexts[i].transform.parent.gameObject.SetActive(has);
            if (!has) continue;
            bool sel = i == selected;
            optionTexts[i].text = (sel ? "›  " : "    ") + options[i];
            optionTexts[i].color = sel ? Highlight : TextCol;
        }
    }

    // ---------------- Kurulum ----------------
    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 58;   // HUD ustu, diger pencerelerin alti
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        panel = NewRect("Panel", (RectTransform)transform);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
        panel.sizeDelta = new Vector2(440f, 400f);
        panel.anchoredPosition = new Vector2(-40f, -40f);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.color = new Color(Back.r, Back.g, Back.b, 0.95f);
        var frame = theme != null ? theme.Get(UITheme.Slot.PausePanel) : null;
        if (frame != null) { pImg.sprite = frame; pImg.type = Image.Type.Sliced; pImg.color = Color.white; }
        else { var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(3f, -3f); }

        title = NewText("Title", panel, 40, TextAnchor.MiddleCenter, TitleCol, true);
        Top(title.rectTransform, 22f, 56f);

        var sep = NewRect("Separator", panel);
        sep.anchorMin = new Vector2(0f, 1f); sep.anchorMax = new Vector2(1f, 1f); sep.pivot = new Vector2(0.5f, 1f);
        sep.offsetMin = new Vector2(40f, -86f); sep.offsetMax = new Vector2(-40f, -83f);
        var sImg = sep.gameObject.AddComponent<Image>();
        sImg.color = new Color(Border.r, Border.g, Border.b, 0.6f);
        sImg.raycastTarget = false;

        for (int i = 0; i < MaxOptions; i++)
        {
            var row = NewRect("Option" + i, panel);
            row.anchorMin = new Vector2(0f, 1f); row.anchorMax = new Vector2(1f, 1f); row.pivot = new Vector2(0.5f, 1f);
            row.offsetMin = new Vector2(44f, -(100f + i * 58f + 52f)); row.offsetMax = new Vector2(-30f, -(100f + i * 58f));
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var btn = row.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int idx = i;
            btn.onClick.AddListener(() => { if (!OtherWindowOpen) Choose(idx); });
            var trig = row.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (idx < options.Length) { selected = idx; Refresh(); } });
            trig.triggers.Add(enter);
            var t = NewText("Text", row, 36, TextAnchor.MiddleLeft, TextCol);
            t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            optionTexts[i] = t;
        }

        hint = NewText("Hint", panel, 19, TextAnchor.MiddleCenter, HintCol);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f); hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.offsetMin = new Vector2(10f, 12f); hint.rectTransform.offsetMax = new Vector2(-10f, 40f);
        hint.text = "W / S  ·  seç      E  ·  tamam      ESC  ·  kalk";
    }

    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        return rt;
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
