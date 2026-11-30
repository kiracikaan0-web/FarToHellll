using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bir esya kullanilirken/alinirken eline gecen oyuncu bilgileri.</summary>
public struct ItemUseContext
{
    public PlayerMovement player;
    public Health health;
    public PlayerStamina stamina;
    public PlayerFlask flask;

    public static ItemUseContext From(PlayerMovement p) => p == null ? default : new ItemUseContext
    {
        player = p,
        health = p.GetComponent<Health>(),
        stamina = p.GetComponent<PlayerStamina>(),
        flask = p.GetComponent<PlayerFlask>(),
    };
}

/// <summary>
/// Oyundaki bir esya turu. Yeni esya eklemek icin asagidaki "Esya listesi"ne bir satir ekle.
///  - use: 1-4 tuslariyla kullanilinca ne olur (null = kullanilamaz, ornek: Altin). true donerse esya 1 azalir.
///    Iksirler her kullanimda azalir (can/stamina dolu olsa bile), sadece karakter olu ya da bulunamadiysa harcanmaz.
///  - instant: satin alininca cantaya girmez, hemen uygulanir (kalici yukseltmeler).
/// Ikon: Resources/Items/&lt;id&gt; adinda bir sprite varsa o kullanilir (tasarimci gorseli),
/// yoksa koddan cizilen gecici piksel ikon kullanilir.
/// </summary>
public sealed class ItemDefinition
{
    public readonly string id;
    public readonly string displayName;
    public readonly string description;
    public readonly int maxStack;
    public readonly bool instant;
    private readonly Func<ItemUseContext, bool> use;
    private readonly Func<Sprite> placeholderIcon;
    private Sprite icon;

    private ItemDefinition(string id, string displayName, string description, int maxStack, Func<Sprite> placeholderIcon,
                           Func<ItemUseContext, bool> use = null, bool instant = false)
    {
        this.id = id;
        this.displayName = displayName;
        this.description = description;
        this.maxStack = Mathf.Max(1, maxStack);
        this.placeholderIcon = placeholderIcon;
        this.use = use;
        this.instant = instant;
    }

    public bool Usable => use != null;

    /// <summary>Esyayi kullanir/uygular. Ise yaradiysa true (ornek: can zaten doluysa iksir harcanmaz).</summary>
    public bool Use(ItemUseContext ctx) => use != null && ctx.player != null && use(ctx);

    public Sprite Icon
    {
        get
        {
            if (icon == null) icon = Resources.Load<Sprite>("Items/" + id);
            if (icon == null && placeholderIcon != null) icon = placeholderIcon();
            return icon;
        }
    }

    // ---------------- Esya listesi ----------------

    public static readonly ItemDefinition Gold = new ItemDefinition(
        "gold", "Altın", "Para. Satıcılarda harcanır.", 9999, PlaceholderIcons.Coin);

    public static readonly ItemDefinition HealthPotion = new ItemDefinition(
        "health_potion", "Can İksiri", "30 can doldurur. Kullanmak için slot tuşuna bas (1-4).", 5,
        () => PlaceholderIcons.Potion("hp", new Color32(200, 30, 36, 255), new Color32(120, 10, 18, 255)),
        ctx =>
        {
            if (ctx.health == null || ctx.health.IsDead) return false;
            ctx.health.Heal(30);
            GameFeel.PlaySound("FlaskDrink", 0.6f);
            return true;
        });

    public static readonly ItemDefinition StaminaPotion = new ItemDefinition(
        "stamina_potion", "Dayanıklılık İksiri", "Staminayı anında doldurur.", 5,
        () => PlaceholderIcons.Potion("st", new Color32(84, 176, 60, 255), new Color32(40, 100, 30, 255)),
        ctx =>
        {
            if (ctx.stamina == null || (ctx.health != null && ctx.health.IsDead)) return false;
            ctx.stamina.Refill();
            GameFeel.PlaySound("FlaskDrink", 0.6f);
            return true;
        });

