using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Agir saldirinin (sol tik basili tut, birak) ileri firlattigi ruh dalgasi.
/// Katmanli parlayan bir hilal: onde beyaz cekirdek, arkasinda camgobegi, en arkada altin renkli genis kuyruk.
/// Zemin boyunca ileri gider, yolundaki her dusmana bir kez hasar verip havaya kaldirir; duvara carpinca dagilir.
/// Gorseller koddan uretilir (sprite gerekmez). Renkleri karakterin PlayerCombat > Agir Saldiri kismindan degistirebilirsin.
/// </summary>
public class SpiritWave : MonoBehaviour
{
    [System.Serializable]
    public struct Palette
    {
        [Tooltip("Ondeki parlak cekirdek")] public Color core;
        [Tooltip("Orta katman")] public Color mid;
        [Tooltip("Arkadaki genis kuyruk")] public Color tail;

        public static Palette Default => new Palette
        {
            core = new Color(1f, 0.22f, 0.16f, 1f),     // parlak kirmizi (beyaza kacmaz)
            mid = new Color(0.78f, 0.04f, 0.05f, 1f),    // kan kirmizisi
            tail = new Color(0.4f, 0.0f, 0.03f, 1f),     // koyu bordo
        };
    }

    public struct Settings
    {
        public float speed, range, height;
        public int damage;
        public float knockback, lift;
        public LayerMask hitLayers;
        public Transform owner;
        public Health ownerHealth;
        public Palette colors;
    }

    private Settings s;
    private int facing;
    private float travelled;
    private float fadeStart = -1f;
    private const float WallFadeTime = 0.22f;   // duvara carpinca hizla dagilir
    private const float RangeFadeTime = 1.0f;   // menzil sonunda yavasca soner
    private float fadeTime = WallFadeTime;
    private bool driftOut;
    private float born;
    private SpriteRenderer glow, tail, mid, core, ground;
    private readonly HashSet<Health> hitSet = new HashSet<Health>();
    private readonly List<Collider2D> buffer = new List<Collider2D>();
    private static Sprite crescent, softDisc;
    private static Material additive;
    private static bool additiveTried;

    /// <summary>Kapali: dalga ve hale normal boyanir, her zeminde ayni renkte kalir (eklemeli cizim acik zeminde beyaza kacar).</summary>
    public static bool UseAdditive = false;

    /// <summary>Isik gibi parlayan (renk ekleyen) malzeme; shader bulunamazsa null (normal cizilir).</summary>
    public static Material Additive
    {
        get
        {
            if (!additiveTried)
            {
                additiveTried = true;
                var sh = Resources.Load<Shader>("SpriteAdditive");
                if (sh == null) sh = Shader.Find("FarToHell/SpriteAdditive");
                if (sh != null && sh.isSupported) additive = new Material(sh) { name = "SpriteAdditive (runtime)" };
                Debug.Log(additive != null ? "[RuhDalgasi] Parlama shader'i calisiyor." : "[RuhDalgasi] Parlama shader'i bulunamadi/desteklenmiyor, normal cizim kullaniliyor.");
            }
            return UseAdditive ? additive : null;
        }
    }

    public static SpiritWave Spawn(Vector2 position, int facing, float k, Settings settings)
    {
        var go = new GameObject("RuhDalgasi");
        go.transform.position = position;
        var w = go.AddComponent<SpiritWave>();
        w.Init(facing, settings);
        return w;
    }

    private void Init(int dir, Settings settings)
    {
        s = settings;
        facing = dir >= 0 ? 1 : -1;
        born = Time.time;
        if (crescent == null) crescent = MakeCrescent();
        if (softDisc == null) softDisc = MakeDisc();
        ground = Layer("Zemin", softDisc, 40);
        glow = Layer("Hale", crescent, 41);
        tail = Layer("Kuyruk", crescent, 42);
        mid = Layer("Orta", crescent, 43);
        core = Layer("Cekirdek", crescent, 44);
        Apply(0f);
    }

