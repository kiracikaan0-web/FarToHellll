using System;
using UnityEngine;

/// <summary>
/// Oyuncu staminasi. Dash ve saldiri harcar, bir sure kullanilmayinca dolar.
/// Soulslike kurali: stamina 0'dan buyukse hareket yapilabilir (yetmese bile), sonra 0'a iner.
/// Harcama miktarlari PlayerMovement (dash) ve PlayerCombat (saldiri) icinde ayarlanir.
/// </summary>
[DisallowMultipleComponent]
public class PlayerStamina : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maxStamina = 100f;
    [Tooltip("Saniyede dolan miktar")]
    [SerializeField, Min(0f)] private float regenPerSecond = 40f;
    [Tooltip("Harcadiktan sonra dolmaya baslamadan once bekleme (sn)")]
    [SerializeField, Min(0f)] private float regenDelay = 0.7f;
    [Tooltip("Acik: stamina 0'dan buyukse yetmese de hareket yapilir (Dark Souls gibi). Kapali: tam miktar gerekir.")]
    [SerializeField] private bool allowOverspend = true;
    [Tooltip("Tamamen bitince dolmaya baslamadan once ekstra ceza beklemesi (sn)")]
    [SerializeField, Min(0f)] private float exhaustedExtraDelay = 0.5f;

    /// <summary>(mevcut, maksimum) degisince.</summary>
    public event Action<float, float> Changed;
    /// <summary>Yetersiz stamina yuzunden bir hareket yapilamayinca (HUD bari titretmek icin).</summary>
    public event Action Failed;

    public float Current { get; private set; }
    public float Max => maxStamina + bonusMax;
    public float Normalized => Max > 0f ? Current / Max : 0f;
    /// <summary>Dolma hizi carpani (yetenek agaci).</summary>
    public float RegenMultiplier { get; set; } = 1f;
    private float bonusMax;

    /// <summary>Yetenek agacindan gelen fazladan stamina. Artinca aradaki fark hemen dolar.</summary>
    public void SetBonus(float bonus)
    {
        bonus = Mathf.Max(0f, bonus);
        if (Mathf.Approximately(bonus, bonusMax)) return;
        float gained = bonus - bonusMax;
        bonusMax = bonus;
        Current = Mathf.Clamp(Current + Mathf.Max(0f, gained), 0f, Max);
        Changed?.Invoke(Current, Max);
    }

    private float regenStartTime;

    private void Awake() => Current = Max;
    private void Start() => Changed?.Invoke(Current, Max);

    public bool CanSpend(float amount) => allowOverspend ? Current > 0f : Current >= amount;

    /// <summary>Yeterliyse harcar ve true doner; degilse false doner (Failed olayi tetiklenir).</summary>
    public bool TrySpend(float amount)
    {
        if (amount <= 0f) return true;
        if (!CanSpend(amount))
        {
            Failed?.Invoke();
            return false;
        }
        Current = Mathf.Max(0f, Current - amount);
        regenStartTime = Time.time + regenDelay + (Current <= 0f ? exhaustedExtraDelay : 0f);
        Changed?.Invoke(Current, Max);
        return true;
    }

    public void Refill()
    {
        Current = Max;
        Changed?.Invoke(Current, Max);
    }

    private void Update()
    {
        if (Current >= Max || Time.time < regenStartTime) return;
        Current = Mathf.Min(Max, Current + regenPerSecond * RegenMultiplier * Time.deltaTime);
        Changed?.Invoke(Current, Max);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying) return;
        Current = Mathf.Min(Current, Max);
        Changed?.Invoke(Current, Max);
    }
#endif
}
