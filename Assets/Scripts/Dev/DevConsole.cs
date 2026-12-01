using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Gelistirici konsolu. Oyun icinde T ile acilir (ekranin ustunde), komut yazip Enter'a bas. ESC: kapat.
/// Acikken oyun durur ve karakter kontrolleri kilitlenir (yazarken karakter yurumesin).
/// Sahneye eklemeye gerek yok: oyun baslarken kendini kurar. Sadece karakterin oldugu sahnelerde acilir (ana menude degil).
///
/// Komutlar (buyuk/kucuk harf ve Turkce karakter fark etmez: "RUH VURUŞU" = "ruh vurusu"):
///   ruh vurusu : Ruh Vurusu yetenegini altin harcamadan acar ve ruh barini doldurur
///   ruh doldur : ruh barini doldurur (Ruh Vurusu her vurusta 50 ruh harcar)
///   500 coin   : o kadar altin verir ("coin 500", "500 altin" de olur)
///   yardim     : komut listesi
///   temizle    : konsol yazilarini siler
/// Yeni komut eklemek icin Run() icindeki switch'e bir satir ekle.
/// </summary>
public class DevConsole : MonoBehaviour
{
    private static DevConsole instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        if (instance != null) return;
        instance = new GameObject("DevConsole", typeof(RectTransform)).AddComponent<DevConsole>();
    }

    public static bool IsOpen => instance != null && instance.open;

    private const int MaxLines = 9;

    private bool open;
    private int openFrame;
    private float prevTimeScale = 1f;
    private readonly List<string> lines = new List<string>();
    private readonly List<string> history = new List<string>();
    private int historyIndex;

    private UITheme theme;
    private CanvasGroup group;
    private InputField field;
    private Text logText;

    private void Awake()
    {
        theme = UITheme.Default;
        DontDestroyOnLoad(gameObject);
        Build();
        SetVisible(false);
        Log("Konsol hazır. Komutlar için 'yardım' yaz.");
    }

    // ---------------- Ac / kapat ----------------
    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        if (!open)
        {
            if (kb.tKey.wasPressedThisFrame && !PauseMenu.BlocksGameplayInput && FindAnyObjectByType<PlayerMovement>() != null)
                Open();
            return;
        }

        // acan T harfi kutuya yazilmasin: kutu bir sonraki karede odaklanir
        if (Time.frameCount == openFrame + 1) { field.text = ""; field.ActivateInputField(); }
        if (Time.frameCount <= openFrame + 1) return;

        if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            string cmd = field.text;
            field.text = "";
            if (!string.IsNullOrWhiteSpace(cmd)) { history.Add(cmd); historyIndex = history.Count; Run(cmd); }
            field.ActivateInputField();
        }
        // yukari/asagi ok: onceki komutlar
        if (history.Count > 0 && kb.upArrowKey.wasPressedThisFrame) { historyIndex = Mathf.Max(0, historyIndex - 1); SetField(history[historyIndex]); }
        if (history.Count > 0 && kb.downArrowKey.wasPressedThisFrame)
        {
            historyIndex = Mathf.Min(history.Count, historyIndex + 1);
            SetField(historyIndex < history.Count ? history[historyIndex] : "");
        }
        if (!field.isFocused) field.ActivateInputField();
    }

    private void SetField(string s)
    {
        field.text = s;
        field.caretPosition = s.Length;
    }

    private void Open()
    {
        open = true;
        openFrame = Time.frameCount;
        ModalUI.Open();
        prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        EnsureEventSystem();
        SetVisible(true);
    }

    private void Close()
    {
        if (!open) return;
        open = false;
        field.DeactivateInputField();
        SetVisible(false);
        Time.timeScale = prevTimeScale;
        ModalUI.Close();
    }

    private void OnDestroy()
    {
        if (open) Close();
        if (instance == this) instance = null;
    }

    // ---------------- Komutlar ----------------
    private void Run(string raw)
    {
        Log("> " + raw.Trim());
        string cmd = Normalize(raw);
        if (TryGold(cmd)) return;
        switch (cmd)
        {
            case "ruh vurusu":
                var node = SkillTree.Find("g2");
                bool unlocked = SkillTree.ForceUnlock("g2");
                // Ruh Vurusu ruh barindan 50 harcar; bar bosken basili tutmak normal saldiri yapar. Hemen denenebilsin diye doldur.
                bool filled = FillSoul();
                if (unlocked)
                {
                    Log("<color=#ffcc66>" + (node != null ? node.name : "Ruh Vuruşu") + " açıldı.</color> Altın harcanmadı" +
                        (filled ? ", ruh barı dolduruldu (2 vuruşluk)." : "."));
                    GameFeel.PlaySound("Pickup", 0.6f);
                }
                else Log("Ruh Vuruşu zaten açık." + (filled ? " Ruh barı dolduruldu." : ""));
                Log("Kullanım: yerdeyken sol tıkı basılı tut, hale parlayınca (~0,7 sn) bırak. Her vuruş 50 ruh harcar.");
                break;
            case "ruh":
            case "ruh doldur":
                if (!PlayerUpgrades.HasSpiritStrike) Log("Önce Ruh Vuruşu açılmalı ('ruh vuruşu' yaz).");
                else if (FillSoul()) Log("Ruh barı dolduruldu.");
                else Log("Karakter bulunamadı.");
                break;
            case "yardim":
            case "help":
                Log("Komutlar:  [sayı] coin (ör. 500 coin)  ·  ruh vuruşu  ·  ruh doldur  ·  yardım  ·  temizle      (ESC: kapat, ↑/↓: önceki komutlar)");
                break;
            case "temizle":
            case "clear":
                lines.Clear();
                RefreshLog();
                break;
            default:
                Log("<color=#ff7766>Bilinmeyen komut:</color> " + raw.Trim() + "   ('yardım' yaz)");
                break;
        }
    }

    /// <summary>
    /// "500 coin" (ya da "coin 500", "500 altin", "500 gold"): o kadar altin verir.
    /// Canta dolarsa sigan kadarini verir ve soyler. Komut altin komutu degilse false.
    /// </summary>
    private bool TryGold(string cmd)
    {
        var m = System.Text.RegularExpressions.Regex.Match(cmd, @"^(?:(\d+)\s*(?:coin|altin|gold)|(?:coin|altin|gold)\s*(\d+))$");
        if (!m.Success)
        {
            if (cmd == "coin" || cmd == "altin" || cmd == "gold") { Log("Kaç altın? Örnek:  500 coin"); return true; }
            return false;
        }
        string digits = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
        if (!int.TryParse(digits, out int amount) || amount <= 0)
        {
            Log("<color=#ff7766>Geçersiz miktar.</color> Örnek:  500 coin");
            return true;
        }
        int left = Inventory.Add(ItemDefinition.Gold, amount);
        int added = amount - left;
        int total = Inventory.Count(ItemDefinition.Gold);
        if (added <= 0) Log("<color=#ff7766>Çantada altına yer yok.</color> (Şu an " + total + " altın)");
        else
        {
            Log("<color=#ffcc66>+" + added + " altın</color>  ·  toplam " + total +
                (left > 0 ? "   (çanta doldu, " + left + " altın sığmadı)" : ""));
            GameFeel.PlaySound("Pickup", 0.6f);
        }
        return true;
    }

    /// <summary>Karakterin ruh barini doldurur. Karakter yoksa false.</summary>
    private static bool FillSoul()
    {
        var pm = FindAnyObjectByType<PlayerMovement>();
        var soul = pm != null ? pm.GetComponent<PlayerSoul>() : null;
        if (soul == null) return false;
        soul.Fill();
        return true;
    }

    /// <summary>Kucuk harf, Turkce karakterler sadelesir, fazla bosluklar tek bosluk olur.</summary>
    private static string Normalize(string s)
    {
        var sb = new StringBuilder();
        bool space = false;
        foreach (char ch in s.Trim())
        {
            char c = ch;
            switch (c)
            {
                case 'ı': case 'I': case 'İ': c = 'i'; break;
                case 'ş': case 'Ş': c = 's'; break;
                case 'ğ': case 'Ğ': c = 'g'; break;
                case 'ü': case 'Ü': c = 'u'; break;
                case 'ö': case 'Ö': c = 'o'; break;
                case 'ç': case 'Ç': c = 'c'; break;
                default: c = char.ToLowerInvariant(c); break;
            }
            if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
            if (space) { sb.Append(' '); space = false; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    private void Log(string s)
    {
        lines.Add(s);
        while (lines.Count > MaxLines) lines.RemoveAt(0);
        RefreshLog();
    }

    private void RefreshLog()
    {
        if (logText != null) logText.text = string.Join("\n", lines);
    }

    // ---------------- Kurulum ----------------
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

    private Font UIFont => theme != null && theme.buttonFont != null ? theme.buttonFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;   // her seyin ustunde
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        group = gameObject.AddComponent<CanvasGroup>();

        // ustte yari saydam serit
        var panel = NewRect("Panel", (RectTransform)transform);
        panel.anchorMin = new Vector2(0f, 1f); panel.anchorMax = new Vector2(1f, 1f); panel.pivot = new Vector2(0.5f, 1f);
        panel.offsetMin = new Vector2(0f, -360f); panel.offsetMax = Vector2.zero;
        var bg = panel.gameObject.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.01f, 0.02f, 0.88f);
        var line = NewRect("Line", panel);
        line.anchorMin = new Vector2(0f, 0f); line.anchorMax = new Vector2(1f, 0f); line.pivot = new Vector2(0.5f, 0f);
        line.offsetMin = Vector2.zero; line.offsetMax = new Vector2(0f, 3f);
        line.gameObject.AddComponent<Image>().color = theme != null ? theme.hudBarBorder : new Color(0.55f, 0.40f, 0.28f, 0.9f);

        var title = NewText("Title", panel, 22, TextAnchor.UpperLeft, new Color(1f, 0.62f, 0.3f, 0.9f));
        title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.pivot = new Vector2(0.5f, 1f);
        title.rectTransform.offsetMin = new Vector2(30f, -46f); title.rectTransform.offsetMax = new Vector2(-30f, -14f);
        title.text = "KONSOL    ·    Enter: çalıştır    ·    ESC: kapat";

        logText = NewText("Log", panel, 26, TextAnchor.LowerLeft, new Color(0.85f, 0.78f, 0.7f, 1f));
        logText.supportRichText = true;
        logText.rectTransform.anchorMin = Vector2.zero; logText.rectTransform.anchorMax = Vector2.one;
        logText.rectTransform.offsetMin = new Vector2(30f, 78f); logText.rectTransform.offsetMax = new Vector2(-30f, -52f);
        logText.verticalOverflow = VerticalWrapMode.Truncate;

        // komut kutusu
        var box = NewRect("Input", panel);
        box.anchorMin = new Vector2(0f, 0f); box.anchorMax = new Vector2(1f, 0f); box.pivot = new Vector2(0.5f, 0f);
        box.offsetMin = new Vector2(24f, 16f); box.offsetMax = new Vector2(-24f, 66f);
        var boxImg = box.gameObject.AddComponent<Image>();
        boxImg.color = new Color(0f, 0f, 0f, 0.55f);

        var prefix = NewText("Prefix", box, 30, TextAnchor.MiddleLeft, new Color(1f, 0.8f, 0.48f, 1f));
        prefix.rectTransform.anchorMin = Vector2.zero; prefix.rectTransform.anchorMax = new Vector2(0f, 1f);
        prefix.rectTransform.pivot = new Vector2(0f, 0.5f);
        prefix.rectTransform.offsetMin = new Vector2(12f, 0f); prefix.rectTransform.offsetMax = new Vector2(40f, 0f);
        prefix.text = ">";

        var text = NewText("Text", box, 30, TextAnchor.MiddleLeft, Color.white);
        text.supportRichText = false;
        Stretch(text.rectTransform, 48f, 12f);
        var placeholder = NewText("Placeholder", box, 30, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.3f));
        placeholder.fontStyle = FontStyle.Italic;
        placeholder.text = "komut yaz... (ör. ruh vuruşu)";
        Stretch(placeholder.rectTransform, 48f, 12f);

        field = box.gameObject.AddComponent<InputField>();
        field.textComponent = text;
        field.placeholder = placeholder;
        field.lineType = InputField.LineType.SingleLine;
        field.caretWidth = 3;
        field.customCaretColor = true;
        field.caretColor = new Color(1f, 0.8f, 0.48f, 1f);
        field.targetGraphic = boxImg;
        var nav = field.navigation; nav.mode = Navigation.Mode.None; field.navigation = nav;
    }

    private static RectTransform NewRect(string name, RectTransform parent)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static void Stretch(RectTransform rt, float left, float right)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, 0f); rt.offsetMax = new Vector2(-right, 0f);
    }

    private Text NewText(string name, RectTransform parent, int size, TextAnchor align, Color color)
    {
        var t = NewRect(name, parent).gameObject.AddComponent<Text>();
        t.font = UIFont;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
