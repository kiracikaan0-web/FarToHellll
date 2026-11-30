using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Iyilestirme kemigi (eskiden sise, soulslike): sinirli sayida kullanim. R ile karakter kilicsiz eliyle bir kemik
/// cikarip kirar ("BoneBreak" animasyonu), kemik kirildigi anda can dolar. Kirarken durur ve savunmasiz kalir.
///  - Tus: R, gamepad LB
///  - Icme baslayinca bir hak harcanir; iyilesme "Heal Time" aninda gelir.
///    O andan once vurulursan (Cancel On Hit aciksa) hak gider ama iyilesmezsin.
///  - Kontrol noktasinda ve oldukten sonra haklar dolar.
/// PlayerMovement yoksa calismaz; oyun basinda Player'a kendiliginden eklenir.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class PlayerFlask : MonoBehaviour
{
    [SerializeField, Min(0)] private int maxCharges = 3;
    [Tooltip("Bir icimde dolan can")]
    [SerializeField, Min(1)] private int healAmount = 40;
    [Tooltip("Icme animasyonunun toplam suresi (sn)")]
    [SerializeField, Min(0.1f)] private float drinkDuration = 1.1f;
    [Tooltip("Icmeye baslandiktan kac sn sonra can dolar")]
    [SerializeField, Min(0f)] private float healTime = 0.65f;
    [Tooltip("Icerken yurume hizi carpani")]
    [SerializeField, Range(0f, 1f)] private float drinkMoveSpeed = 0.35f;
    [Tooltip("Iyilesmeden once vurulursan icme bozulur (hak yine gider)")]
    [SerializeField] private bool cancelOnHit = true;
    [SerializeField] private InputAction useAction = new InputAction("Flask", InputActionType.Button);

    [Header("Kemik kirma animasyonu (Player.controller > BoneBreak)")]
    [Tooltip("Animasyonun toplam suresi (sn): 26 kare / 24 fps")]
    [SerializeField, Min(0.1f)] private float breakDuration = 1.08f;
    [Tooltip("Kemigin kirildigi an (sn): can bu anda dolar")]
    [SerializeField, Min(0f)] private float breakHealTime = 0.62f;
    [Tooltip("Kemik kirarken yurume hizi carpani (1 = normal hiz)")]
    [SerializeField, Range(0f, 1f)] private float breakMoveSpeed = 0.75f;

    [Header("Gorsel (icme animasyonu gelene kadar)")]
    [SerializeField] private Color drinkTint = new Color(1f, 0.85f, 0.55f, 1f);

    public int Charges { get; private set; }
    /// <summary>Toplam hak: Inspector degeri + saticidan alinan Sise Parcalari.</summary>
    public int MaxCharges => maxCharges + PlayerUpgrades.ExtraFlaskCharges;
    public bool IsDrinking { get; private set; }
    /// <summary>(kalan, maksimum) degisince.</summary>
    public event System.Action<int, int> Changed;

    private PlayerMovement movement;
    private PlayerCombat combat;
    private Health health;
    private SpriteRenderer sr;
    private float drinkStart;
    private bool healed;
    private Color baseColor = Color.white;
    private Animator animator;
    private bool breakAnim;   // kemik kirma animasyonu oynuyor
    private static readonly int BoneBreakHash = Animator.StringToHash("BoneBreak");

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        combat = GetComponent<PlayerCombat>();
        health = GetComponent<Health>();
        sr = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        Charges = MaxCharges;
        knownExtra = PlayerUpgrades.ExtraFlaskCharges;

        if (useAction == null) useAction = new InputAction("Flask", InputActionType.Button);
        if (useAction.bindings.Count == 0)
        {
            useAction.AddBinding("<Keyboard>/r");
            useAction.AddBinding("<Gamepad>/leftShoulder");
        }
    }

    private void OnEnable()
    {
        useAction.Enable();
        PlayerUpgrades.Changed += OnUpgrade;
        if (health != null) health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        useAction.Disable();
        PlayerUpgrades.Changed -= OnUpgrade;
        if (health != null) health.Damaged -= OnDamaged;
        if (IsDrinking) EndDrink();
    }

    private void Start() => Changed?.Invoke(Charges, MaxCharges);

    private void Update()
    {
        if (PauseMenu.BlocksGameplayInput) return;

        if (IsDrinking)
        {
            float t = (Time.time - drinkStart) * Charms.BoneBreakSpeed;   // muska: Catlak Kaburga
            float healAt = breakAnim ? breakHealTime : healTime;
            float total = breakAnim ? breakDuration : drinkDuration;
            if (breakAnim) SyncBreakAnim(t, total);
            if (!healed && t >= healAt)
            {
                healed = true;
                if (health != null) health.Heal(healAmount + PlayerUpgrades.FlaskHealBonus);   // yetenek agaci: Sifali Sise
                if (breakAnim) { GameFeel.PlaySound("HitEnemy", 0.8f); StartCoroutine(RedDust()); }   // kemigin kirilma sesi + kirmizi toz
                if (GameFeelSettings.Current.hitParticles)
                    GameFeel.Burst((Vector2)transform.position + Vector2.up * 2f, 12, breakAnim ? new Color(0.95f, 0.9f, 0.78f, 1f) : new Color(1f, 0.7f, 0.3f, 1f), 0f);
            }
            // animasyon yoksa gecici gorsel: sicak bir parilti
            if (sr != null && !breakAnim)
                sr.color = Color.Lerp(baseColor, drinkTint, Mathf.Sin(Mathf.Clamp01(t / drinkDuration) * Mathf.PI));
            if (t >= total) EndDrink();
            return;
        }

        if (useAction.WasPressedThisFrame()) TryDrink();
    }

    private void TryDrink()
    {
        if (movement.IsDead || movement.IsHurt || movement.IsDashing || movement.ControlsLocked) return;
        if (combat != null && combat.IsAttacking) return;
        if (Charges <= 0)
        {
            GameFeel.PlaySound("FlaskEmpty", 0.8f);
            return;
        }

        Charges--;
        Changed?.Invoke(Charges, MaxCharges);
        IsDrinking = true;
        healed = false;
        drinkStart = Time.time;
        if (sr != null) baseColor = sr.color;
        breakAnim = animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, BoneBreakHash);
        if (breakAnim)
        {
            animator.Play(BoneBreakHash, 0, 0f);
            movement.SpeedMultiplier = breakMoveSpeed;   // kemik kirarken yuruyebilir
        }
        else
        {
            movement.SpeedMultiplier = drinkMoveSpeed;
            GameFeel.PlaySound("FlaskDrink", 0.9f);
        }
        movement.ActionLock = true;
    }

    private void OnDamaged(DamageInfo info)
    {
        if (IsDrinking && cancelOnHit && !healed) EndDrink();
    }

    private void EndDrink()
    {
        IsDrinking = false;
        movement.SpeedMultiplier = 1f;
        movement.ActionLock = false;
        if (sr != null) sr.color = baseColor;
    }

    private static readonly int BoneBreakWalkHash = Animator.StringToHash("BoneBreakWalk");
    private Rigidbody2D body;

    /// <summary>Dururken "BoneBreak", yururken "BoneBreakWalk" (bacaklar yurur, kol ayni anda kemigi kirar) oynar.
    /// Ikisi ayni zamanlamada; gecerken kalinan yerden devam eder, kemik yine dogru anda kirilir.</summary>
    private void SyncBreakAnim(float t, float total)
    {
        if (animator == null) return;
        if (body == null) body = GetComponent<Rigidbody2D>();
        bool moving = body != null && Mathf.Abs(body.linearVelocity.x) > 0.3f && movement.IsGrounded;
        if (t >= total - 0.05f) return;
        int want = moving && animator.HasState(0, BoneBreakWalkHash) ? BoneBreakWalkHash : BoneBreakHash;
        if (animator.GetCurrentAnimatorStateInfo(0).shortNameHash != want)
            animator.Play(want, 0, Mathf.Clamp01(t / total));
    }

    /// <summary>Tum haklari doldur (kontrol noktasi).</summary>
    public void Refill()
    {
        Charges = MaxCharges;
        Changed?.Invoke(Charges, MaxCharges);
    }

    // Sise Parcasi alininca: yeni hak hemen dolu gelsin.
    // (PlayerUpgrades.Changed yetenek acilinca da gelir; sadece sise hakki gercekten arttiysa doldur.)
    private int knownExtra = -1;
    private void OnUpgrade()
    {
        int extra = PlayerUpgrades.ExtraFlaskCharges;
        if (knownExtra < 0) knownExtra = extra;
        int gained = extra - knownExtra;
        knownExtra = extra;
        if (gained > 0) Charges = Mathf.Min(Charges + gained, MaxCharges);
        else Charges = Mathf.Min(Charges, MaxCharges);
        Changed?.Invoke(Charges, MaxCharges);
    }

    // ---------------- Kemik kirilinca dokulen kirmizi toz ----------------
    [Header("Kirmizi toz (kemik kirilinca)")]
    [SerializeField, Min(0)] private int dustBurst = 34;
    [Tooltip("Kirilmadan sonra bu kadar sn daha elden toz dokulmeye devam eder")]
    [SerializeField, Min(0f)] private float dustTrail = 0.4f;
    [SerializeField] private Color dustColorA = new Color(0.85f, 0.08f, 0.06f, 1f);
    [SerializeField] private Color dustColorB = new Color(0.45f, 0.02f, 0.03f, 1f);

    /// <summary>Yumrugun animasyondaki yeri (kemigin kirildigi an): karakterin ayagina gore, sprite sola bakarken arka elde.</summary>
    private Vector2 HandPoint()
    {
        float k = Mathf.Abs(transform.lossyScale.y);
        int dir = movement != null ? movement.FacingDirection : -1;
        return (Vector2)transform.position + new Vector2(-dir * 1.07f * k, 2.31f * k);
    }

    private System.Collections.IEnumerator RedDust()
    {
        float k = Mathf.Abs(transform.lossyScale.y);
        for (int i = 0; i < dustBurst; i++) RedDustMote.Spawn(HandPoint(), Color.Lerp(dustColorA, dustColorB, Random.value), k, true);
        float end = Time.time + dustTrail;
        while (Time.time < end)
        {
            for (int i = 0; i < 2; i++) RedDustMote.Spawn(HandPoint(), Color.Lerp(dustColorA, dustColorB, Random.value), k, false);
            yield return new WaitForSeconds(0.03f);
        }
    }
}

