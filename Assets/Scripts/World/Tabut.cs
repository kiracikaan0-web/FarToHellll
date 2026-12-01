using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Tabut: yetenek gelistirme yeri. Oyuncu yanina gelip E'ye basinca:
///  1) kapak acilir (Animator: "Acilma"),
///  2) karakter yururek tabutun icine girer (yurume animasyonuyla, gorunur sekilde),
///  3) icerde arkasini doner ve yerlesir (kucuk bir cokme/oturma),
///  4) kapak karakterin ONUNDEN kapanir ve "tak" diye oturur,
///  5) Yetenek agaci (SkillTreeUI) acilir.
/// Pencere kapaninca ters sirayla: kapak acilir, karakter yururek disari cikar, kapak kapanir.
/// Tabuttayken karakter hasar almaz ve kontrol edilemez.
///
/// Katmanlar: "Ic" (tabutun ici, hep karakterin arkasinda) ve "Kapak" (animasyonlu). Kapak normalde
/// karakterin arkasinda cizilir (yanindan gecerken karakter onde gorunsun); karakter icerdeyken onune gecer.
/// Animator durumlari: Kapali, Acilma, Acik, Kapanma (Assets/Animations/World/Tabut.controller)
/// Tuslar: E, gamepad Y (ust tus)
/// Kurulum: Tools > FarToHell > Tabut Ekle
/// </summary>
public class Tabut : MonoBehaviour, ISkillTrainer
{
    public const string StateClosed = "Kapali";
    public const string StateOpening = "Acilma";
    public const string StateOpen = "Acik";
    public const string StateClosing = "Kapanma";

    [Header("Yetenek penceresi")]
    [SerializeField] private string displayName = "Kadim Tabut";
    [TextArea] [SerializeField] private string greeting = "İçeride kemiklerin yeniden şekillenir... altınının karşılığında.";

    [Header("Etkilesim")]
    [SerializeField, Min(0.5f)] private float interactRadius = 2.2f;
    [SerializeField] private InputAction interactAction = new InputAction("Interact", InputActionType.Button);
    [SerializeField] private string enterPrompt = "E  ·  Tabuta gir";

    [Header("Baglantilar (kurulum menusu doldurur)")]
    [SerializeField] private Animator animator;
    [Tooltip("Kapak kapaninca sarsilan gorsel (Ic ve Kapak'in ebeveyni)")]
    [SerializeField] private Transform visual;
    [SerializeField] private SpriteRenderer interior;
    [SerializeField] private SpriteRenderer lid;
    [Tooltip("Kapak kapanirken karakterin tabut disina tasan kisimlarini (kilic ucu vb.) gizler")]
    [SerializeField] private SpriteMask mask;
    [SerializeField] private GameObject prompt;
    [SerializeField] private Text promptText;

    [Header("Animasyon")]
    [Tooltip("Girip cikarken yurume hizi (birim/sn, olcek 1 iken)")]
    [SerializeField, Min(0.1f)] private float walkSpeed = 2.2f;
    [Tooltip("Tabutun ic tabani zeminden ne kadar yuksek (birim, olcek 1 iken)")]
    [SerializeField, Min(0f)] private float floorLift = 0.095f;
    [Tooltip("Icerde yerlesip kapak kapanmadan once bekleme (sn)")]
    [SerializeField, Min(0f)] private float settlePause = 0.35f;
    [Tooltip("Cikinca karakter tabutun ne kadar yanina cikar (birim, olcek 1 iken)")]
    [SerializeField, Min(0f)] private float exitDistance = 1.2f;
    [SerializeField, Min(0f)] private float shakeAmount = 0.03f;

    [Header("Ses (istege bagli)")]
    [SerializeField] private AudioClip lidOpenSound;
    [SerializeField] private AudioClip lidCloseSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    public string DisplayName => displayName;
    public string Greeting => greeting;

    /// <summary>Karakter su an tabutun icinde mi (veya girip cikiyor mu).</summary>
    public bool IsOccupied => busy;

    private bool busy;
    private bool playerNear;
    private PlayerMovement player;
    private Health playerHealth;
    private Rigidbody2D playerRb;
    private SpriteRenderer playerSprite;
    private Vector3 visualRest;
    private AudioSource source;

    private float Scale => Mathf.Abs(transform.lossyScale.y);

    private void Awake()
    {
        if (interactAction == null) interactAction = new InputAction("Interact", InputActionType.Button);
        if (interactAction.bindings.Count == 0)
        {
            interactAction.AddBinding("<Keyboard>/e");
            interactAction.AddBinding("<Gamepad>/buttonNorth");
        }
        if (animator == null) animator = GetComponent<Animator>();
        if (visual == null) visual = transform.Find("Gorsel");
        if (visual != null) visualRest = visual.localPosition;
        if (mask != null) mask.enabled = false;
        if (animator != null) animator.Play(StateClosed, 0, 0f);
        if (prompt != null) prompt.SetActive(false);
    }

