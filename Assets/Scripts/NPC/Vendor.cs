using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Satici NPC. Yanina gelip E (gamepad: Y) ile ekranin altinda konusma kutusu (DialogueUI) acilir:
///   "Naber?"            -> satici sohbet sozlerinden birini soyler (sirayla)
///   "Elinde neler var?" -> alisveris penceresi (ShopUI) acilir
/// ESC ile konusmadan ayrilinir.
/// Gorunum / ipucu / etkilesim: NpcBase (Appearance alanina tasarimci gorselini surukle).
/// Satilanlar: Stock listesi (esya id, fiyat, stok; stok -1 = sinirsiz). Bos birakirsan varsayilan liste gelir.
/// Stok olunce sifirlanmaz; ana menuden "BASLA" denince dolar.
/// </summary>
public class Vendor : NpcBase
{
    [Serializable]
    public class StockEntry
    {
        [Tooltip("ItemDefinition'daki esya kimligi: flask_shard, bone_chain, charm_ruh_emici_kafatasi, charm_golge_omur, charm_catlak_kaburga, charm_acgozlu_dis, charm_cam_kemik, health_potion ...")]
        public string itemId = "health_potion";
        [Min(0)] public int price = 3;
        [Tooltip("-1 = sinirsiz")]
        public int stock = -1;
    }

    [Header("Satilanlar")]
    [SerializeField] private List<StockEntry> stockList = new List<StockEntry>();

    [Header("Konusma")]
    [SerializeField] private string smallTalkOption = "Naber?";
    [SerializeField] private string shopOption = "Elinde neler var?";
    [Tooltip("\"Naber?\" denince sirayla soylenir")]
    [TextArea] [SerializeField] private List<string> smallTalkLines = new List<string>
    {
        "Naber mi? Cehennemde ticaret hiç durmaz, ölümlü.",
        "Kemiklerin sağlam görünüyor... şimdilik.",
        "Fena değil. Ruhlar ucuz, altın pahalı. Sende ikisinden de var mı?",
        "Bu ateşlerin arasında yüz yıldır mal satıyorum. Sen kaçıncı müşterisin, bilmiyorum bile.",
    };

    private int smallTalkIndex;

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
            new StockEntry { itemId = ItemDefinition.CharmPrefix + Charms.SoulSkull, price = 12, stock = 1 },
            new StockEntry { itemId = ItemDefinition.CharmPrefix + Charms.ShadowVertebra, price = 15, stock = 1 },
            new StockEntry { itemId = "flask_shard", price = 10, stock = 2 },
            new StockEntry { itemId = "bone_chain", price = 25, stock = 1 },
        };
    }

    protected override void Awake()
    {
        id = $"{gameObject.scene.name}:{transform.position.x:F1},{transform.position.y:F1}";
        // Eski (iksirli) stok listesi kayitli sahnelerde: muskasiz listeyi yeni varsayilanla degistir
        if (stockList == null || stockList.Count == 0 || !stockList.Exists(e => e != null && e.itemId != null &&
                (e.itemId.StartsWith(ItemDefinition.CharmPrefix) || e.itemId == "bone_chain")))
            FillDefaultStock();
        base.Awake();
    }

    protected override void OnInteract()
    {
        DialogueUI.Open(this, DisplayName, Greeting, Options, OnChoose);
    }

    private string[] Options => new[] { smallTalkOption, shopOption };

    private void OnChoose(int choice)
    {
        if (choice == 0)
        {
            string line = smallTalkLines != null && smallTalkLines.Count > 0
                ? smallTalkLines[smallTalkIndex++ % smallTalkLines.Count]
                : Greeting;
            DialogueUI.Say(line, Options);
        }
        else
        {
            DialogueUI.Close();
            ShopUI.Open(this);
        }
    }

    protected override bool IsWindowOpen => ShopUI.IsOpenFor(this) || DialogueUI.IsOpenFor(this);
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
