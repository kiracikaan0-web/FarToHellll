using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Manivela. Oyuncu yanina gelip etkilesim tusuna basinca Animator'daki "Acilma" animasyonu oynar:
/// kol hafifce geriye esner, hizlanarak saga savrulur, "tak" diye oturur ve biraz seker.
/// "Tak" aninda (klipteki OnLeverImpact olayi) taban sarsilir ve varsa ses calar;
/// animasyon bitince On Opened tetiklenir. On Opened'a kapi, platform vb. baglayabilirsin.
///
/// Animator durumlari: Kapali, Acilma, Acik, Kapanma (Assets/Animations/World/Manivela.controller)
/// Tuslar: E, gamepad Y (ust tus)
/// Kurulum: Tools > FarToHell > Manivela Ekle
/// </summary>
public class Manivela : MonoBehaviour
{
    public const string StateClosed = "Kapali";
    public const string StateOpening = "Acilma";
    public const string StateOpen = "Acik";
    public const string StateClosing = "Kapanma";

    [Header("Etkilesim")]
    [SerializeField, Min(0.5f)] private float interactRadius = 2.2f;
    [SerializeField] private InputAction interactAction = new InputAction("Interact", InputActionType.Button);
    [SerializeField] private string openPrompt = "E  ·  Manivelayı çek";
    [SerializeField] private string closePrompt = "E  ·  Geri it";
    [Tooltip("Kapaliysa manivela bir kez acilir ve oyle kalir")]
    [SerializeField] private bool canClose = false;
    [SerializeField] private bool startOpen = false;

    [Header("Baglantilar (kurulum menusu doldurur)")]
    [SerializeField] private Animator animator;
    [Tooltip("Tak aninda sarsilan gorsel")]
    [SerializeField] private Transform visual;
    [SerializeField] private GameObject prompt;
    [SerializeField] private Text promptText;

    [Header("Animasyon")]
    [Tooltip("1 = normal hiz, 2 = iki kat hizli")]
    [SerializeField, Range(0.25f, 3f)] private float animationSpeed = 1f;
    [SerializeField, Min(0f)] private float shakeAmount = 0.03f;

    [Header("Ses (istege bagli)")]
    [SerializeField] private AudioClip pullSound;
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    [Header("Olaylar")]
    public UnityEvent onOpened;
    public UnityEvent onClosed;

    private bool isOpen;
    private bool animating;
    private bool playerNear;
    private Transform player;
    private Health playerHealth;
    private Vector3 visualRest;
    private AudioSource source;

    public bool IsOpen => isOpen;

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

        isOpen = startOpen;
        if (animator != null) animator.Play(isOpen ? StateOpen : StateClosed, 0, 0f);
        if (prompt != null) prompt.SetActive(false);
    }

    private void OnEnable() => interactAction.Enable();
    private void OnDisable() => interactAction.Disable();

    private void Update()
    {
        if (player == null)
        {
            var p = FindAnyObjectByType<PlayerMovement>();
            if (p == null) return;
            player = p.transform;
            playerHealth = p.GetComponent<Health>();
        }

        bool alive = playerHealth == null || !playerHealth.IsDead;
        bool near = alive && CanPull && Vector2.Distance(player.position, transform.position) <= interactRadius;
        if (near != playerNear)
        {
            playerNear = near;
            if (prompt != null) prompt.SetActive(near);
        }
        if (near && promptText != null) promptText.text = isOpen ? closePrompt : openPrompt;

        if (!near || PauseMenu.BlocksGameplayInput) return;
        if (interactAction.WasPressedThisFrame())
            StartCoroutine(PullRoutine(!isOpen));
    }

    private bool CanPull => !animating && animator != null && (!isOpen || canClose);

    /// <summary>Manivelayi koddan cek (ornegin bir tetikleyiciden). Animasyon oynar.</summary>
    public void Pull()
    {
        if (CanPull) StartCoroutine(PullRoutine(!isOpen));
    }

    private IEnumerator PullRoutine(bool open)
    {
        animating = true;
        playerNear = false;
        if (prompt != null) prompt.SetActive(false);

        string state = open ? StateOpening : StateClosing;
        animator.speed = animationSpeed;
        animator.Play(state, 0, 0f);
        yield return null; // durum degisimi bir sonraki karede gorunur

        // Animasyon bitene kadar bekle (bitince Animator kendisi Acik/Kapali'ya gecer)
        while (true)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            if (!info.IsName(state) || info.normalizedTime >= 1f) break;
            yield return null;
        }

        animator.speed = 1f;
        isOpen = open;
        animating = false;
        if (open) onOpened?.Invoke();
        else onClosed?.Invoke();
    }

    /// <summary>Animasyon olayi: kolun yerine oturdugu "tak" ani (klipte 0.40 sn).</summary>
    public void OnLeverImpact()
    {
        if (pullSound != null)
        {
            if (source == null) { source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; }
            source.PlayOneShot(pullSound, volume);
        }
        if (visual != null && shakeAmount > 0f) StartCoroutine(Shake(0.12f));
    }

    private IEnumerator Shake(float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = 1f - t / duration;
            visual.localPosition = visualRest + (Vector3)(Random.insideUnitCircle * shakeAmount * k);
            yield return null;
        }
        visual.localPosition = visualRest;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.7f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, interactRadius);
    }
}
