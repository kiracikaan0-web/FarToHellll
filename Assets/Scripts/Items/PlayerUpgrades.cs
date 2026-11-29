using System;
using UnityEngine;

/// <summary>
/// Kalici yukseltmeler (saticidan alinan Sise Parcasi vb.). Olunce / sahne yeniden yuklenince korunur,
/// ana menuden "BASLA" denince sifirlanir.
/// </summary>
public static class PlayerUpgrades
{
    /// <summary>Siseye eklenen fazladan kullanim hakki.</summary>
    public static int ExtraFlaskCharges { get; private set; }

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { ExtraFlaskCharges = 0; Changed = null; }

    public static void AddFlaskCharge()
    {
        ExtraFlaskCharges++;
        Changed?.Invoke();
    }

    public static void Clear()
    {
        ExtraFlaskCharges = 0;
        Changed?.Invoke();
    }
}