/// <summary>Kucuk kirmizi toz tanesi: savrulur, yercekimiyle duser, yavasca soner.</summary>
internal class RedDustMote : MonoBehaviour
{
    private SpriteRenderer r;
    private Vector2 vel;
    private float start, life, gravity, drag;
    private Color c;

    public static void Spawn(Vector2 p, Color color, float k, bool burst)
    {
        var go = new GameObject("KirmiziToz");
        go.transform.position = p + Random.insideUnitCircle * 0.25f * k;
        float s = Random.Range(0.05f, 0.13f) * k;
        go.transform.localScale = new Vector3(s, s, 1f);
        var m = go.AddComponent<RedDustMote>();
        m.r = go.AddComponent<SpriteRenderer>();
        m.r.sprite = PlaceholderIcons.Circle();
        m.r.sortingOrder = 6;
        m.c = color;
        m.vel = burst ? new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(-0.5f, 2.8f)) * k
                      : new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(-0.6f, 0.2f)) * k;
        m.gravity = Random.Range(5f, 9f) * k;
        m.drag = Random.Range(1.5f, 3f);
        m.start = Time.time;
        m.life = Random.Range(0.7f, 1.3f);
    }

    private void Update()
    {
        float t = (Time.time - start) / life;
        if (t >= 1f) { Destroy(gameObject); return; }
        float dt = Time.deltaTime;
        vel.y -= gravity * dt;
        vel *= 1f - Mathf.Min(1f, drag * dt);   // toz gibi havada yavaslar
        transform.position += (Vector3)(vel * dt);
        r.color = new Color(c.r, c.g, c.b, c.a * (1f - t * t));
    }
}
