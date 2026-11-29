using UnityEngine;

/// <summary>
/// Oyunu durduran pencereler (satici vb.) icin ortak kilit. Acikken PauseMenu.BlocksGameplayInput true olur:
/// karakter, saldiri, sise ve ESC ile duraklatma tepki vermez. Kapandigi karede ve bir sonrakinde de kilitli kalir
/// (kapatan tus oyuna/duraklatmaya gecmesin diye).
/// </summary>
public static class ModalUI
{
    private static int openCount;
    private static int closeFrame = -10;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { openCount = 0; closeFrame = -10; }

    public static bool IsOpen => openCount > 0;
    public static bool Blocks => openCount > 0 || Time.frameCount <= closeFrame + 1;

    public static void Open() => openCount++;

    public static void Close()
    {
        if (openCount <= 0) return;
        openCount--;
        closeFrame = Time.frameCount;
    }
}