    private SpriteRenderer Layer(string n, Sprite sp, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = sp;
        r.sortingOrder = order;
        if (Additive != null) r.sharedMaterial = Additive;
        return r;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (fadeStart < 0f)
        {
            float step = s.speed * dt;
            if (HitsWall(step)) BeginFade(WallFadeTime, false);
            else
            {
                transform.position += new Vector3(facing * step, 0f, 0f);
                travelled += step;
                if (travelled >= s.range) BeginFade(RangeFadeTime, true);
            }
            DoDamage();
        }
        else if (driftOut)
        {
            // menzil sonu: yavaslayarak biraz daha suzulur
            float t = Mathf.Clamp01((Time.time - fadeStart) / fadeTime);
            float drift = s.speed * 0.12f * (1f - t) * (1f - t);
            if (!HitsWall(drift * dt)) transform.position += new Vector3(facing * drift * dt, 0f, 0f);
        }

        float fade = fadeStart < 0f ? 1f : 1f - (Time.time - fadeStart) / fadeTime;
        if (fade <= 0f) { Destroy(gameObject); return; }
        Apply(1f - fade);
    }

    private void BeginFade(float seconds, bool drift)
    {
        if (fadeStart >= 0f) return;
        fadeStart = Time.time;
        fadeTime = seconds;
        driftOut = drift;
    }

    /// <summary>Gorunum: cikista hizla buyur, ilerledikce genisler, sonunda soner.</summary>
    private void Apply(float fadeT)
    {
        float h = s.height;
        float grow = Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01((Time.time - born) / 0.12f));
        float spread = 1f + Mathf.Clamp01(travelled / Mathf.Max(0.01f, s.range)) * 0.35f;
        float a = 1f - fadeT * fadeT * (3f - 2f * fadeT);   // yumusak sonme
        float flick = 0.9f + 0.1f * Mathf.Sin(Time.time * 47f);

        // en arkada genis altin kuyruk, ortada camgobegi, onde beyaz cekirdek, hepsinin etrafinda yumusak hale
        Set(glow, s.colors.mid, 0.35f * a, -0.2f * h, h * 1.7f * spread, h * 1.3f * grow);
        Set(tail, s.colors.tail, 0.75f * a, -1.1f * h * spread, h * 2.4f * spread, h * 1.08f * grow);
        Set(mid, s.colors.mid, 1f * a * flick, -0.35f * h, h * 1.4f * spread, h * 1.0f * grow);
        Set(core, s.colors.core, 1f * a * flick, -0.02f * h, h * 0.8f, h * 0.86f * grow);