    private void OnEnable() => interactAction.Enable();

    private void OnDisable()
    {
        interactAction.Disable();
        // Sahne degisirse / obje kapanirsa karakter tabutta asili kalmasin
        if (busy && player != null) ReleasePlayer(player.transform.position);
    }

    private void Update()
    {
        if (player == null)
        {
            player = FindAnyObjectByType<PlayerMovement>();
            if (player == null) return;
            playerHealth = player.GetComponent<Health>();
            playerRb = player.GetComponent<Rigidbody2D>();
            playerSprite = player.GetComponentInChildren<SpriteRenderer>();
            SetLidInFront(false);
        }

        bool alive = playerHealth == null || !playerHealth.IsDead;
        bool near = alive && !busy && animator != null &&
                    Vector2.Distance(player.transform.position, transform.position) <= interactRadius * Scale;
        if (near != playerNear)
        {
            playerNear = near;
            if (prompt != null) prompt.SetActive(near);
        }
        if (near && promptText != null) promptText.text = enterPrompt;

        if (!near || PauseMenu.BlocksGameplayInput || !player.IsGrounded) return;
        if (interactAction.WasPressedThisFrame())
            StartCoroutine(EnterRoutine());
    }

    // ---------------- Gir / cik ----------------

    private IEnumerator EnterRoutine()
    {
        busy = true;
        playerNear = false;
        if (prompt != null) prompt.SetActive(false);

        Vector3 start = player.transform.position;
        int side = start.x >= transform.position.x ? 1 : -1;   // karakter tabutun hangi yaninda
        LockPlayer();
        SetLidInFront(false);

        // 1) kapak acilir
        Play(lidOpenSound);
        yield return PlayState(StateOpening);

        // 2) tabuta dogru yuruyup icine adim atar
        Vector3 inside = new Vector3(transform.position.x, start.y + floorLift * Scale, start.z);
        player.Face(-side);
        yield return Walk(start, inside, true);

        // 3) arkasini doner (tabutun icinden disari bakar) ve yerlesir
        player.Face(side);
        yield return Settle(inside);
        yield return Wait(settlePause);

        // 4) kapak karakterin onunden kapanir (tabut disina tasan kilic ucu vb. kirpilir)
        SetLidInFront(true);
        SetPlayerMasked(true);
        yield return PlayState(StateClosing);
        Play(lidCloseSound);
        yield return Shake(0.15f);

        // 5) yetenek agaci (acikken oyun durur)
        SkillTreeUI.Open(this);
        yield return null;
        while (SkillTreeUI.IsOpenFor(this)) yield return null;

        // ---- cikis: kapak acilir (karakter icerde gorunur), sonra disari yurur ----
        Play(lidOpenSound);
        yield return PlayState(StateOpening);
        SetLidInFront(false);   // acik kapak yana acildi, karakter onunden gecsin
        SetPlayerMasked(false);
        yield return Wait(0.15f);

        Vector3 exit = new Vector3(transform.position.x + side * exitDistance * Scale, start.y, start.z);
        yield return Walk(inside, exit, false);
        ReleasePlayer(exit);

        yield return PlayState(StateClosing);
        Play(lidCloseSound);
        yield return Shake(0.1f);

        busy = false;
    }

    private void LockPlayer()
    {
        BoostPlayerSorting(true);   // girip cikarken karakter + tabut zeminin onunde (tabutun zemine degen kismi kaybolmasin)
        player.MovementLocked = true;
        player.ActionLock = true;
        player.ExternalInvulnerable = true;
        if (playerRb != null)
        {
            playerRb.linearVelocity = Vector2.zero;
            playerRb.simulated = false;   // yercekimi ve carpisma yok: dusmanlar da vuramaz
        }
    }

    private void ReleasePlayer(Vector3 at)
    {
        if (player == null) return;
        BoostPlayerSorting(false);
        player.ScriptedWalk = 0f;
        player.transform.position = at;
        if (playerRb != null)
        {
            playerRb.position = at;
            playerRb.linearVelocity = Vector2.zero;
            playerRb.simulated = true;
        }
        player.MovementLocked = false;
        player.ActionLock = false;
        player.ExternalInvulnerable = false;
        SetLidInFront(false);
        SetPlayerMasked(false);
    }

    // ---- girip cikarken siralama: karakter, tabutun ici ve kapagi zeminin (0) onune alinir ----
    private const int SortBoost = 4;
    private SpriteRenderer[] boosted;
    private int[] boostedWas;

