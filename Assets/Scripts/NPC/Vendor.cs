using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Satici NPC. Yanina gelip E (gamepad: Y) ile alisveris penceresini (ShopUI) acar.
/// Gorunum: "Appearance" bossa koddan cizilen gecici satici gorunur. Tasarimci gorseli gelince
/// sprite'i Appearance alanina surukle (ayak noktasi altta olsun). Animasyon gelirse Visual objesine Animator eklenebilir.
/// Satilanlar: Stock listesi (esya id, fiyat, stok; stok -1 = sinirsiz). Bos birakirsan varsayilan liste gelir.
/// Stok olunce sifirlanmaz; ana menuden "BASLA" denince dolar.
/// Kurulum: Tools > FarToHell > Test Sahnesi Kur (sahneye bir satici koyar). Baska sahneye: bos objeye bu component'i ekle.
/// </summary>
public class Vendor : MonoBehaviour
{
    [Serializable]
    public class StockEntry
    {
        [Tooltip("ItemDefinition'daki esya kimligi: health_potion, stamina_potion, flask_shard ...")]
        public string itemId = "health_potion";
        [Min(0)] public int price = 3;
        [Tooltip("-1 = sinirsiz")]
        public int stock = -1;
    }

    [Header("Satici")]
    [SerializeField] private string displayName = "Gezgin Satıcı";
    [TextArea] [SerializeField] private string greeting = "Altının varsa malım var, ölümlü.";
    [SerializeField] private List<StockEntry> stockList = new List<StockEntry>();

    [Header("Gorunum")]
    [Tooltip("Bos = gecici piksel satici. Tasarimci gorseli gelince buraya surukle.")]
    [SerializeField] private Sprite appearance;
    [Tooltip("Gecici gorunumun boyu (dunya birimi, olcek 1 iken)")]
    [SerializeField, Min(0.5f)] private float placeholderHeight = 4.2f;
    [SerializeField] private bool faceThePlayer = true;

    [Header("Etkilesim")]
    [SerializeField, Min(0.5f)] private float interactRadius = 3f;
    [SerializeField] private InputAction interactAction = new InputAction("Interact", InputActionType.Button);
    [SerializeField] private string promptText = "E  ·  Alışveriş";

    // ---- stoklar (sahne yeniden yuklense de korunur) ----
    private static readonly Dictionary<string, int> soldCounts = new Dictionary<string, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => soldCounts.Clear();

    /// <summary>Yeni oyun: tum saticilarin stoklari dolar.</summary>
    public static void ClearProgress() => soldCounts.Clear();

    private string id;
    private SpriteRenderer visual;
    private Transform player;
    private GameObject prompt;
    private Vector3 visualBase;

    public string DisplayName => displayName;
    public string Greeting => greeting;
    public IReadOnlyList<StockEntry> Stock => stockList;

    private void Reset() => FillDefaultStock();

    private void FillDefaultStock()
    {
        stockList = new List<StockEntry>
        {
            new StockEntry { itemId = "health_potion", price = 3, stock = -1 },
            new StockEntry { itemId = "stamina_potion", price = 2, stock = -1 },
            new StockEntry { itemId = "flask_shard", price = 10, stock = 2 },
        };
    }

    private float K => Mathf.Abs(transform.lossyScale.y);

    private void Awake()
    {
        id = $"{gameObject.scene.name}:{transform.position.x:F1},{transform.position.y:F1}";
        if (stockList == null || stockList.Count == 0) FillDefaultStock();

        if (interactAction == null) interactAction = new InputAction("Interact", InputActionType.Button);
        if (interactAction.bindings.Count == 0)
        {
            interactAction.AddBinding("<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonNorth");
        }
        BuildVisual();
        BuildPrompt();
    }

    private void OnEnable() => interactAction.Enable();
    private void OnDisable() => interactAction.Disable();

    private void BuildVisual()
    {
        var t = transform.Find("Visual");
        if (t == null)
        {
            t = new GameObject("Visual").transform;
            t.SetParent(transform, false);
        }
        visual = t.GetComponent<SpriteRenderer>();
        if (visual == null) visual = t.gameObject.AddComponent<SpriteRenderer>();
        if (appearance != null) visual.sprite = appearance;
        else if (visual.sprite == null)
        {
            // 26 piksel yuksekligindeki gecici gorunum placeholderHeight boyunda olsun
            visual.sprite = PlaceholderIcons.Vendor(26f / Mathf.Max(0.5f, placeholderHeight));
        }
        visualBase = t.localPosition;
    }

    private void BuildPrompt()
    {
        var canvasGo = new GameObject("Prompt", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;
        var rt = (RectTransform)canvasGo.transform;
        rt.sizeDelta = new Vector2(1000f, 140f);
        rt.localScale = Vector3.one * 0.01f;   // 100 piksel = 1 birim (olcekle birlikte buyur)
        float top = visual != null && visual.sprite != null ? visual.sprite.bounds.max.y : placeholderHeight;
        rt.localPosition = new Vector3(0f, top + 0.9f, 0f);

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(rt, false);
        var trt = (RectTransform)textGo.transform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
        var text = textGo.AddComponent<Text>();
        var theme = UITheme.Default;
        text.font = theme != null && theme.buttonFont != null ? theme.buttonFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 80;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = theme != null ? theme.buttonSelected : Color.white;
        text.text = promptText;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = textGo.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.9f);
        sh.effectDistance = new Vector2(3f, -3f);
        prompt = canvasGo;
        prompt.SetActive(false);
    }

    private void Update()
    {
        if (player == null)
        {
            var pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) player = pm.transform;
        }

        // hafif nefes alma (animasyon yokken gecici hareket)
        if (visual != null && visual.GetComponent<Animator>() == null)
            visual.transform.localPosition = visualBase + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * 0.04f);

        bool near = player != null && Vector2.Distance(player.position, transform.position) <= interactRadius * K;
        bool shopOpen = ShopUI.IsOpenFor(this);
        if (prompt != null) prompt.SetActive(near && !shopOpen);

        if (near && faceThePlayer && visual != null)
        {
            // gorseller sola bakacak sekilde cizildi: oyuncu sagdaysa cevir
            bool playerRight = player.position.x > transform.position.x;
            visual.flipX = playerRight;
        }

        if (!near || shopOpen || PauseMenu.BlocksGameplayInput) return;
        var pmv = player.GetComponent<PlayerMovement>();
        if (pmv != null && (pmv.IsDead || pmv.ControlsLocked)) return;
        if (interactAction.WasPressedThisFrame()) ShopUI.Open(this);
    }

    // ---------------- Stok ----------------

    private string Key(int index) => id + "#" + index;

    /// <summary>Kalan stok (-1 = sinirsiz).</summary>
    public int Remaining(int index)
    {
        if (index < 0 || index >= stockList.Count) return 0;
        var e = stockList[index];
        if (e.stock < 0) return -1;
        soldCounts.TryGetValue(Key(index), out int sold);
        return Mathf.Max(0, e.stock - sold);
    }

    public void MarkSold(int index)
    {
        if (index < 0 || index >= stockList.Count || stockList[index].stock < 0) return;
        soldCounts.TryGetValue(Key(index), out int sold);
        soldCounts[Key(index)] = sold + 1;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, interactRadius * Mathf.Abs(transform.lossyScale.y));
    }
}
