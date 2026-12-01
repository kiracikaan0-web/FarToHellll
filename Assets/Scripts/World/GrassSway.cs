using UnityEngine;

/// <summary>
/// Arka katmandaki siyah otlarin savrulma animasyonu: SpriteRenderer'in karesini zamana gore degistirir (dongu).
/// Ruzgar haritada dalga gibi gecsin diye her obje x konumuna gore biraz gecikmeli baslar.
/// Animator gerektirmez; Tiled cizim modundaki uzun serit otlarla da calisir (boyutu korunur).
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class GrassSway : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [Tooltip("Saniyedeki kare sayisi (12 = bir savrulma ~1.3 sn)")]
    [SerializeField, Min(1f)] private float fps = 12f;
    [Tooltip("Ruzgar dalgasinin hizi: x konumuna gore gecikme (sn / birim). 0 = hepsi ayni anda")]
    [SerializeField] private float waveDelayPerUnit = 0.02f;
    [Tooltip("Ek gecikme (sn) - ayni yerdeki otlar ayni anda sallanmasin")]
    [SerializeField] private float extraOffset;

    [Tooltip("Acik: ruzgar gecikmesi Phase X'e gore hesaplanir (ayni zemindeki parcalar birlikte sallansin diye). Kapali: kendi konumu")]
    [SerializeField] private bool usePhaseX;
    [SerializeField] private float phaseX;

    private SpriteRenderer sr;
    private int last = -1;

    public void Setup(Sprite[] f, float framesPerSecond, float offset, float phaseFromX = float.NaN)
    {
        frames = f; fps = framesPerSecond; extraOffset = offset;
        usePhaseX = !float.IsNaN(phaseFromX); phaseX = usePhaseX ? phaseFromX : 0f;
        sr = GetComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0) sr.sprite = frames[0];
    }

    private void Awake() => sr = GetComponent<SpriteRenderer>();

    private void Update()
    {
        if (frames == null || frames.Length == 0) return;
        // eski kayitlar: phaseX dolu (NaN degil, 0 degil) ise de kullan
        bool shared = usePhaseX || (!float.IsNaN(phaseX) && phaseX != 0f);
        float px = shared ? phaseX : transform.position.x;
        float t = Time.time - px * waveDelayPerUnit + extraOffset;
        int i = (int)Mathf.Repeat(t * fps, frames.Length);
        if (i == last) return;
        last = i;
        if (sr.drawMode != SpriteDrawMode.Simple)
        {
            var size = sr.size;   // Tiled modda sprite degisince boyut korunsun
            sr.sprite = frames[i];
            sr.size = size;
        }
        else sr.sprite = frames[i];
    }
}
