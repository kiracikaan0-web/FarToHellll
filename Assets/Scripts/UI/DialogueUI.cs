using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Ekranin altinda konusma kutusu: konusanin adi, sozu (harf harf yazilir) ve secenekler.
/// Prefab gerekmez, ilk acilista kodla kurulur (renk ve font UI Theme'den). Acikken oyun durur.
/// W/S veya oklar: sec, E / Enter: sec, ESC / Q: ayril. Seceneklere fareyle de tiklanir.
///
/// Kullanim:
///   DialogueUI.Open(sahip, "Satici", "Merhaba", new[] { "Naber?", "Elinde neler var?" }, secim => { ... });
///   Secim geri cagrisi icinde DialogueUI.Say(...) ile konusmayi surdur ya da DialogueUI.Close() ile kapat.
/// </summary>
public class DialogueUI : MonoBehaviour
{
    private static DialogueUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    public static bool IsOpen => instance != null && instance.open;
    public static bool IsOpenFor(object owner) => IsOpen && ReferenceEquals(instance.owner, owner);

    /// <summary>Konusmayi acar. onChoose secilen secenegin sirasini alir (0, 1, ...).</summary>
    public static void Open(object owner, string speaker, string line, string[] options, Action<int> onChoose)
    {
        if (instance == null) instance = new GameObject("DialogueUI", typeof(RectTransform)).AddComponent<DialogueUI>();
        instance.Show(owner, speaker, line, options, onChoose);
    }

    /// <summary>Acik konusmada yeni bir soz (ve istersen yeni secenekler) gosterir.</summary>
    public static void Say(string line, string[] options = null)
    {
        if (!IsOpen) return;
        instance.SetLine(line, options ?? instance.options);
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    private const float CharsPerSecond = 50f;
    private const int MaxOptions = 4;

    private UITheme theme;
    private bool open;
    private object owner;
    private Action<int> onChoose;
    private string[] options = new string[0];
    private string fullLine = "";
    private float typed;
    private int selected, openFrame;
    private float prevTimeScale = 1f;

    private CanvasGroup group;
    private Text speakerText, lineText, hint;
    private readonly Text[] optionTexts = new Text[MaxOptions];
    private InputAction up, down, choose, close;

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
        close = MakeAction("Close", "<Keyboard>/escape", "<Keyboard>/q", "<Gamepad>/buttonEast", "<Gamepad>/start");
        Build();
        SetVisible(false);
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
        foreach (var a in new[] { up, down, choose, close }) a?.Dispose();
        if (instance == this) instance = null;
    }

    // ---------------- Ac / kapat ----------------
    private void Show(object who, string speaker, string line, string[] opts, Action<int> callback)
    {
        owner = who;
        onChoose = callback;
        if (!open)
        {
            open = true;
            ModalUI.Open();
            prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
        }
        openFrame = Time.frameCount;
        EnsureEventSystem();
        speakerText.text = speaker != null ? speaker.ToUpperInvariant() : "";
        SetLine(line, opts);
        SetVisible(true);
    }

    private void Hide()
    {
        if (!open) return;
        open = false;
        SetVisible(false);
        Time.timeScale = prevTimeScale;
        ModalUI.Close();
        owner = null;
        onChoose = null;
    }