    private void BoostPlayerSorting(bool on)
    {
        if (on)
        {
            if (player == null || boosted != null) return;
            boosted = player.GetComponentsInChildren<SpriteRenderer>(true);
            boostedWas = new int[boosted.Length];
            for (int i = 0; i < boosted.Length; i++) { boostedWas[i] = boosted[i].sortingOrder; boosted[i].sortingOrder += SortBoost; }
        }
        else
        {
            if (boosted == null) return;
            for (int i = 0; i < boosted.Length; i++) if (boosted[i] != null) boosted[i].sortingOrder = boostedWas[i];
            boosted = null;
        }
    }

    private SpriteRenderer[] maskedRenderers;
    private SpriteMaskInteraction[] maskedWas;

    /// <summary>Karakteri tabutun sekline kirp (sadece tabutun icinde kalan kismi gorunur).</summary>
    private void SetPlayerMasked(bool on)
    {
        if (on)
        {
            if (mask == null || player == null) return;
            mask.enabled = true;
            maskedRenderers = player.GetComponentsInChildren<SpriteRenderer>();
            maskedWas = new SpriteMaskInteraction[maskedRenderers.Length];
            for (int i = 0; i < maskedRenderers.Length; i++)
            {
                maskedWas[i] = maskedRenderers[i].maskInteraction;
                maskedRenderers[i].maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            }
        }
        else
        {
            if (mask != null) mask.enabled = false;
            if (maskedRenderers == null) return;
            for (int i = 0; i < maskedRenderers.Length; i++)
                if (maskedRenderers[i] != null) maskedRenderers[i].maskInteraction = maskedWas[i];
            maskedRenderers = null;
        }
    }

    /// <summary>Yurume animasyonuyla a'dan b'ye. stepIn: tabut kenarindan ice adim atarken hafif ziplama.</summary>
    private IEnumerator Walk(Vector3 a, Vector3 b, bool stepIn)
    {
        float dist = Mathf.Abs(b.x - a.x);
        float duration = Mathf.Max(0.2f, dist / (walkSpeed * Scale));
        float lift = b.y - a.y;
        player.ScriptedWalk = 1f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float x = Mathf.Lerp(a.x, b.x, k);
            // tabutun kenarindan (yolun ~%60'i) atlarken kisa bir adim yuksekligi
            float edge = stepIn ? 0.6f : 0.4f;
            float hop = Mathf.Max(0f, 1f - Mathf.Abs(k - edge) / 0.18f) * 0.12f * Scale;
            float y = a.y + lift * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - 0.15f, edge + 0.15f, k)) + hop;
            player.transform.position = new Vector3(x, y, a.z);
            yield return null;
        }
        player.transform.position = b;
        player.ScriptedWalk = 0f;
    }

    /// <summary>Icerde yerlesme: hafif cokup dogrulma (sirtini tabuta yasliyormus gibi).</summary>
    private IEnumerator Settle(Vector3 at)
    {
        const float duration = 0.3f;
        float depth = 0.05f * Scale;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            float dip = Mathf.Sin(k * Mathf.PI) * depth;
            player.transform.position = at + Vector3.down * dip;
            yield return null;
        }
        player.transform.position = at;
    }

    /// <summary>Kapagi karakterin onune/arkasina al. Ic her zaman karakterin arkasinda.</summary>
    private void SetLidInFront(bool front)
    {
        int layer = playerSprite != null ? playerSprite.sortingLayerID : 0;
        int order = playerSprite != null ? playerSprite.sortingOrder : 0;
        if (interior != null) { interior.sortingLayerID = layer; interior.sortingOrder = order - 2; }
        if (lid != null) { lid.sortingLayerID = layer; lid.sortingOrder = front ? order + 1 : order - 1; }
    }

    private IEnumerator PlayState(string state)
    {
        if (animator == null) yield break;
        animator.Play(state, 0, 0f);
        yield return null;
        while (true)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            if (!info.IsName(state) || info.normalizedTime >= 1f) break;
            yield return null;
        }
    }

    private static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
    }

    private IEnumerator Shake(float duration)
    {
        if (visual == null || shakeAmount <= 0f) yield break;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = 1f - t / duration;
            visual.localPosition = visualRest + (Vector3)(Random.insideUnitCircle * shakeAmount * k);
            yield return null;
        }
        visual.localPosition = visualRest;
    }

    private void Play(AudioClip clip)
    {
        if (clip == null) return;
        if (source == null) { source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; }
        source.PlayOneShot(clip, volume);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.8f, 0.3f, 0.3f, 0.7f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, interactRadius * Mathf.Abs(transform.lossyScale.y));
    }
}
