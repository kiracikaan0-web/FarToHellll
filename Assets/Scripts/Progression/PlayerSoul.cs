using System;
using UnityEngine;

/// <summary>
/// Ruh bari (0-100): Ruh Vurusu'nun (agir saldiri) kaynagi.
///  - Dusmana kilicla vurunca dolar (normal vurus +10, kombo 2. vurus +12, yere cakilma her dusman +8).
///    Ruh Vurusu'nun kendisi ruh kazandirmaz.
///  - Ruh Vurusu 50 ruh harcar (dolu bar = 2 vurus). Yetmezse basili tutmak normal saldiri yapar.
///  - Kontrol noktasinda dinlenince korunur, olunce sifirlanir. Ana menuden "BASLA" ile sifirlanir.
///  - Bar, yetenek agacindan Ruh Vurusu acilana kadar HUD'da gorunmez.
/// Muska: Ruh Emici Kafatasi ruh kazancini %50 artirir.
/// Karaktere kendiliginden eklenir (PlayerStatsApplier).
/// </summary>
[DisallowMultipleComponent]
public class PlayerSoul : MonoBehaviour
{
    [SerializeField, Min(1f)] private float max = 100f;
    [Tooltip("Ruh Vurusu'nun bedeli")]
    [SerializeField, Min(1f)] private float strikeCost = 50f;
    [Header("Kazanc")]
    [SerializeField, Min(0f)] private float attackGain = 10f;
    [SerializeField, Min(0f)] private float slashGain = 12f;
    [SerializeField, Min(0f)] private float slamGain = 8f;

    // sahne yeniden yuklenince (dinlenme) korunsun diye
    private static float stored;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => stored = 0f;

    /// <summary>Yeni oyun: bar bos.</summary>
    public static void Clear() => stored = 0f;

    public float Current { get; private set; }
    public float Max => max;
    public float StrikeCost => strikeCost;
    public float Normalized => max > 0f ? Current / max : 0f;
    public bool CanStrike => Current >= strikeCost - 0.001f;

    /// <summary>(simdiki, maksimum) degisince.</summary>
    public event Action<float, float> Changed;
    /// <summary>Ruh yetmedigi icin Ruh Vurusu yapilamadi (HUD yanip soner).</summary>
    public event Action Failed;

    private Health health;

    public enum Source { Attack, Slash, Slam }

    private void Awake()
    {
        health = GetComponent<Health>();
        Current = Mathf.Clamp(stored, 0f, max);
    }

    private void OnEnable() { if (health != null) health.Died += OnDied; }
    private void OnDisable() { if (health != null) health.Died -= OnDied; }
    private void Start() => Changed?.Invoke(Current, max);

    private void OnDied() => Set(0f);

    public void Gain(Source source)
    {
        if (!PlayerUpgrades.HasSpiritStrike) return;   // Ruh Vurusu acilmadan bar dolmaz
        float g = source == Source.Slash ? slashGain : source == Source.Slam ? slamGain : attackGain;
        Set(Current + g * Charms.SoulGainMultiplier);
    }

    public bool TrySpend()
    {
        if (!CanStrike) { Failed?.Invoke(); return false; }
        Set(Current - strikeCost);
        return true;
    }

    public void NotifyFailed() => Failed?.Invoke();

    /// <summary>Bari tamamen doldurur (gelistirici konsolu / test).</summary>
    public void Fill() => Set(max);

    private void Set(float v)
    {
        float nv = Mathf.Clamp(v, 0f, max);
        if (Mathf.Approximately(nv, Current)) return;
        bool crossed = Mathf.FloorToInt(nv / strikeCost) > Mathf.FloorToInt(Current / strikeCost);
        Current = nv;
        stored = nv;
        Changed?.Invoke(Current, max);
        if (crossed) GameFeel.PlaySound("Pickup", 0.5f);   // bir Ruh Vurusu'luk doldu
    }
}
