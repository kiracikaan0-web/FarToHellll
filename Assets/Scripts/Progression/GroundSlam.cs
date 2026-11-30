using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Yere cakilma (yetenek agaci: Ceviklik IV - Golge Adimi acikken calisir).
/// Havada dash at, dash sirasinda ya da sonrasinda (yere degmeden) asagi (S / asagi ok / sol cubuk asagi) bas:
/// karakter hasar almadan hizla asagi duser; yere ya da bir dusmanin ustune carpinca etrafa alan hasari verir.
/// Karaktere kendiliginden eklenir (PlayerStatsApplier). Degerleri Inspector'dan (Play'deyken karakterin uzerinde) gorebilirsin.
/// </summary>
[DisallowMultipleComponent]
public class GroundSlam : MonoBehaviour
{
    [Header("Dusus")]
    [Tooltip("Asagi dusus hizi (olcek 1 iken, birim/sn)")]
    [SerializeField, Min(1f)] private float slamSpeed = 40f;
    [Tooltip("Asagi basmadan once havada kisa bir duraklama (sn) - vurus hissi icin")]
    [SerializeField, Min(0f)] private float hangTime = 0.08f;
    [Tooltip("Bu kadar surede yere degmezse iptal (sn)")]
    [SerializeField, Min(0.2f)] private float maxDuration = 2.5f;

    [Header("Carpma")]
    [SerializeField, Min(0)] private int damage = 30;
    [Tooltip("Alan hasarinin yaricapi (olcek 1 iken)")]
    [SerializeField, Min(0.5f)] private float radius = 3.2f;
    [SerializeField, Min(0f)] private float knockback = 9f;
    [Tooltip("Carptiktan sonra hasarsizligin devam ettigi sure (sn)")]
    [SerializeField, Min(0f)] private float invulnerableAfter = 0.3f;
    [Tooltip("Carptiktan sonra karakterin kipirdayamadigi sure (sn)")]
    [SerializeField, Min(0f)] private float recoverTime = 0.18f;
    [SerializeField] private Color burstColor = new Color(1f, 0.55f, 0.25f, 1f);

    private enum Phase { None, Hang, Fall, Recover }
    private Phase phase;
    private float phaseStart;
    private float slamStart;
    private float invulnUntil;
    private float nextGhost;

    private PlayerMovement movement;
    private Rigidbody2D rb;
    private Health health;
    private PlayerSoul soul;
    private SpriteRenderer sr;
    private InputAction downAction;
    private readonly List<Collider2D> hits = new List<Collider2D>();
    private readonly HashSet<Health> damaged = new HashSet<Health>();

