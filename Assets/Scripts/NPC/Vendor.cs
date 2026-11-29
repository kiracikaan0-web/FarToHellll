using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Satici NPC. Yanina gelip E (gamepad: Y) ile alisveris penceresini (ShopUI) acar.
/// Gorunum / ipucu / etkilesim: NpcBase (Appearance alanina tasarimci gorselini surukle).
/// Satilanlar: Stock listesi (esya id, fiyat, stok; stok -1 = sinirsiz). Bos birakirsan varsayilan liste gelir.
/// Stok olunce sifirlanmaz; ana menuden "BASLA" denince dolar.
/// </summary>
public class Vendor : NpcBase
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

    [Header("Satilanlar")]
    [SerializeField] private List<StockEntry> stockList = new List<StockEntry>();

    // ---- stoklar (sahne yeniden yuklense de korunur) ----
    private static readonly Dictionary<string, int> soldCounts = new Dictionary<string, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => soldCounts.Clear();

    /// <summary>Yeni oyun: tum saticilarin stoklari dolar.</summary>
    public static void ClearProgress() => soldCounts.Clear();

    private string id;
    public IReadOnlyList<StockEntry> Stock => stockList;

    private void Reset()
    {
        displayName = "Gezgin Satıcı";
        greeting = "Altının varsa malım var, ölümlü.";
        promptText = "E  ·  Alışveriş";
        FillDefaultStock();
    }

    private void FillDefaultStock()
    {
        stockList = new List<StockEntry>
        {
            new StockEntry { itemId = "health_potion", price = 3, stock = -1 },
            new StockEntry { itemId = "stamina_potion", price = 2, stock = -1 },
            new StockEntry { itemId = "flask_shard", price = 10, stock = 2 },
        };
    }

    protected override void Awake()
    {
        id = $"{gameObject.scene.name}:{transform.position.x:F1},{transform.position.y:F1}";
        if (stockList == null || stockList.Count == 0) FillDefaultStock();
        base.Awake();
    }

    protected override void OnInteract() => ShopUI.Open(this);
    protected override bool IsWindowOpen => ShopUI.IsOpenFor(this);
    protected override Sprite PlaceholderSprite(float ppu) => PlaceholderIcons.Vendor(ppu);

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
}
