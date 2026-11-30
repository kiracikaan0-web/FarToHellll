using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Kilic saldirisi ve 2'li kombo: 1. vurus "Attack" (yukaridan), saldiri sirasinda tekrar basilirsa
/// 2. vurus "Slash" (yatay). Yerdeyken saldiri sirasinda karakter durur (soulslike), havadayken
/// hareket devam eder.
///
/// Tuslar: Sol tik / J / gamepad X
///
/// Hasar: vurus aninda onundeki alanda kalan objelerin Health bilesenine hasar verir
/// (Health yoksa SendMessage("TakeDamage", int) dener). Dusmana Health eklemen yeterli.
/// Her vurus stamina harcar; stamina yoksa saldiri baslamaz, kombo devam etmez.
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class PlayerCombat : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputAction attackAction = new InputAction("Attack", InputActionType.Button);

    [Header("Kombo")]
    [Tooltip("1. vurusun suresi (sn). Attack klibinin uzunluguyla ayni: 4 kare / 12 fps = 0.33")]
    [SerializeField] private float attackDuration = 0.33f;
    [Tooltip("2. vurusun suresi (sn). Slash klibi: 4 kare / 12 fps = 0.33")]
    [SerializeField] private float slashDuration = 0.33f;
    [Tooltip("Kombo bittikten sonra yeni saldiriya kadar bekleme (sn).")]
    [SerializeField] private float attackCooldown = 0.15f;

    [Header("Stamina")]
    [SerializeField, Min(0f)] private float attackStaminaCost = 15f;
    [SerializeField, Min(0f)] private float slashStaminaCost = 18f;

    [Header("Hasar")]
    [Tooltip("1. vurusun (Attack) hasari")]
    [SerializeField, Min(0)] private int attackDamage = 15;
    [Tooltip("2. vurusun (Slash) hasari")]
    [SerializeField, Min(0)] private int slashDamage = 20;
    [Tooltip("Vurulan dusmani geri itme gucu")]
    [SerializeField, Min(0f)] private float knockback = 4f;
    [Tooltip("Saldiri basladiktan kac sn sonra vurus gerceklesir (kilicin indigi kare).")]
    [SerializeField] private float hitDelay = 0.17f;
    [Tooltip("Kilicin vurus alani, ileri yonde (baslangic, bitis), karakter olcegi 1 iken. Saldiri karelerinden olculdu: " +
             "kilic ucu ~4.8 birim one uzaniyor (1.5x kilic). Karakterin Scale'i ile birlikte buyur.")]
    [SerializeField] private Vector2 attackReach = new Vector2(0.1f, 4.8f);
    [Tooltip("Kilicin vurus alani, yukari yonde (alt, ust), karakter olcegi 1 iken")]
    [SerializeField] private Vector2 attackHeight = new Vector2(0f, 4.3f);
    [Tooltip("Hangi katmanlardaki objeler vurulabilir. Dusmanlara 'Enemy' katmani verip sadece onu secmen onerilir.")]
    [SerializeField] private LayerMask hitLayers = ~0;

    [Header("Agir Saldiri - Ruh Dalgasi (sol tik basili tut, birak)")]
    [SerializeField] private bool heavyEnabled = true;
    [Tooltip("Bundan kisa basis normal saldiri olur (sn). Daha uzun basili tutunca sarj baslar.")]
    [SerializeField, Min(0.05f)] private float tapTime = 0.18f;
    [Tooltip("Tam sarj icin toplam basili tutma suresi (sn). Dolmadan birakirsan normal saldiri yapar.")]
    [SerializeField, Min(0.1f)] private float chargeTime = 0.65f;
    [SerializeField, Min(0f)] private float heavyStaminaCost = 35f;
    [Tooltip("Agir saldiridan sonra tekrar yapabilmek icin bekleme (sn)")]
    [SerializeField, Min(0f)] private float heavyCooldown = 1.2f;
    [Tooltip("Kilicin kendisinin (yakin) hasari")]
    [SerializeField, Min(0)] private int heavyDamage = 30;
    [Tooltip("Ileri giden ruh dalgasinin hasari (her dusmana bir kez)")]
    [SerializeField, Min(0)] private int heavyWaveDamage = 40;
    [Tooltip("Agir saldiri hareketinin suresi (sn)")]
    [SerializeField, Min(0.1f)] private float heavyDuration = 0.55f;
    [Tooltip("Basladiktan kac sn sonra kilic yere iner ve dalga cikar")]
    [SerializeField, Min(0f)] private float heavyHitDelay = 0.24f;
    [Tooltip("Kendi animasyonu yokken Attack klibinin oynama hizi (1 = normal)")]
    [SerializeField, Min(0.1f)] private float heavyAnimSpeed = 0.75f;
    [Tooltip("Dalganin hizi (birim/sn, olcek 1 iken)")]
    [SerializeField, Min(1f)] private float waveTravelSpeed = 96f;
    [Tooltip("Dalganin gidebildigi en uzak mesafe (olcek 1 iken)")]
    [SerializeField, Min(1f)] private float waveRange = 14f;
    [Tooltip("Dalganin yuksekligi / vurus alani boyu (olcek 1 iken)")]
    [SerializeField, Min(0.5f)] private float waveHeight = 3.4f;
    [Tooltip("Dalganin karakterin ne kadar onunden ciktigi (olcek 1 iken)")]
    [SerializeField, Min(0f)] private float waveStart = 2.2f;
    [Tooltip("HeavyStrike animasyonunda kilicin tepeye ulastigi an (sn): dalga bu anda cikar")]
    [SerializeField, Min(0f)] private float strikeReleaseTime = 0.12f;
    [Tooltip("HeavyStrike animasyonunun suresi (sn): kilic bu sure havada kalir")]
    [SerializeField, Min(0.1f)] private float strikeDuration = 0.45f;
    [SerializeField] private SpiritWave.Palette waveColorsKirmizi = SpiritWave.Palette.Default;
    [SerializeField] private SpiritWave.Palette chargeColorsKirmizi = SpiritWave.Palette.Default;

    private static readonly int AttackStateHash = Animator.StringToHash("Attack");
    private static readonly int SlashStateHash = Animator.StringToHash("Slash");

    private static readonly int HeavyChargeHash = Animator.StringToHash("HeavyCharge");
    private static readonly int HeavyStrikeHash = Animator.StringToHash("HeavyStrike");

    private enum AttackState { None, Attack, Slash, Charge, Heavy }

    private PlayerMovement movement;
    private Animator animator;
    private SwordSwingSound swingSound;

    private AttackState state = AttackState.None;
    private float stateStartTime;
    private float stateEndTime;
    private bool hitDone;
    private bool comboQueued;
    private float nextAttackTime;

    private bool pressPending;
    private float pressStart;
    private bool chargeFull;
    private float nextHeavyTime;
    private SpiritAura aura;

    private readonly List<Collider2D> hitBuffer = new List<Collider2D>();
    private readonly HashSet<GameObject> hitThisSwing = new HashSet<GameObject>();

    public bool IsAttacking => state != AttackState.None;

    private Health ownHealth;

    private void Awake()
    {
        ownHealth = GetComponent<Health>();
        movement = GetComponent<PlayerMovement>();
        animator = GetComponent<Animator>();

        if (attackAction == null)
            attackAction = new InputAction("Attack", InputActionType.Button);
        // Inspector'da girilmis tuslar korunur; eksik olanlar eklenir (sol fare tusu her zaman saldiri)
        AddBindingIfMissing(attackAction, "<Mouse>/leftButton");
        AddBindingIfMissing(attackAction, "<Keyboard>/j");
        AddBindingIfMissing(attackAction, "<Gamepad>/buttonWest");

        // Kilic sesini artik bu script tetikliyor
        swingSound = GetComponent<SwordSwingSound>();
        if (swingSound == null) swingSound = gameObject.AddComponent<SwordSwingSound>();
        swingSound.PlayOnInput = false;
    }

    private static void AddBindingIfMissing(InputAction action, string path)
    {
        foreach (var b in action.bindings)
            if (string.Equals(b.path, path, System.StringComparison.OrdinalIgnoreCase)) return;
        action.AddBinding(path);
    }

    private void OnEnable() { attackAction.Enable(); }
    private void OnDisable()
    {
        attackAction.Disable();
        if (movement != null) movement.MovementLocked = false;
        if (aura != null) aura.End();
        RestoreAnimSpeed();
        pressPending = false;
        state = AttackState.None;
    }

    private bool CanStartAttack =>
        Time.time >= nextAttackTime && !movement.IsDashing && !movement.IsClimbing && !movement.IsHurt && !movement.IsDead && !movement.ActionLock && !movement.IsGrabbed;

    private void Update()
    {
        // Duraklatma menusu acikken saldiri okunmaz; zamanlayicilar zaten Time.time ile durur
        if (PauseMenu.BlocksGameplayInput) { if (state == AttackState.Charge) CancelCharge(); pressPending = false; return; }

        if (attackAction.WasPressedThisFrame())
        {
            if (state == AttackState.None)
            {
                if (CanStartAttack)
                {
                    // Yerdeyken agir saldiri acik: tusun basili tutulup tutulmadigini bekle (kisa basis = normal saldiri)
                    // Ruh Vurusu yetenek agacindan (Guc II) acilir; acilmadiysa basili tutmak normal saldiri yapar.
                    if (heavyEnabled && PlayerUpgrades.HasSpiritStrike && movement.IsGrounded) { pressPending = true; pressStart = Time.time; }
                    else if (movement.Stamina.TrySpend(attackStaminaCost)) StartAttack(AttackState.Attack);
                }
            }
            else if (state == AttackState.Attack)
            {
                comboQueued = true;
            }
        }

        // Basili tutma / birakma
        if (pressPending && state == AttackState.None)
        {
            if (!attackAction.IsPressed())
            {
                pressPending = false;
                if (CanStartAttack && movement.Stamina.TrySpend(attackStaminaCost)) StartAttack(AttackState.Attack);
            }
            else if (Time.time - pressStart >= tapTime)
            {
                pressPending = false;
                // Ruh Vurusu ruh barindan harcanir (PlayerSoul): yetmiyorsa bar yanip soner, normal saldiri yapilir
                bool enoughSoul = Soul != null && Soul.CanStrike;
                if (!enoughSoul && Soul != null) Soul.NotifyFailed();
                if (enoughSoul && CanStartAttack && movement.IsGrounded && Time.time >= nextHeavyTime) StartCharge();
                else if (CanStartAttack && movement.Stamina.TrySpend(attackStaminaCost)) StartAttack(AttackState.Attack);
            }
        }

        if (state == AttackState.None) return;

        // Vurulunca, olunce ya da yakalaninca saldiri iptal
        if (movement.IsHurt || movement.IsDead || movement.IsGrabbed)
        {
            if (state == AttackState.Charge) CancelCharge(); else EndAttack();
            return;
        }

        if (state == AttackState.Charge) { UpdateCharge(); return; }

        if (!hitDone && Time.time >= stateStartTime + (state == AttackState.Heavy ? currentHeavyHitDelay : hitDelay))
        {
            hitDone = true;
            DoHit();
            if (state == AttackState.Heavy) ReleaseWave();
        }

        if (Time.time >= stateEndTime)
        {
            if (state == AttackState.Attack && comboQueued && movement.Stamina.TrySpend(slashStaminaCost))
                StartAttack(AttackState.Slash);
            else
                EndAttack();
        }
    }

    private void StartAttack(AttackState next)
    {
        state = next;
        comboQueued = false;
        hitDone = false;
        stateStartTime = Time.time;
        stateEndTime = Time.time + (next == AttackState.Attack ? attackDuration : slashDuration);

        // Yerdeyken saldiri karakteri sabitler, havada momentum korunur
        movement.MovementLocked = movement.IsGrounded;

        PlayState(next == AttackState.Attack ? AttackStateHash : SlashStateHash);
        if (swingSound != null) swingSound.PlaySwing();
    }

    private void EndAttack()
    {
        if (state == AttackState.Heavy) nextHeavyTime = Time.time + heavyCooldown;
        state = AttackState.None;
        movement.MovementLocked = false;
        nextAttackTime = Time.time + attackCooldown;
        RestoreAnimSpeed();
    }

    // ---------------- Agir saldiri (Ruh Dalgasi) ----------------
    private void StartCharge()
    {
        state = AttackState.Charge;
        chargeFull = false;
        stateStartTime = Time.time;
        // Basili tutarken karakter serbestce hareket eder, saldiri animasyonuna girmez;
        // sadece etrafinda ruh halesi parlar. Animasyon tus birakilinca baslar.
        if (aura == null) aura = SpiritAura.Attach(gameObject);
        aura.Begin(chargeColorsKirmizi);
    }

    private void UpdateCharge()
    {
        float held = Time.time - pressStart;
        float t = Mathf.Clamp01((held - tapTime) / Mathf.Max(0.01f, chargeTime - tapTime));
        if (aura != null) aura.SetCharge(t);
        if (!chargeFull && t >= 1f)
        {
            chargeFull = true;
            if (aura != null) aura.Flash();
            GameFeel.Burst((Vector2)transform.position + Vector2.up * 2.5f * K, 14, chargeColorsKirmizi.core, 0f);
            GameFeel.PlaySound("FlaskDrink", 0.5f);
        }

        if (attackAction.IsPressed()) return;

        // birakildi: simdi animasyona girer
        if (aura != null) aura.End();
        state = AttackState.None;
        if (movement.IsDashing || movement.IsClimbing || movement.ActionLock) { EndAttack(); return; }
        if (chargeFull && movement.IsGrounded && Soul != null && Soul.TrySpend()) StartHeavy();   // ruh harcar (stamina degil)
        else if (movement.Stamina.TrySpend(attackStaminaCost)) StartAttack(AttackState.Attack);
        else EndAttack();
    }

    private void CancelCharge()
    {
        if (aura != null) aura.End();
        EndAttack();
    }

    private void StartHeavy()
    {
        state = AttackState.Heavy;
        comboQueued = false;
        hitDone = false;
        stateStartTime = Time.time;
        currentHeavyHitDelay = heavyHitDelay;
        stateEndTime = Time.time + heavyDuration;
        movement.MovementLocked = true;
        if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, HeavyStrikeHash))
        {
            // ayri vurus animasyonu: kilic bir anda havaya kalkar, tepedeyken dalga cikar
            animator.Play(HeavyStrikeHash, 0, 0f);
            currentHeavyHitDelay = strikeReleaseTime;
            stateEndTime = Time.time + strikeDuration;
        }
        else
        {
            PlayState(AttackStateHash);
            if (animator != null) { animator.speed = heavyAnimSpeed; animSlowed = true; }
        }
        if (swingSound != null) swingSound.PlaySwing();
    }

    private void ReleaseWave()
    {
        int facing = movement.FacingDirection;
        float k = K;
        Vector2 origin = (Vector2)transform.position + new Vector2(facing * waveStart * k, waveHeight * 0.5f * k);
        int dmg = Mathf.Max(1, Mathf.RoundToInt(heavyWaveDamage * PlayerUpgrades.DamageMultiplier));
        SpiritWave.Spawn(origin, facing, k, new SpiritWave.Settings
        {
            speed = waveTravelSpeed * k,
            range = waveRange * k,
            height = waveHeight * k,
            damage = dmg,
            knockback = 0f,          // ruh saldirisi dusmani yerinden oynatmaz
            lift = 0f,
            hitLayers = hitLayers,
            owner = transform,
            ownerHealth = ownHealth,
            colors = waveColorsKirmizi,
        });
        GameFeel.Shake(0.7f, 0.25f);
        GameFeel.HitStop(0.05f);
        GameFeel.Burst((Vector2)transform.position + new Vector2(facing * 3.2f * k, 0.2f * k), 22, waveColorsKirmizi.core, facing);
    }

    private float currentHeavyHitDelay;
    private bool animSlowed;
    private void RestoreAnimSpeed()
    {
        if (animSlowed && animator != null && !(movement != null && movement.IsDead)) animator.speed = 1f;   // olumde donuk kalsin
        animSlowed = false;
    }

    private float K => Mathf.Abs(transform.lossyScale.y);

    private PlayerSoul soul;
    private PlayerSoul Soul => soul != null ? soul : (soul = GetComponent<PlayerSoul>());

    private void DoHit()
    {
        GetAttackBox(out Vector2 center, out Vector2 size);
        var filter = new ContactFilter2D();
        filter.SetLayerMask(hitLayers);
        filter.useTriggers = true;   // dusmanlarin tum govdeyi saran hasar alani trigger

        hitThisSwing.Clear();
        Physics2D.OverlapBox(center, size, 0f, filter, hitBuffer);
        foreach (Collider2D col in hitBuffer)
        {
            if (col == null || col.transform.IsChildOf(transform)) continue; // kendimize vurmayalim
            if (col.name == EnemyBody.HandAreaName) continue;                // dusmanin eli-dirsegi kilictan hasar almaz
            // Birden fazla collider'i olan dusmana tek vurusta iki kez hasar vermeyelim
            GameObject target = col.attachedRigidbody != null ? col.attachedRigidbody.gameObject : col.gameObject;
            if (!hitThisSwing.Add(target)) continue;
            int dmg = state == AttackState.Heavy ? heavyDamage : state == AttackState.Slash ? slashDamage : attackDamage;
            dmg = Mathf.Max(1, Mathf.RoundToInt(dmg * PlayerUpgrades.DamageMultiplier));   // yetenek agaci: Keskin Kilic
            var health = col.GetComponentInParent<Health>();
            if (health != null)
            {
                bool hit = health.TakeDamage(new DamageInfo(dmg, transform.position, state == AttackState.Heavy ? 0f : knockback));
                // Ruh bari: kilic vuruslari doldurur (Ruh Vurusu'nun kendisi doldurmaz)
                if (hit && Soul != null && state != AttackState.Heavy) Soul.Gain(state == AttackState.Slash ? PlayerSoul.Source.Slash : PlayerSoul.Source.Attack);
                // yetenek agaci: Kan Emme
                if (hit && PlayerUpgrades.LifeSteal > 0 && ownHealth != null && !ownHealth.IsDead) ownHealth.Heal(PlayerUpgrades.LifeSteal);
            }
            else
                col.SendMessageUpwards("TakeDamage", dmg, SendMessageOptions.DontRequireReceiver);
        }
    }

    /// <summary>Kilicin ulastigi alan: karakterin onunde, kilic ucuna kadar; karakterin olcegiyle buyur.</summary>
    private void GetAttackBox(out Vector2 center, out Vector2 size)
    {
        int facing = movement != null ? movement.FacingDirection : 1;
        float k = Mathf.Abs(transform.lossyScale.y);
        float near = Mathf.Min(attackReach.x, attackReach.y) * k, far = Mathf.Max(attackReach.x, attackReach.y) * k;
        float bottom = Mathf.Min(attackHeight.x, attackHeight.y) * k, top = Mathf.Max(attackHeight.x, attackHeight.y) * k;
        center = (Vector2)transform.position + new Vector2((near + far) * 0.5f * facing, (bottom + top) * 0.5f);
        size = new Vector2(far - near, top - bottom);
    }

    private void PlayState(int stateHash)
    {
        if (animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, stateHash))
            animator.Play(stateHash, 0, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        Gizmos.color = Color.red;
        GetAttackBox(out Vector2 c, out Vector2 s);
        Gizmos.DrawWireCube(c, s);
    }
}