    public static readonly ItemDefinition FlaskShard = new ItemDefinition(
        "flask_shard", "Kemik Kesesi", "Kalıcı: +1 iyileştirme kemiği taşırsın.", 1,
        () => Resources.Load<Sprite>("FlaskIcon") ?? PlaceholderIcons.Shard(),   // HUD'daki iyilestirme kemigi gorseli
        ctx =>
        {
            PlayerUpgrades.AddFlaskCharge();
            return true;
        },
        instant: true);

    private static readonly Dictionary<string, ItemDefinition> all = new Dictionary<string, ItemDefinition>
    {
        { Gold.id, Gold },
        { HealthPotion.id, HealthPotion },
        { StaminaPotion.id, StaminaPotion },
        { FlaskShard.id, FlaskShard },
    };

    /// <summary>Kemik Zinciri: muska slotu +1 (en fazla 3). Satin alininca hemen uygulanir.</summary>
    public static readonly ItemDefinition BoneChain = new ItemDefinition(
        "bone_chain", "Kemik Zinciri", "Kalıcı: +1 muska slotu (en fazla 3).", 1,
        () => CharmIcons.Get("chain"),
        ctx => Charms.AddSlot(),
        instant: true);

    /// <summary>Saticida satilabilen muskalar: "charm_" + muska kimligi (ornek: charm_ruh_emici_kafatasi).</summary>
    public const string CharmPrefix = "charm_";

    static ItemDefinition()
    {
        all[BoneChain.id] = BoneChain;   // (alan sirasi: BoneChain sozlukten sonra tanimli)
        foreach (var c in Charms.All)
        {
            var charm = c;
            var item = new ItemDefinition(CharmPrefix + charm.id, charm.name, "Muska: " + charm.description + " (Ateşin başında takılır.)", 1,
                () => charm.Icon, ctx => Charms.Acquire(charm.id), instant: true);
            all[item.id] = item;
        }
    }

    /// <summary>Bu esya bir muska mi, oyuncuda zaten var mi.</summary>
    public bool IsOwnedCharm => id.StartsWith(CharmPrefix) && Charms.Owns(id.Substring(CharmPrefix.Length));

    public static ItemDefinition Get(string id) => id != null && all.TryGetValue(id, out var d) ? d : null;
}

/// <summary>Tasarimci gorseli gelene kadar koddan cizilen piksel ikonlar.</summary>
public static class PlaceholderIcons
{
    private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    private static Sprite Cached(string key) => cache.TryGetValue(key, out var s) && s != null ? s : null;