    public bool IsSlamming => phase == Phase.Hang || phase == Phase.Fall;
    private float K => Mathf.Abs(transform.lossyScale.y);

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        sr = GetComponent<SpriteRenderer>();
        soul = GetComponent<PlayerSoul>();
        downAction = new InputAction("Slam", InputActionType.Button);
        downAction.AddBinding("<Keyboard>/s");
        downAction.AddBinding("<Keyboard>/downArrow");
        downAction.AddBinding("<Gamepad>/leftStick/down");
    }

    private void OnEnable() => downAction.Enable();
    private void OnDisable()
    {
        downAction.Disable();
        if (phase != Phase.None) End();
    }
    private void OnDestroy() => downAction.Dispose();

    private void Update()
    {
        if (movement == null || rb == null) return;

        // carpmadan sonraki kisa hasarsizlik
        if (phase == Phase.None && movement.ExternalInvulnerable && Time.time >= invulnUntil) movement.ExternalInvulnerable = false;

        if (phase == Phase.None)
        {
            if (!PlayerUpgrades.HasGroundSlam || PauseMenu.BlocksGameplayInput) return;
            if (movement.IsGrounded || !movement.AirDashUsed) return;   // sadece havada dash attiktan sonra
            if (movement.IsDead || movement.IsGrabbed || movement.IsClimbing || movement.IsHurt) return;
            if (downAction.WasPressedThisFrame()) Begin();
            return;
        }

        // iptal durumlari
        if (movement.IsDead || movement.IsGrabbed) { End(); return; }

        if (phase == Phase.Recover)
        {
            if (Time.time - phaseStart >= recoverTime) End();
            return;
        }

        // dusus sirasinda iz (gecici gorsel)
        if (phase == Phase.Fall && sr != null && Time.time >= nextGhost)
        {
            nextGhost = Time.time + 0.035f;
            SpawnGhost();
        }
        if (Time.time - slamStart > maxDuration) End();
    }

    private void FixedUpdate()
    {
        if (phase == Phase.Hang)
        {
            rb.linearVelocity = Vector2.zero;
            if (Time.time - phaseStart >= hangTime) { phase = Phase.Fall; phaseStart = Time.time; }
            return;
        }
        if (phase != Phase.Fall) return;

        rb.linearVelocity = new Vector2(0f, -slamSpeed * Mathf.Sqrt(K));
        if (movement.IsGrounded || EnemyBelow()) Impact();
    }

    private void Begin()
    {
        phase = Phase.Hang;
        phaseStart = slamStart = Time.time;
        movement.CancelDash();
        movement.MovementLocked = true;
        movement.ExternalInvulnerable = true;
        rb.linearVelocity = Vector2.zero;
    }

    /// <summary>Ayaklarin hemen altinda bir dusman var mi (kafasina inince de patlasin).</summary>
    private bool EnemyBelow()
    {
        Vector2 feet = transform.position;
        var filter = new ContactFilter2D { useTriggers = true };
        filter.NoFilter();
        filter.useTriggers = true;
        hits.Clear();
        Physics2D.OverlapBox(feet + Vector2.down * 0.3f * K, new Vector2(1.2f * K, 0.8f * K), 0f, filter, hits);
        foreach (var c in hits)
        {
            if (c == null || c.transform.IsChildOf(transform)) continue;
            var h = c.GetComponentInParent<Health>();
            if (h != null && h != health && !h.IsDead) return true;
        }
        return false;
    }

    private void Impact()
    {
        phase = Phase.Recover;
        phaseStart = Time.time;
        invulnUntil = Time.time + invulnerableAfter;
        rb.linearVelocity = Vector2.zero;

        Vector2 center = transform.position;
        float r = radius * K;
        int dmg = Mathf.Max(1, Mathf.RoundToInt(damage * PlayerUpgrades.DamageMultiplier));

        var filter = new ContactFilter2D();
        filter.NoFilter();
        filter.useTriggers = true;
        hits.Clear();
        damaged.Clear();
        Physics2D.OverlapCircle(center + Vector2.up * 0.5f * K, r, filter, hits);
        foreach (var c in hits)
        {
            if (c == null || c.transform.IsChildOf(transform)) continue;
            if (c.name == EnemyBody.HandAreaName) continue;
            var h = c.GetComponentInParent<Health>();
            if (h == null || h == health || h.IsDead || !damaged.Add(h)) continue;
            bool hit = h.TakeDamage(new DamageInfo(dmg, center, knockback));
            if (hit && soul != null) soul.Gain(PlayerSoul.Source.Slam);
            if (hit && PlayerUpgrades.LifeSteal > 0 && health != null && !health.IsDead) health.Heal(PlayerUpgrades.LifeSteal);
        }

        GameFeel.Shake(0.9f, 0.3f);
        GameFeel.HitStop(damaged.Count > 0 ? 0.08f : 0.04f);
        GameFeel.Burst(center + Vector2.up * 0.3f, 26, burstColor, 0f);
        GameFeel.PlaySound(damaged.Count > 0 ? "HitEnemy" : "EnemyDeath", 0.9f);
        SpawnRing(center, r);
    }

    private void End()
    {
        bool wasActive = phase != Phase.None;
        phase = Phase.None;
        if (!wasActive) return;
        if (movement != null)
        {
            movement.MovementLocked = false;
            // carpmadan sonra kisa sure daha hasarsiz kal, iptalde hemen birak
            if (Time.time >= invulnUntil) movement.ExternalInvulnerable = false;
        }
    }

    // ---------------- Gecici gorseller ----------------
    private void SpawnGhost()
    {
        var go = new GameObject("SlamIz");
        go.transform.SetPositionAndRotation(transform.position, transform.rotation);
        go.transform.localScale = transform.lossyScale;
        var g = go.AddComponent<SpriteRenderer>();
        g.sprite = sr.sprite;
        g.flipX = sr.flipX;
        g.sortingLayerID = sr.sortingLayerID;
        g.sortingOrder = sr.sortingOrder - 1;
        g.color = new Color(1f, 0.6f, 0.3f, 0.45f);
        go.AddComponent<SlamFadeFx>().Init(0.18f, false, 0f);
    }

    private void SpawnRing(Vector2 center, float r)
    {
        var go = new GameObject("SlamHalka");
        go.transform.position = center + Vector2.up * 0.2f;
        var g = go.AddComponent<SpriteRenderer>();
        g.sprite = PlaceholderIcons.Circle();
        g.color = new Color(burstColor.r, burstColor.g, burstColor.b, 0.5f);
        g.sortingOrder = 30;
        go.transform.localScale = new Vector3(0.3f, 0.12f, 1f);
        go.AddComponent<SlamFadeFx>().Init(0.3f, true, r * 2f);
    }
}

/// <summary>Gecici efekt: soner (istenirse buyuyerek) ve kendini yok eder.</summary>
internal class SlamFadeFx : MonoBehaviour
{
    private float life, start, targetWidth;
    private bool grow;
    private SpriteRenderer s;
    private Color c0;
    private Vector3 scale0;

    public void Init(float seconds, bool growToWidth, float width)
    {
        life = Mathf.Max(0.01f, seconds);
        grow = growToWidth;
        targetWidth = width;
        start = Time.time;
        s = GetComponent<SpriteRenderer>();
        c0 = s.color;
        scale0 = transform.localScale;
    }

    private void Update()
    {
        float t = (Time.time - start) / life;
        if (t >= 1f) { Destroy(gameObject); return; }
        if (s != null) s.color = new Color(c0.r, c0.g, c0.b, c0.a * (1f - t));
        if (grow && s != null && s.sprite != null)
        {
            float w = Mathf.Lerp(scale0.x, targetWidth / Mathf.Max(0.01f, s.sprite.bounds.size.x), Mathf.Sqrt(t));
            transform.localScale = new Vector3(w, w * 0.35f, 1f);
        }
    }
}
