using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kemik muskalari: sinirli slota takilan pasif etkiler (Hollow Knight charm'lari gibi).
///  - Muskalar haritada bulunur (CharmPickup) ya da saticidan alinir (ItemDefinition: charm_*). 4'luk esya barina girmez.
///  - Sadece YAKILMIS bir kontrol noktasinin yaninda (C / gamepad RB) acilan panelde takilir / cikarilir. Envanterde (Tab) gorulur.
///  - Baslangicta 2 slot; saticidaki Kemik Zinciri +1 slot verir.
///  - Olunce kaybolmaz; ana menuden "BASLA" denince sifirlanir.
/// Yeni muska eklemek: asagidaki listeye bir satir + etkisini okuyan yere bir kontrol (Charms.IsEquipped).
/// Ikon: Resources/Charms/&lt;id&gt; adinda sprite varsa o kullanilir, yoksa koddan cizilen gecici piksel ikon.
/// </summary>
public static class Charms
{
    public sealed class Def
    {
        public string id, name, description;
        public string iconKey;
        private Sprite icon;
        public Sprite Icon
        {
            get
            {
                if (icon == null) icon = Resources.Load<Sprite>("Charms/" + id);
                if (icon == null) icon = CharmIcons.Get(iconKey);
                return icon;
            }
        }
    }

    public const string SoulSkull = "ruh_emici_kafatasi";
    public const string CrackedRib = "catlak_kaburga";
    public const string GreedyTooth = "acgozlu_dis";
    public const string ShadowVertebra = "golge_omur";
    public const string GlassBone = "cam_kemik";

    // ---------------- Muskalar ----------------
    public static readonly Def[] All =
    {
        new Def { id = SoulSkull, iconKey = "skull", name = "Ruh Emici Kafatası", description = "Ruh barı %50 daha hızlı dolar." },
        new Def { id = CrackedRib, iconKey = "rib", name = "Çatlak Kaburga", description = "Kemiği %40 daha hızlı kırarsın (iyileşme daha çabuk gelir)." },
        new Def { id = GreedyTooth, iconKey = "tooth", name = "Açgözlü Diş", description = "Düşmanlar +2 altın düşürür." },
        new Def { id = ShadowVertebra, iconKey = "vertebra", name = "Gölge Omur", description = "Dash attıktan sonra 1,5 sn boyunca hasarın +%25." },
        new Def { id = GlassBone, iconKey = "glass", name = "Cam Kemik", description = "Hasarın +%40, ama aldığın hasar 2 katı." },
    };

    public const int BaseSlots = 2;
    public const int MaxSlots = 3;

    // ---------------- Durum (sahne yuklense de korunur) ----------------
    private static readonly HashSet<string> owned = new HashSet<string>();
    private static readonly List<string> equipped = new List<string>();
    private static int extraSlots;
    private static float lastDashEnd = -100f;

    /// <summary>Sahip olunan / takili muskalar ya da slot sayisi degisince.</summary>
    public static event Action Changed;
    /// <summary>Yeni muska bulununca (bildirim icin).</summary>
    public static event Action<Def> Acquired;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        owned.Clear(); equipped.Clear(); extraSlots = 0; lastDashEnd = -100f;
        Changed = null; Acquired = null;
    }

    public static Def Get(string id)
    {
        foreach (var d in All) if (d.id == id) return d;
        return null;
    }

    public static int SlotCount => Mathf.Min(MaxSlots, BaseSlots + extraSlots);
    public static int OwnedCount => owned.Count;
    public static int EquippedCount => equipped.Count;
    public static bool Owns(string id) => owned.Contains(id);
    public static bool IsEquipped(string id) => equipped.Contains(id);
    public static IReadOnlyList<string> Equipped => equipped;

    /// <summary>Yeni muska ekler. Zaten varsa false.</summary>
    public static bool Acquire(string id)
    {
        var d = Get(id);
        if (d == null || !owned.Add(id)) return false;
        Changed?.Invoke();
        Acquired?.Invoke(d);
        return true;
    }

    /// <summary>Kemik Zinciri: +1 slot. Zaten en fazlaysa false.</summary>
    public static bool AddSlot()
    {
        if (SlotCount >= MaxSlots) return false;
        extraSlots++;
        Changed?.Invoke();
        return true;
    }

    /// <summary>Tak / cikar. Slot doluysa takmaz ve false doner.</summary>
    public static bool Toggle(string id)
    {
        if (!owned.Contains(id)) return false;
        if (equipped.Remove(id)) { Changed?.Invoke(); return true; }
        if (equipped.Count >= SlotCount) return false;
        equipped.Add(id);
        Changed?.Invoke();
        return true;
    }

    public static void Clear()
    {
        owned.Clear(); equipped.Clear(); extraSlots = 0;
        Changed?.Invoke();
    }

    // ---------------- Etkiler (ilgili scriptler buradan okur) ----------------
    /// <summary>Ruh kazanc carpani (Ruh Emici Kafatasi).</summary>
    public static float SoulGainMultiplier => IsEquipped(SoulSkull) ? 1.5f : 1f;
    /// <summary>Kemik kirma hiz carpani (Catlak Kaburga).</summary>
    public static float BoneBreakSpeed => IsEquipped(CrackedRib) ? 1f / 0.6f : 1f;
    /// <summary>Dusman basina fazladan altin (Acgozlu Dis).</summary>
    public static int ExtraGold => IsEquipped(GreedyTooth) ? 2 : 0;
    /// <summary>Verilen hasar carpani (Cam Kemik, Golge Omur).</summary>
    public static float DamageMultiplier =>
        (IsEquipped(GlassBone) ? 1.4f : 1f) *
        (IsEquipped(ShadowVertebra) && Time.time - lastDashEnd <= 1.5f ? 1.25f : 1f);
    /// <summary>Oyuncunun aldigi hasar carpani (Cam Kemik).</summary>
    public static float IncomingDamageMultiplier => IsEquipped(GlassBone) ? 2f : 1f;
    /// <summary>Golge Omur'un hasar artisi su an aktif mi (HUD / efekt icin).</summary>
    public static bool ShadowActive => IsEquipped(ShadowVertebra) && Time.time - lastDashEnd <= 1.5f;

    /// <summary>CharmEffects cagirir: dash bitti.</summary>
    public static void NotifyDashEnded() => lastDashEnd = Time.time;
}