        // zeminde yayilan parilti
        ground.color = new Color(s.colors.mid.r, s.colors.mid.g, s.colors.mid.b, 0.45f * a);
        ground.transform.localPosition = new Vector3(-0.6f * h * facing, -0.48f * h, 0f);
        ground.transform.localScale = new Vector3(h * 2.6f * spread, h * 0.28f, 1f);
    }

    private void Set(SpriteRenderer r, Color c, float alpha, float back, float width, float height)
    {
        r.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha));
        r.flipX = false;   // parlama shader'i flipX'i uygulamaz: yonu olcekle cevir
        r.transform.localPosition = new Vector3(back * facing * 0.5f, 0f, 0f);
        r.transform.localScale = new Vector3(width * facing, height, 1f);
    }

    private bool HitsWall(float step)
    {
        Vector2 p = transform.position;
        float look = step + s.height * 0.15f;
        foreach (float y in new[] { 0f, s.height * 0.25f })
        {
            foreach (var hit in Physics2D.RaycastAll(p + Vector2.up * y, new Vector2(facing, 0f), look))
            {
                var c = hit.collider;
                if (c == null || c.isTrigger) continue;
                if (s.owner != null && c.transform.IsChildOf(s.owner)) continue;
                if (c.GetComponentInParent<Health>() != null) continue;      // dusmanlarin icinden gecer
                if (c.attachedRigidbody != null && c.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic) continue;
                return true;
            }
        }
        return false;
    }

    private void DoDamage()
    {
        var filter = new ContactFilter2D();
        filter.SetLayerMask(s.hitLayers);
        filter.useTriggers = true;
        buffer.Clear();
        Vector2 center = (Vector2)transform.position - new Vector2(facing * s.height * 0.2f, 0f);
        Physics2D.OverlapBox(center, new Vector2(s.height * 0.8f, s.height), 0f, filter, buffer);
        foreach (var col in buffer)
        {
            if (col == null) continue;
            if (s.owner != null && col.transform.IsChildOf(s.owner)) continue;
            if (col.name == EnemyBody.HandAreaName) continue;
            var h = col.GetComponentInParent<Health>();
            if (h == null || h == s.ownerHealth || h.IsDead || !hitSet.Add(h)) continue;

            Vector2 from = (Vector2)h.transform.position - new Vector2(facing * 2f, 0f);
            if (!h.TakeDamage(new DamageInfo(s.damage, from, s.knockback))) continue;

            var rb = h.GetComponent<Rigidbody2D>();
            if (s.lift > 0f && rb != null && rb.bodyType == RigidbodyType2D.Dynamic)
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, s.lift));
            if (PlayerUpgrades.LifeSteal > 0 && s.ownerHealth != null && !s.ownerHealth.IsDead) s.ownerHealth.Heal(PlayerUpgrades.LifeSteal);

            GameFeel.Burst(col.bounds.center, 16, s.colors.mid, facing);
            GameFeel.HitStop(0.04f);
            GameFeel.PlaySound("HitEnemy", 0.9f);
        }
    }

    // ---------------- Koddan uretilen dokular ----------------
    /// <summary>Saga bakan (disbukey tarafi onde) yumusak kenarli hilal, ondeki kenar en parlak.</summary>
    private static Sprite MakeCrescent()
    {
        const int n = 256;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
            float outer = 1f - Mathf.Sqrt(x * x + y * y);                                   // dis kenardan iceri uzaklik
            float ix = x + 0.5f;
            float inner = Mathf.Sqrt(ix * ix + y * y) - 1f;                                 // ic dairenin disinda > 0
            float rim = Step(0f, 0.035f, outer) * Mathf.Exp(-outer * 5.5f);      // ondeki kenar en parlak, geriye dogru soner
            float cut = Step(-0.25f, 0.1f, inner);                              // hilal sekli (ic taraf yumusakca kesilir)
            float tips = 1f - Mathf.Pow(Mathf.Abs(y), 2.5f);                               // uclar incelir
            float a = Mathf.Clamp01(rim * cut * tips * 1.15f);
            px[j * n + i] = new Color32(255, 255, 255, (byte)(255 * a));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    /// <summary>Esik gecisi (shader smoothstep): x e0 da 0, e1 de 1. (Mathf.SmoothStep bu degil, iki sayi arasinda gecis yapar.)</summary>
    private static float Step(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Sprite MakeDisc()
    {
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = (i + 0.5f) / n * 2f - 1f, y = (j + 0.5f) / n * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            px[j * n + i] = new Color32(255, 255, 255, (byte)(255 * a * a));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}

/// <summary>
/// Sarj sirasinda karakterin etrafinda parlayan ruh halesi: karakterin o anki karesinin kopyalarini
/// renkli ve hafif kaydirilmis cizer (dis hat parlamasi) ve yukari suzulen kivilcimlar cikarir.
/// </summary>
public class SpiritAura : MonoBehaviour
{
    private SpriteRenderer src;
    private readonly List<SpriteRenderer> copies = new List<SpriteRenderer>();
    private static readonly Vector2[] Offsets =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7f, 0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, -0.7f),
    };
    private SpiritWave.Palette colors;
    private bool active;
    private float charge;
    private float flashUntil;
    private float nextMote;

    public static SpiritAura Attach(GameObject player)
    {
        var a = player.GetComponent<SpiritAura>();
        if (a == null) a = player.AddComponent<SpiritAura>();
        return a;
    }

    private void Awake()
    {
        src = GetComponent<SpriteRenderer>();
        var root = new GameObject("RuhHalesi").transform;
        root.SetParent(transform, false);
        for (int i = 0; i < Offsets.Length; i++)
        {
            var go = new GameObject("Hale" + i);
            go.transform.SetParent(root, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.enabled = false;
            if (SpiritWave.Additive != null) r.sharedMaterial = SpiritWave.Additive;
            copies.Add(r);
        }
    }

    public void Begin(SpiritWave.Palette palette) { colors = palette; active = true; charge = 0f; }
    public void SetCharge(float t) => charge = t;
    public void Flash() => flashUntil = Time.time + 0.12f;
    public void End()
    {
        active = false;
        foreach (var r in copies) if (r != null) r.enabled = false;
    }

    private void LateUpdate()
    {
        if (!active || src == null) return;
        float k = Mathf.Abs(transform.lossyScale.y);
        bool flash = Time.time < flashUntil;
        float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * (charge >= 1f ? 18f : 9f));
        float dist = (0.07f + 0.11f * charge) / Mathf.Max(0.01f, k);      // dunyada 0.07-0.18 birim kalinlik (yerel birime cevrildi)
        Color c = charge >= 1f ? colors.core : Color.Lerp(colors.mid, colors.core, charge * 0.5f);
        float alpha = flash ? 1f : (0.35f + 0.55f * charge) * pulse;
        for (int i = 0; i < copies.Count; i++)
        {
            var r = copies[i];
            r.enabled = true;
            r.sprite = src.sprite;
            // parlama shader'i flipX/flipY uygulamaz: aynalamayi olcekle yap (sprite pivotu etrafinda, flipX ile ayni)
            r.flipX = false;
            r.flipY = false;
            r.transform.localScale = new Vector3(src.flipX ? -1f : 1f, src.flipY ? -1f : 1f, 1f);
            r.sortingLayerID = src.sortingLayerID;
            r.sortingOrder = src.sortingOrder - 1;
            r.color = new Color(c.r, c.g, c.b, alpha * (i < 4 ? 1f : 0.6f));
            r.transform.localPosition = (Vector3)(Offsets[i] * dist * (flash ? 1.6f : 1f));
        }

        // yukari suzulen kivilcimlar
        if (Time.time >= nextMote)
        {
            nextMote = Time.time + Mathf.Lerp(0.12f, 0.04f, charge);
            var b = src.bounds;
            var p = new Vector2(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.center.y));
            SpiritMote.Spawn(p, Color.Lerp(colors.mid, colors.core, Random.value), (0.08f + 0.1f * charge) * k, 1.6f * k);
        }
    }
}

/// <summary>Kucuk, yukari suzulup sonen parilti.</summary>
internal class SpiritMote : MonoBehaviour
{
    private SpriteRenderer r;
    private float start, life, rise;
    private Color c;

    public static void Spawn(Vector2 p, Color color, float size, float riseSpeed)
    {
        var go = new GameObject("RuhKivilcimi");
        go.transform.position = p;
        go.transform.localScale = new Vector3(size, size * 1.6f, 1f);
        var m = go.AddComponent<SpiritMote>();
        m.r = go.AddComponent<SpriteRenderer>();
        m.r.sprite = PlaceholderIcons.Circle();
        if (SpiritWave.Additive != null) m.r.sharedMaterial = SpiritWave.Additive;
        m.r.sortingOrder = 46;
        m.c = color;
        m.start = Time.time;
        m.life = Random.Range(0.35f, 0.6f);
        m.rise = riseSpeed * Random.Range(0.7f, 1.3f);
    }

    private void Update()
    {
        float t = (Time.time - start) / life;
        if (t >= 1f) { Destroy(gameObject); return; }
        transform.position += Vector3.up * rise * Time.deltaTime;
        r.color = new Color(c.r, c.g, c.b, 0.9f * (1f - t));
    }
}