    private void SetLine(string line, string[] opts)
    {
        fullLine = line ?? "";
        typed = 0f;
        lineText.text = "";
        options = opts ?? new string[0];
        selected = 0;
        openFrame = Time.frameCount;
        RefreshOptions();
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

    // ---------------- Girdi ----------------
    private bool Typing => typed < fullLine.Length;

    private void Update()
    {
        if (!open) return;
        if (owner is UnityEngine.Object o && o == null) { Hide(); return; }

        if (Typing)
        {
            typed = Mathf.Min(fullLine.Length, typed + CharsPerSecond * Time.unscaledDeltaTime);
            lineText.text = fullLine.Substring(0, (int)typed);
            if (!Typing) RefreshOptions();
        }

        if (Time.frameCount == openFrame) return;   // acan E tusu ayni karede secim yapmasin
        if (close.WasPressedThisFrame()) { Hide(); return; }

        if (choose.WasPressedThisFrame())
        {
            if (Typing) { typed = fullLine.Length; lineText.text = fullLine; RefreshOptions(); }   // once sozu tamamla
            else Choose(selected);
            return;
        }
        if (Typing || options.Length == 0) return;
        if (up.WasPressedThisFrame()) { selected = (selected - 1 + options.Length) % options.Length; RefreshOptions(); }
        if (down.WasPressedThisFrame()) { selected = (selected + 1) % options.Length; RefreshOptions(); }
    }

    private void Choose(int i)
    {
        if (!open || Typing || i < 0 || i >= options.Length) return;
        selected = i;
        var cb = onChoose;
        cb?.Invoke(i);
    }

    private void RefreshOptions()
    {
        bool show = !Typing;
        for (int i = 0; i < MaxOptions; i++)
        {
            var t = optionTexts[i];
            bool has = i < options.Length;
            t.transform.parent.gameObject.SetActive(has);
            if (!has) continue;
            bool sel = i == selected;
            t.text = (sel ? "›  " : "    ") + options[i];
            var c = sel ? Highlight : TextCol;
            c.a = show ? 1f : 0.35f;
            t.color = c;
        }
    }

    // ---------------- Kurulum ----------------
    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 59;   // HUD ustu, satis penceresi alti
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        var rootRT = (RectTransform)transform;
        var panel = NewRect("Panel", rootRT);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0f);
        panel.sizeDelta = new Vector2(1500f, 280f);
        panel.anchoredPosition = new Vector2(0f, 40f);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.color = new Color(Back.r, Back.g, Back.b, 0.95f);
        var frame = theme != null ? theme.Get(UITheme.Slot.PausePanel) : null;
        if (frame != null) { pImg.sprite = frame; pImg.type = Image.Type.Sliced; pImg.color = Color.white; }
        else { var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(3f, -3f); }

        // konusan + soz (sol)
        speakerText = NewText("Speaker", panel, 40, TextAnchor.UpperLeft, TitleCol, true);
        Place(speakerText.rectTransform, 40f, 24f, 900f, 56f);
        lineText = NewText("Line", panel, 32, TextAnchor.UpperLeft, TextCol);
        Place(lineText.rectTransform, 40f, 88f, 900f, 140f);
        lineText.horizontalOverflow = HorizontalWrapMode.Wrap;
        lineText.fontStyle = FontStyle.Italic;

        // ayirici cizgi
        var sep = NewRect("Separator", panel);
        sep.anchorMin = sep.anchorMax = sep.pivot = new Vector2(0f, 1f);
        sep.sizeDelta = new Vector2(3f, 200f);
        sep.anchoredPosition = new Vector2(970f, -36f);
        var sImg = sep.gameObject.AddComponent<Image>();
        sImg.color = new Color(Border.r, Border.g, Border.b, 0.6f);
        sImg.raycastTarget = false;

        // secenekler (sag)
        for (int i = 0; i < MaxOptions; i++)
        {
            var row = NewRect("Option" + i, panel);
            row.anchorMin = row.anchorMax = row.pivot = new Vector2(0f, 1f);
            row.sizeDelta = new Vector2(480f, 52f);
            row.anchoredPosition = new Vector2(1000f, -40f - i * 56f);
            var hit = row.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);   // gorunmez, fareyle tiklanabilsin
            var btn = row.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int idx = i;
            btn.onClick.AddListener(() => Choose(idx));
            var trig = row.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (!Typing && idx < options.Length) { selected = idx; RefreshOptions(); } });
            trig.triggers.Add(enter);
            var t = NewText("Text", row, 34, TextAnchor.MiddleLeft, TextCol);
            Stretch(t.rectTransform);
            optionTexts[i] = t;
        }

        hint = NewText("Hint", panel, 20, TextAnchor.MiddleRight, HintCol);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f); hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.offsetMin = new Vector2(20f, 12f); hint.rectTransform.offsetMax = new Vector2(-30f, 40f);
        hint.text = "W / S  ·  seç        E  ·  tamam        ESC  ·  ayrıl";
    }

    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    /// <summary>Panelin sol ustune gore konum (x, y asagi dogru) ve boyut.</summary>
    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, -y);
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