/// <summary>Karakterde muska etkilerini canli tutar (dash bitisi, alinan hasar carpani). Kendiliginden eklenir.</summary>
[DisallowMultipleComponent]
public class CharmEffects : MonoBehaviour
{
    private PlayerMovement movement;
    private Health health;
    private SpriteRenderer sr;
    private bool wasDashing;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        health = GetComponent<Health>();
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (movement == null) return;
        bool dashing = movement.IsDashing;
        if (wasDashing && !dashing) Charms.NotifyDashEnded();
        wasDashing = dashing;
        if (health != null) health.IncomingDamageMultiplier = Charms.IncomingDamageMultiplier;
    }
}

/// <summary>Tasarimci gorseli gelene kadar muskalarin piksel ikonlari (14x12).</summary>
public static class CharmIcons
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    private static readonly Dictionary<char, Color32> pal = new Dictionary<char, Color32>
    {
        { 'o', new Color32(20, 12, 16, 255) }, { 'w', new Color32(236, 228, 206, 255) }, { 'W', new Color32(190, 180, 156, 255) },
        { 'c', new Color32(110, 235, 255, 255) }, { 'C', new Color32(40, 150, 190, 255) }, { 'g', new Color32(240, 190, 60, 255) },
        { 'G', new Color32(170, 120, 30, 255) }, { 'p', new Color32(150, 90, 200, 255) }, { 'P', new Color32(90, 50, 130, 255) },
        { 'b', new Color32(170, 220, 255, 220) }, { 'B', new Color32(110, 160, 220, 230) }, { 's', new Color32(150, 150, 160, 255) },
        { 'S', new Color32(90, 90, 100, 255) }, { 'r', new Color32(200, 40, 40, 255) }, { 'k', new Color32(10, 8, 10, 255) },
    };

    private static readonly Dictionary<string, string[]> maps = new Dictionary<string, string[]>
    {
        { "skull", new[] {
            "....oooooo....",
            "...owwwwwwo...",
            "..owwwwwwwwo..",
            ".owwwwwwwwwwo.",
            ".owkkwwwwkkwo.",
            ".owkcwwwwckwo.",
            ".owkkwwwwkkwo.",
            ".owwwwkkwwwwo.",
            "..owwwkkwwwo..",
            "...owWwwWwo...",
            "...owkwkwko...",
            "....oooooo....",
        } },
        { "rib", new[] {
            ".oo........oo.",
            "owwo......owwo",
            "owWwo....owWwo",
            ".owWwooooowWwo",
            "..owwwwwwwwwo.",
            ".owWwooooowWwo",
            "owWwo.kk.owWwo",
            "owwo..k...owwo",
            "owWwoooooowWwo",
            ".owwwwwwwwwwo.",
            "..oooooooooo..",
            "..............",
        } },
        { "tooth", new[] {
            "..oooooooooo..",
            ".oggggggggggo.",
            "ogggwgggggggGo",
            "oggwggggggggGo",
            "ogggggggggggGo",
            ".oggggggggGGo.",
            ".oggGo..oggGo.",
            ".oggGo..oggGo.",
            "..ogGo..ogGo..",
            "..ogo....ogo..",
            "...o......o...",
            "..............",
        } },
        { "vertebra", new[] {
            ".....oooo.....",
            "....oppppo....",
            ".oooopPPpoooo.",
            "oppppppppppppo",
            "opPPppppppPPpo",
            ".oooopppPoooo.",
            "....opppPo....",
            ".oooopppPoooo.",
            "oppppppppppppo",
            "opPPppppppPPpo",
            ".oooooooooooo.",
            "..............",
        } },
        { "glass", new[] {
            ".oo........oo.",
            "obbo......obbo",
            "obwbo....obBbo",
            ".obbboooobbBo.",
            "..obwbbbbbbo..",
            "...obbbbbbo...",
            "..obbbbbbBbo..",
            ".obbboooobbBo.",
            "obbbo....obBbo",
            "obbo......obbo",
            ".oo........oo.",
            "..............",
        } },
        { "chain", new[] {
            "..oooo........",
            ".osssso.......",
            "osSooSso......",
            "osooooso.oooo.",
            "osSooSsooossso",
            ".ossssoSsSooso",
            "..oooooSooooso",
            ".......osSooso",
            "......oossssSo",
            ".......oooooo.",
            "..............",
            "..............",
        } },
    };

    public static Sprite Get(string key)
    {
        if (key == null) return null;
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        if (!maps.TryGetValue(key, out var m)) return null;
        s = PlaceholderIcons.FromMap("charm_" + key, m, pal, 12f);
        cache[key] = s;
        return s;
    }
}