    private static Sprite Make(string key, Color[] px, int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = key };
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        s.name = key;
        cache[key] = s;
        return s;
    }

    /// <summary>16x16 piksel altin para.</summary>
    public static Sprite Coin()
    {
        var c0 = Cached("coin"); if (c0 != null) return c0;
        const int n = 16;
        Color clear = new Color(0, 0, 0, 0);
        Color outline = new Color32(70, 38, 8, 255);
        Color shade = new Color32(176, 112, 22, 255);
        Color body = new Color32(232, 176, 44, 255);
        Color light = new Color32(255, 226, 120, 255);
        Color shine = new Color32(255, 250, 215, 255);
        var px = new Color[n * n];
        Vector2 c = new Vector2(7.5f, 7.5f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d = Vector2.Distance(p, c);
                Color col = clear;
                if (d <= 7.4f) col = outline;
                if (d <= 6.4f)
                {
                    float lightness = Vector2.Dot((p - c).normalized, new Vector2(-0.7f, 0.7f));
                    col = lightness > 0.35f ? light : (lightness < -0.45f ? shade : body);
                    if (d > 4.6f && d <= 5.4f) col = shade;
                    if (d <= 4.6f) col = lightness > 0.2f ? light : body;
                }
                px[y * n + x] = col;
            }
        for (int y = 5; y <= 10; y++) px[y * n + 7] = shade;
        px[12 * n + 4] = shine; px[11 * n + 4] = shine; px[12 * n + 5] = shine;
        return Make("coin", px, n, n);
    }

    /// <summary>16x16 piksel iksir sisesi (sivi rengiyle).</summary>
    public static Sprite Potion(string key, Color liquid, Color liquidDark)
    {
        key = "potion_" + key;
        var c0 = Cached(key); if (c0 != null) return c0;
        const int n = 16;
        Color clear = new Color(0, 0, 0, 0);
        Color outline = new Color32(28, 14, 18, 255);
        Color glass = new Color32(190, 205, 215, 255);
        Color cork = new Color32(150, 98, 54, 255);
        Color shine = new Color32(255, 255, 255, 255);
        var px = new Color[n * n];
        for (int i = 0; i < px.Length; i++) px[i] = clear;
        Vector2 c = new Vector2(7.5f, 5.5f);   // govde merkezi (asagida)
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), c);
                Color col = clear;
                if (d <= 5.6f) col = outline;
                if (d <= 4.7f) col = y <= 6 ? (x > 8 || y < 3 ? liquidDark : liquid) : glass;
                // boyun
                if (y >= 10 && y <= 13 && x >= 6 && x <= 9) col = (x == 6 || x == 9) ? outline : glass;
                // mantar
                if (y >= 13 && y <= 15 && x >= 5 && x <= 10) col = (x == 5 || x == 10 || y == 15) ? outline : cork;
                if (col != clear) px[y * n + x] = col;
            }
        px[7 * n + 5] = shine; px[6 * n + 4] = shine; px[8 * n + 5] = shine;
        return Make(key, px, n, n);
    }

    /// <summary>16x16 piksel turuncu kristal parcasi.</summary>
    public static Sprite Shard()
    {
        var c0 = Cached("shard"); if (c0 != null) return c0;
        const int n = 16;
        Color clear = new Color(0, 0, 0, 0);
        Color outline = new Color32(60, 20, 8, 255);
        Color dark = new Color32(200, 90, 24, 255);
        Color mid = new Color32(250, 150, 48, 255);
        Color light = new Color32(255, 222, 140, 255);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // elmas: |x-7.5|/5 + |y-7.5|/7 <= 1
                float v = Mathf.Abs(x - 7.5f) / 5.2f + Mathf.Abs(y - 7.5f) / 7.4f;
                Color col = clear;
                if (v <= 1f) col = outline;
                if (v <= 0.82f) col = x < 8 ? (y > 7 ? light : mid) : (y > 7 ? mid : dark);
                px[y * n + x] = col;
            }
        px[11 * n + 6] = Color.white; px[10 * n + 6] = Color.white;
        return Make("shard", px, n, n);
    }

    /// <summary>Gecici satici gorunumu (22x26 piksel, sola bakar). Ayak noktasi altta ortada.</summary>
    public static Sprite Vendor(float pixelsPerUnit)
    {
        string key = "vendor_" + pixelsPerUnit.ToString("F2");
        var c0 = Cached(key); if (c0 != null) return c0;
        string[] map =
        {
            "......oooooo..........",
            ".....ohhhhhho.........",
            "....ohhhhhhhho........",
            "...ohhhHHHHhhho.......",
            "...ohhHssssHhho.......",
            "...ohhseesseho........",
            "...ohhssssssho........",
            "...ohhHssssHho..oooo..",
            "..oohhhHHHHhhooobbbbo.",
            "..orrhhhhhhhhrrobbbbBo",
            ".orrrrhhhhhhrrrobbgbBo",
            ".orrrrrggggrrrrobbbbBo",
            ".orrrRrrrrrrRrrobbbbBo",
            ".orrrRrrrrrrRrrobbgbBo",
            "orkrrRrrrrrrRrrobbbbBo",
            "okkrrRrrrrrrRrrooBBBBo",
            ".oorrRrrrrrrRrro.oooo.",
            "..orrRrrrrrrRrro......",
            "..orrRrrrrrrRrro......",
            "..orrRrrggrrRrro......",
            "..orrRrrrrrrRrro......",
            "..orrrrrrrrrrrrro.....",
            ".orRrrrrrrrrrrRro.....",
            ".orRRrrrrrrrrRRro.....",
            ".oooRRRRRRRRRRooo.....",
            "...oooooooooooo.......",
        };
        var pal = new Dictionary<char, Color32>
        {
            { 'o', new Color32(22, 10, 16, 255) }, { 'h', new Color32(96, 42, 74, 255) }, { 'H', new Color32(64, 26, 50, 255) },
            { 's', new Color32(14, 7, 11, 255) }, { 'e', new Color32(255, 214, 96, 255) }, { 'r', new Color32(118, 54, 42, 255) },
            { 'R', new Color32(76, 32, 28, 255) }, { 'b', new Color32(128, 92, 52, 255) }, { 'B', new Color32(84, 58, 34, 255) },
            { 'g', new Color32(222, 172, 64, 255) }, { 'k', new Color32(176, 150, 122, 255) },
        };
        return FromMap(key, map, pal, pixelsPerUnit);
    }

    /// <summary>Gecici yetenek ustasi gorunumu (20x26 piksel, aglayan hayalet). Ayak noktasi altta ortada.</summary>
    public static Sprite SkillMaster(float pixelsPerUnit)
    {
        string key = "skillmaster_" + pixelsPerUnit.ToString("F2");
        var c0 = Cached(key); if (c0 != null) return c0;
        string[] map =
        {
            ".......oooooo.......",
            "......ohhhhhho......",
            ".....ohhwhhhhho.....",
            "....ohhwhHHHhhho....",
            "....ohhHssssHhho....",
            "....ohhseesseho.....",
            "....ohhstsstsho.....",
            "....ohhssssssho.....",
            "....ohhHtssHhho.....",
            "...oohhhhtthhhoo....",
            "..orrhhhhhhhhhrro...",
            "..orrrrhhhhhhrrro...",
            ".orrrrRrrrrrRrrrro..",
            ".orwrrRrrrrrRrrrro..",
            ".orwrrRrrccrRrrrro..",
            ".orrrrRrrrrrRrrrro..",
            ".orrrrRrrrrrRrrrro..",
            "..orrrRrrrrrRrrro...",
            "..orrrRrrrrrRrrro...",
            "..orrrRrrrrrRrrro...",
            ".orrrrRrrrrrRrrrro..",
            ".orrrRrrrrrrrRrrro..",
            "orrrRRrrrrrrrRRrrro.",
            "orRRRrrRrrrRrrRRRro.",
            ".oRRRRRRRRRRRRRRRo..",
            "..ooooooooooooooo...",
        };
        var pal = new Dictionary<char, Color32>
        {
            { 'o', new Color32(16, 14, 26, 255) }, { 'h', new Color32(176, 186, 214, 255) }, { 'H', new Color32(120, 130, 170, 255) },
            { 's', new Color32(12, 10, 20, 255) }, { 'e', new Color32(140, 240, 255, 255) }, { 't', new Color32(90, 200, 255, 255) },
            { 'r', new Color32(206, 214, 236, 255) }, { 'R', new Color32(140, 150, 190, 255) }, { 'w', new Color32(240, 244, 255, 255) },
            { 'c', new Color32(60, 70, 110, 255) },
        };
        return FromMap(key, map, pal, pixelsPerUnit);
    }

    /// <summary>Karakter haritasindan (ust satir = resmin ustu) piksel sprite yapar. Pivot: alt orta.</summary>
    public static Sprite FromMap(string key, string[] map, Dictionary<char, Color32> pal, float pixelsPerUnit)
    {
        int w = 0;
        foreach (var r in map) w = Mathf.Max(w, r.Length);
        int h = map.Length;
        var px = new Color[w * h];
        for (int row = 0; row < h; row++)
            for (int x = 0; x < w; x++)
            {
                char ch = x < map[row].Length ? map[row][x] : '.';
                px[(h - 1 - row) * w + x] = pal.TryGetValue(ch, out var col) ? (Color)col : new Color(0, 0, 0, 0);
            }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = key };
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0f), pixelsPerUnit);
        s.name = key;
        cache[key] = s;
        return s;
    }

    /// <summary>Daire (yetenek dugumu ikonu icin), 32x32 beyaz.</summary>
    public static Sprite Circle()
    {
        var c0 = Cached("circle"); if (c0 != null) return c0;
        const int n = 32;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(15.5f - d));
            }
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "circle" };
        tex.SetPixels(px);
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 32f);
        cache["circle"] = s;
        return s;
    }
}
