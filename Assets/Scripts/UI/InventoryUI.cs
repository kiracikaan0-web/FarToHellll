using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Envanter ekrani: Tab / I (gamepad Select) ile her yerde acilir, ESC menusundeki ENVANTER / KONTROLLER butonlari da acar.
/// Sekmeler: MUSKALAR (sadece goruntuleme; takmak icin ates), ESYALAR, KARAKTER (degerler + acik yetenekler), KONTROLLER.
/// Q / E (gamepad LB / RB) sekme degistirir, A / D (oklar) secer, Tab / ESC kapatir. Fare ile de calisir.
/// Oyun sirasinda acilirsa oyunu durdurur; duraklatma menusunden acilirsa kapaninca menuye doner.
/// Prefab gerekmez, kodla kurulur; oyuncu olan her sahnede calisir.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    public enum Tab { Charms, Items, Character, Controls }

    private static InventoryUI instance;
    private static int lastCloseFrame = -10;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; lastCloseFrame = -10; }

    /// <summary>Acik mi (ya da bu karede kapandi mi): ESC'nin duraklatmaya gecmemesi icin.</summary>
    public static bool IsOpenOrJustClosed => (instance != null && instance.open) || Time.frameCount <= lastCloseFrame;
    public static bool IsOpen => instance != null && instance.open;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init() => Ensure();

    private static InventoryUI Ensure()
    {
        if (instance == null) instance = new GameObject("InventoryUI", typeof(RectTransform)).AddComponent<InventoryUI>();
        return instance;
    }

    /// <summary>Envanteri acar (duraklatma menusunden de cagrilir).</summary>
    public static void Open(Tab tab, GameObject returnSelection = null)
    {
        if (CharmUI.IsOpen) return;   // ates basindaki muska paneli oncelikli
        Ensure().Show(tab, returnSelection);
    }

    public static void Close()
    {
        if (instance != null) instance.Hide();
    }

    // ---------------- Durum ----------------
    private UITheme theme;
    private bool open, pausedByMe;
    private Tab tab;
    private int selected, openFrame;
    private float prevTimeScale = 1f;
    private GameObject returnTo;

    private CanvasGroup group;
    private readonly RectTransform[] pages = new RectTransform[4];
    private readonly Text[] tabLabels = new Text[4];
    private readonly Image[] tabBacks = new Image[4];
    private Text goldText, infoName, infoDesc, infoStatus, charStats, charSkills, hintText;
    private RectTransform infoBox;

    private class Cell { public Image back, icon, mark; public Text name, count; public object key; }
    private readonly List<Cell> charmCells = new List<Cell>();
    private readonly List<Cell> itemCells = new List<Cell>();
    private readonly List<Image> charmSlots = new List<Image>();

    private InputAction toggleKey, closeKey, prevTab, nextTab, left, right;

    private static readonly string[] TabNames = { "MUSKALAR", "EŞYALAR", "KARAKTER", "KONTROLLER" };

    private Color TextCol => theme != null ? theme.buttonNormal : new Color(0.8f, 0.72f, 0.64f, 1f);
    private Color Highlight => theme != null ? theme.buttonSelected : new Color(1f, 0.8f, 0.48f, 1f);
    private Color TitleCol => theme != null ? theme.titleColor : new Color(1f, 0.62f, 0.3f, 1f);
    private Color HintCol => theme != null ? theme.hintColor : new Color(0.8f, 0.65f, 0.55f, 0.6f);
    private Color Back => theme != null ? theme.hudBarBack : new Color(0.05f, 0.01f, 0.02f, 0.85f);
    private Color Border => theme != null ? theme.hudBarBorder : new Color(0.55f, 0.40f, 0.28f, 0.9f);
    private static readonly Color Locked = new Color(0.32f, 0.29f, 0.30f, 1f);

    private void Awake()
    {
        theme = UITheme.Default;
        DontDestroyOnLoad(gameObject);
        toggleKey = Act("Inventory", "<Keyboard>/tab", "<Keyboard>/i", "<Gamepad>/select");
        closeKey = Act("Close", "<Keyboard>/escape", "<Gamepad>/buttonEast", "<Gamepad>/start");
        prevTab = Act("PrevTab", "<Keyboard>/q", "<Gamepad>/leftShoulder");
        nextTab = Act("NextTab", "<Keyboard>/e", "<Gamepad>/rightShoulder");
        left = Act("Left", "<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
        right = Act("Right", "<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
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
        foreach (var a in new[] { toggleKey, closeKey, prevTab, nextTab, left, right }) a?.Dispose();
        if (instance == this) instance = null;
    }

    // ---------------- Ac / kapat ----------------
    private void Show(Tab t, GameObject returnSelection)
    {
        returnTo = returnSelection;
        if (!open)
        {
            open = true;
            pausedByMe = !PauseMenu.IsPaused;
            if (pausedByMe)
            {
                ModalUI.Open();
                prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
            }
        }
        openFrame = Time.frameCount;
        EnsureEventSystem();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        SetTab(t);
        SetVisible(true);
    }

    private void Hide()
    {
        if (!open) return;
        open = false;
        lastCloseFrame = Time.frameCount + 1;
        SetVisible(false);
        if (pausedByMe)
        {
            Time.timeScale = prevTimeScale;
            ModalUI.Close();
        }
        pausedByMe = false;
        if (returnTo != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(returnTo);
        returnTo = null;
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
        if (!open)
        {
            // oyun icinde Tab / I: sadece karakter olan sahnede ve baska pencere acik degilken
            if (toggleKey.WasPressedThisFrame() && !PauseMenu.BlocksGameplayInput && !CharmUI.IsOpen &&
                FindAnyObjectByType<PlayerMovement>() != null)
                Open(Tab.Charms);
            return;
        }
        if (Time.frameCount == openFrame) return;
        if (closeKey.WasPressedThisFrame() || toggleKey.WasPressedThisFrame()) { Hide(); return; }
        if (prevTab.WasPressedThisFrame()) SetTab((Tab)(((int)tab + 3) % 4));
        if (nextTab.WasPressedThisFrame()) SetTab((Tab)(((int)tab + 1) % 4));
        var cells = tab == Tab.Charms ? charmCells : tab == Tab.Items ? itemCells : null;
        if (cells != null && cells.Count > 0)
        {
            if (left.WasPressedThisFrame()) { selected = (selected - 1 + cells.Count) % cells.Count; Refresh(); }
            if (right.WasPressedThisFrame()) { selected = (selected + 1) % cells.Count; Refresh(); }
        }
    }

    private void SetTab(Tab t)
    {
        tab = t;
        selected = 0;
        for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == (int)t);
        infoBox.gameObject.SetActive(t == Tab.Charms || t == Tab.Items);
        hintText.text = t == Tab.Controls || t == Tab.Character
            ? "Q / E  ·  sekme        Tab / ESC  ·  kapat"
            : "Q / E  ·  sekme        A / D  ·  seç        Tab / ESC  ·  kapat";
        Refresh();
    }

    // ---------------- Icerik ----------------
    private void Refresh()
    {
        for (int i = 0; i < tabLabels.Length; i++)
        {
            bool on = i == (int)tab;
            tabLabels[i].color = on ? Highlight : TextCol;
            tabBacks[i].color = on ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.22f) : new Color(0f, 0f, 0f, 0.3f);
        }
        goldText.text = Inventory.Count(ItemDefinition.Gold).ToString();

        if (tab == Tab.Charms) RefreshCharms();
        else if (tab == Tab.Items) RefreshItems();
        else if (tab == Tab.Character) RefreshCharacter();
    }

    private void RefreshCharms()
    {
        for (int s = 0; s < charmSlots.Count; s++)
        {
            bool unlocked = s < Charms.SlotCount;
            string id = s < Charms.Equipped.Count ? Charms.Equipped[s] : null;
            var def = id != null ? Charms.Get(id) : null;
            var img = charmSlots[s];
            var icon = img.transform.GetChild(0).GetComponent<Image>();
            icon.sprite = def != null ? def.Icon : null;
            icon.enabled = icon.sprite != null;
            img.color = unlocked ? new Color(0f, 0f, 0f, 0.45f) : new Color(0f, 0f, 0f, 0.15f);
            var label = img.transform.GetChild(1).GetComponent<Text>();
            label.text = unlocked ? (def != null ? "" : "BOŞ") : "KİLİTLİ";
        }
        for (int i = 0; i < charmCells.Count; i++)
        {
            var c = charmCells[i];
            var def = (Charms.Def)c.key;
            bool owns = Charms.Owns(def.id);
            c.icon.sprite = def.Icon;
            c.icon.color = owns ? Color.white : new Color(0f, 0f, 0f, 0.85f);
            c.name.text = owns ? def.name : "?";
            c.name.color = i == selected ? Highlight : (owns ? TextCol : Locked);
            c.back.color = i == selected ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.2f) : new Color(0f, 0f, 0f, 0.3f);
            c.mark.enabled = Charms.IsEquipped(def.id);
        }
        var d = (Charms.Def)charmCells[Mathf.Clamp(selected, 0, charmCells.Count - 1)].key;
        bool o = Charms.Owns(d.id);
        infoName.text = o ? d.name : "Bilinmeyen muska";
        infoDesc.text = o ? d.description : "Haritada bir yerde ya da bir satıcıda bulunur.";
        infoStatus.text = !o ? "" : Charms.IsEquipped(d.id) ? "Takılı" : "Takmak için yanan bir ateşin başında C'ye bas";
        infoStatus.color = Charms.IsEquipped(d.id) ? Highlight : HintCol;
    }

    private void RefreshItems()
    {
        for (int i = 0; i < itemCells.Count; i++)
        {
            var c = itemCells[i];
            var s = Inventory.Get(i);
            c.icon.enabled = !s.IsEmpty && s.item.Icon != null;
            if (c.icon.enabled) c.icon.sprite = s.item.Icon;
            c.count.text = s.IsEmpty ? "" : s.count.ToString();
            c.name.text = s.IsEmpty ? "Boş" : s.item.displayName;
            c.name.color = i == selected ? Highlight : (s.IsEmpty ? Locked : TextCol);
            c.back.color = i == selected ? new Color(Highlight.r, Highlight.g, Highlight.b, 0.2f) : new Color(0f, 0f, 0f, 0.3f);
        }
        var sel = Inventory.Get(Mathf.Clamp(selected, 0, Inventory.SlotCount - 1));
        infoName.text = sel.IsEmpty ? "Boş slot" : sel.item.displayName + "  ×" + sel.count;
        infoDesc.text = sel.IsEmpty ? "Düşmanlardan düşen ve satıcıdan alınan eşyalar burada durur." : sel.item.description;
        infoStatus.text = sel.IsEmpty || !sel.item.Usable ? "" : "Oyunda " + (selected + 1) + " tuşuyla kullanılır";
        infoStatus.color = HintCol;
    }

    private void RefreshCharacter()
    {
        var pm = FindAnyObjectByType<PlayerMovement>();
        var h = pm != null ? pm.GetComponent<Health>() : null;
        var st = pm != null ? pm.GetComponent<PlayerStamina>() : null;
        var fl = pm != null ? pm.GetComponent<PlayerFlask>() : null;
        var soul = pm != null ? pm.GetComponent<PlayerSoul>() : null;
        var lines = new List<string>
        {
            "Can                   " + (h != null ? h.Current + " / " + h.Max : "-"),
            "Stamina               " + (st != null ? Mathf.RoundToInt(st.Current) + " / " + Mathf.RoundToInt(st.Max) : "-"),
            "Hasar                 %" + Mathf.RoundToInt(PlayerUpgrades.DamageMultiplier * 100f),
            "İyileştirme kemiği    " + (fl != null ? fl.Charges + " / " + fl.MaxCharges : "-"),
            "Ruh                   " + (PlayerUpgrades.HasSpiritStrike && soul != null ? Mathf.RoundToInt(soul.Current) + " / " + Mathf.RoundToInt(soul.Max) : "kilitli"),
            "Muska slotu           " + Charms.EquippedCount + " / " + Charms.SlotCount,
            "Altın                 " + Inventory.Count(ItemDefinition.Gold),
        };
        if (PlayerUpgrades.LifeSteal > 0) lines.Add("Kan Emme              +" + PlayerUpgrades.LifeSteal + " can / isabet");
        charStats.text = string.Join("\n", lines);

        var skills = new List<string>();
        foreach (var n in SkillTree.Nodes)
            if (SkillTree.IsUnlocked(n)) skills.Add("-  " + n.name + "  (" + SkillTree.BranchName(n.branch) + ")");
        charSkills.text = skills.Count == 0
            ? "Henüz yetenek açılmadı.\nAğlayan Ruh'a altın götür."
            : string.Join("\n", skills);
    }

    // ---------------- Kurulum ----------------
    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 110;   // duraklatma menusunun (100) ustunde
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
        panel.sizeDelta = new Vector2(1280f, 860f);
        var pImg = panel.gameObject.AddComponent<Image>();
        pImg.color = new Color(Back.r, Back.g, Back.b, 0.96f);
        var frame = theme != null ? theme.Get(UITheme.Slot.PausePanel) : null;
        if (frame != null) { pImg.sprite = frame; pImg.type = Image.Type.Sliced; pImg.color = Color.white; }
        else { var ol = panel.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(3f, -3f); }

        // sekmeler
        const float tabW = 250f, tabH = 64f, tabGap = 12f;
        float tw = 4 * tabW + 3 * tabGap;
        for (int i = 0; i < 4; i++)
        {
            var t = NewRect("Sekme_" + TabNames[i], panel);
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 1f);
            t.pivot = new Vector2(0f, 1f);
            t.sizeDelta = new Vector2(tabW, tabH);
            t.anchoredPosition = new Vector2(-tw * 0.5f + i * (tabW + tabGap), -30f);
            tabBacks[i] = t.gameObject.AddComponent<Image>();
            var btn = t.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            int idx = i;
            btn.onClick.AddListener(() => SetTab((Tab)idx));
            tabLabels[i] = NewText("Yazi", t, 30, TextAnchor.MiddleCenter, TextCol, true);
            Stretch(tabLabels[i].rectTransform, 0f);
            tabLabels[i].text = TabNames[i];
        }

        // altin (sag ust)
        var goldRT = NewRect("Altin", panel);
        goldRT.anchorMin = goldRT.anchorMax = goldRT.pivot = new Vector2(1f, 1f);
        goldRT.sizeDelta = new Vector2(200f, 44f);
        goldRT.anchoredPosition = new Vector2(-34f, -112f);
        var gi = NewRect("Ikon", goldRT);
        gi.anchorMin = gi.anchorMax = gi.pivot = new Vector2(1f, 0.5f);
        gi.sizeDelta = new Vector2(38f, 38f);
        var gImg = gi.gameObject.AddComponent<Image>();
        gImg.sprite = ItemDefinition.Gold.Icon; gImg.preserveAspect = true; gImg.raycastTarget = false;
        goldText = NewText("Miktar", goldRT, 32, TextAnchor.MiddleRight, Highlight);
        Stretch(goldText.rectTransform, 0f);
        goldText.rectTransform.offsetMax = new Vector2(-46f, 0f);

        for (int i = 0; i < 4; i++)
        {
            pages[i] = NewRect("Sayfa_" + TabNames[i], panel);
            pages[i].anchorMin = new Vector2(0f, 0f); pages[i].anchorMax = new Vector2(1f, 1f);
            pages[i].offsetMin = new Vector2(40f, 90f); pages[i].offsetMax = new Vector2(-40f, -170f);
        }

        BuildCharmsPage(pages[0]);
        BuildItemsPage(pages[1]);
        BuildCharacterPage(pages[2]);
        BuildControlsPage(pages[3]);

        // ortak bilgi kutusu (muska / esya)
        infoBox = NewRect("Bilgi", panel);
        infoBox.anchorMin = new Vector2(0f, 0f); infoBox.anchorMax = new Vector2(1f, 0f); infoBox.pivot = new Vector2(0.5f, 0f);
        infoBox.offsetMin = new Vector2(40f, 90f); infoBox.offsetMax = new Vector2(-40f, 220f);
        infoBox.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.3f);
        infoName = NewText("Ad", infoBox, 30, TextAnchor.UpperLeft, Highlight, true);
        Stretch(infoName.rectTransform, 0f); infoName.rectTransform.offsetMin = new Vector2(20f, 0f); infoName.rectTransform.offsetMax = new Vector2(-20f, -10f);
        infoDesc = NewText("Aciklama", infoBox, 26, TextAnchor.MiddleLeft, TextCol);
        Stretch(infoDesc.rectTransform, 0f); infoDesc.rectTransform.offsetMin = new Vector2(20f, 0f); infoDesc.rectTransform.offsetMax = new Vector2(-20f, 0f);
        infoDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        infoStatus = NewText("Durum", infoBox, 24, TextAnchor.LowerLeft, HintCol);
        Stretch(infoStatus.rectTransform, 0f); infoStatus.rectTransform.offsetMin = new Vector2(20f, 10f); infoStatus.rectTransform.offsetMax = new Vector2(-20f, 0f);

        hintText = NewText("Ipucu", panel, 22, TextAnchor.MiddleCenter, HintCol);
        hintText.rectTransform.anchorMin = new Vector2(0f, 0f); hintText.rectTransform.anchorMax = new Vector2(1f, 0f);
        hintText.rectTransform.pivot = new Vector2(0.5f, 0f);
        hintText.rectTransform.offsetMin = new Vector2(20f, 26f); hintText.rectTransform.offsetMax = new Vector2(-20f, 60f);
    }

    private void BuildCharmsPage(RectTransform page)
    {
        var lbl = NewText("SlotBaslik", page, 24, TextAnchor.UpperLeft, HintCol);
        TopBand(lbl.rectTransform, 0f, 30f);
        lbl.text = "TAKILI";
        const float slot = 96f, sg = 24f;
        for (int s = 0; s < Charms.MaxSlots; s++)
        {
            var rt = NewRect("Slot" + (s + 1), page);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(slot, slot);
            rt.anchoredPosition = new Vector2(s * (slot + sg), -36f);
            var img = rt.gameObject.AddComponent<Image>();
            var ol = rt.gameObject.AddComponent<Outline>(); ol.effectColor = Border; ol.effectDistance = new Vector2(2f, -2f);
            var ic = NewRect("Ikon", rt); Stretch(ic, 12f);
            var icon = ic.gameObject.AddComponent<Image>(); icon.preserveAspect = true; icon.raycastTarget = false;
            var t = NewText("Yazi", rt, 20, TextAnchor.MiddleCenter, HintCol); Stretch(t.rectTransform, 0f);
            charmSlots.Add(img);
        }
        var lbl2 = NewText("TumBaslik", page, 24, TextAnchor.UpperLeft, HintCol);
        TopBand(lbl2.rectTransform, 150f, 30f);
        lbl2.text = "BULDUKLARIN";
        for (int i = 0; i < Charms.All.Length; i++)
            charmCells.Add(MakeCell(page, i, new Vector2(i * 228f, -186f), new Vector2(212f, 190f), Charms.All[i], true));
    }

    private void BuildItemsPage(RectTransform page)
    {
        var lbl = NewText("Baslik", page, 24, TextAnchor.UpperLeft, HintCol);
        TopBand(lbl.rectTransform, 0f, 30f);
        lbl.text = "ÇANTA  (oyunda 1-4 tuşlarıyla kullanılır)";
        for (int i = 0; i < Inventory.SlotCount; i++)
            itemCells.Add(MakeCell(page, i, new Vector2(i * 290f, -40f), new Vector2(270f, 250f), i, false));
    }

    private Cell MakeCell(RectTransform page, int index, Vector2 pos, Vector2 size, object key, bool withMark)
    {
        var c = new Cell { key = key };
        var rt = NewRect("Hucre" + index, page);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        c.back = rt.gameObject.AddComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => { selected = index; Refresh(); });
        var trig = rt.gameObject.AddComponent<EventTrigger>();
        var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enter.callback.AddListener(_ => { if (selected != index) { selected = index; Refresh(); } });
        trig.triggers.Add(enter);

        var ic = NewRect("Ikon", rt);
        ic.anchorMin = ic.anchorMax = ic.pivot = new Vector2(0.5f, 1f);
        ic.sizeDelta = new Vector2(size.x * 0.6f, size.y * 0.52f);
        ic.anchoredPosition = new Vector2(0f, -14f);
        c.icon = ic.gameObject.AddComponent<Image>(); c.icon.preserveAspect = true; c.icon.raycastTarget = false;

        c.name = NewText("Ad", rt, 22, TextAnchor.LowerCenter, TextCol);
        c.name.rectTransform.anchorMin = new Vector2(0f, 0f); c.name.rectTransform.anchorMax = new Vector2(1f, 0f);
        c.name.rectTransform.pivot = new Vector2(0.5f, 0f);
        c.name.rectTransform.offsetMin = new Vector2(6f, 12f); c.name.rectTransform.offsetMax = new Vector2(-6f, 62f);
        c.name.horizontalOverflow = HorizontalWrapMode.Wrap;

        c.count = NewText("Adet", rt, 30, TextAnchor.UpperRight, Highlight);
        Stretch(c.count.rectTransform, 10f);

        var mk = NewRect("Takili", rt);
        mk.anchorMin = mk.anchorMax = mk.pivot = new Vector2(1f, 1f);
        mk.sizeDelta = new Vector2(24f, 24f);
        mk.anchoredPosition = new Vector2(-8f, -8f);
        c.mark = mk.gameObject.AddComponent<Image>();
        c.mark.sprite = PlaceholderIcons.Circle(); c.mark.color = Highlight; c.mark.raycastTarget = false;
        c.mark.enabled = false;
        if (!withMark) mk.gameObject.SetActive(false);
        return c;
    }

    private void BuildCharacterPage(RectTransform page)
    {
        var a = NewText("DegerBaslik", page, 24, TextAnchor.UpperLeft, HintCol);
        a.rectTransform.anchorMin = new Vector2(0f, 1f); a.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        a.rectTransform.pivot = new Vector2(0f, 1f); a.rectTransform.sizeDelta = new Vector2(0f, 30f);
        a.text = "DEĞERLER";
        charStats = NewText("Degerler", page, 28, TextAnchor.UpperLeft, TextCol);
        charStats.rectTransform.anchorMin = new Vector2(0f, 0f); charStats.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        charStats.rectTransform.offsetMin = new Vector2(0f, 0f); charStats.rectTransform.offsetMax = new Vector2(-20f, -44f);
        charStats.lineSpacing = 1.25f;

        var b = NewText("YetenekBaslik", page, 24, TextAnchor.UpperLeft, HintCol);
        b.rectTransform.anchorMin = new Vector2(0.5f, 1f); b.rectTransform.anchorMax = new Vector2(1f, 1f);
        b.rectTransform.pivot = new Vector2(0f, 1f); b.rectTransform.sizeDelta = new Vector2(0f, 30f);
        b.text = "AÇIK YETENEKLER";
        charSkills = NewText("Yetenekler", page, 26, TextAnchor.UpperLeft, TextCol);
        charSkills.rectTransform.anchorMin = new Vector2(0.5f, 0f); charSkills.rectTransform.anchorMax = new Vector2(1f, 1f);
        charSkills.rectTransform.offsetMin = new Vector2(0f, 0f); charSkills.rectTransform.offsetMax = new Vector2(0f, -44f);
        charSkills.lineSpacing = 1.2f;
    }

    private void BuildControlsPage(RectTransform page)
    {
        string[,] rows =
        {
            { "Hareket", "A / D  ya da  sol / sağ ok", "Sol çubuk" },
            { "Zıplama", "Space  ya da  yukarı ok", "A" },
            { "Dash (yönle ileri, yönsüz geri adım)", "Shift", "B" },
            { "Koşu", "Shift basılı tut", "B basılı tut" },
            { "Saldırı (tekrar bas: 2'li kombo)", "Sol tık  ya da  J", "X" },
            { "Ruh Vuruşu *  (50 ruh)", "Sol tık basılı tut, bırak", "X basılı tut, bırak" },
            { "Yere Çakılma *", "Havada Shift, sonra S", "Havada B, sonra çubuk aşağı" },
            { "Kemik kır (iyileş)", "R", "LB" },
            { "Eşya kullan", "1  2  3  4", "Yön tuşları" },
            { "Etkileşim (ateş, NPC)", "E", "Y" },
            { "Muskalar (yanan ateşin başında)", "C", "RB" },
            { "Envanter", "Tab  ya da  I", "Select" },
            { "Duraklat", "ESC", "Start" },
        };
        int n = rows.GetLength(0);
        const float rowH = 38f;
        var head = new[] { "EYLEM", "KLAVYE / FARE", "GAMEPAD" };
        float[] colX = { 0f, 0.46f, 0.76f };
        for (int c = 0; c < 3; c++)
        {
            var h = NewText("Baslik" + c, page, 24, TextAnchor.UpperLeft, HintCol);
            h.rectTransform.anchorMin = new Vector2(colX[c], 1f); h.rectTransform.anchorMax = new Vector2(c < 2 ? colX[c + 1] : 1f, 1f);
            h.rectTransform.pivot = new Vector2(0f, 1f); h.rectTransform.sizeDelta = new Vector2(0f, 30f);
            h.text = head[c];
        }
        for (int r = 0; r < n; r++)
        {
            if (r % 2 == 0)
            {
                var band = NewRect("Serit" + r, page);
                band.anchorMin = new Vector2(0f, 1f); band.anchorMax = new Vector2(1f, 1f); band.pivot = new Vector2(0.5f, 1f);
                band.sizeDelta = new Vector2(0f, rowH);
                band.anchoredPosition = new Vector2(0f, -36f - r * rowH);
                var bi = band.gameObject.AddComponent<Image>(); bi.color = new Color(0f, 0f, 0f, 0.22f); bi.raycastTarget = false;
            }
            for (int c = 0; c < 3; c++)
            {
                var t = NewText("H" + r + "_" + c, page, 25, TextAnchor.MiddleLeft, c == 0 ? TextCol : Highlight);
                t.rectTransform.anchorMin = new Vector2(colX[c], 1f); t.rectTransform.anchorMax = new Vector2(c < 2 ? colX[c + 1] : 1f, 1f);
                t.rectTransform.pivot = new Vector2(0f, 1f);
                t.rectTransform.sizeDelta = new Vector2(-16f, rowH);
                t.rectTransform.anchoredPosition = new Vector2(10f, -36f - r * rowH);
                t.text = rows[r, c];
            }
        }
        var note = NewText("Not", page, 22, TextAnchor.UpperLeft, HintCol);
        note.rectTransform.anchorMin = new Vector2(0f, 1f); note.rectTransform.anchorMax = new Vector2(1f, 1f);
        note.rectTransform.pivot = new Vector2(0f, 1f); note.rectTransform.sizeDelta = new Vector2(0f, 30f);
        note.rectTransform.anchoredPosition = new Vector2(10f, -44f - n * rowH);
        note.text = "*  Ağlayan Ruh'un yetenek ağacından açılır.   Kenara zıplayınca karakter kendiliğinden tutunur.";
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

    private static void TopBand(RectTransform rt, float y, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(0f, -(y + h)); rt.offsetMax = new Vector2(0f, -y);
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
