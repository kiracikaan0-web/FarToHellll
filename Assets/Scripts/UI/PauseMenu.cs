using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// ESC (veya gamepad Start) ile acilan duraklatma menusu: Devam Et, Envanter, Kontroller, Ayarlar, Ana Menu, Cikis.
/// (Envanter ve Kontroller butonlari prefabda yok; oyun basinda Ayarlar butonundan kopyalanarak eklenir, InventoryUI'yi acar.)
/// Oyun durur (Time.timeScale = 0), muzik kisilir, oyuncu kontrolleri kilitlenir.
/// Prefab: Assets/Prefabs/UI/PauseMenu.prefab — her oyun sahnesine bir tane koymak yeterli.
/// Kurulum: Tools > FarToHell > Duraklatma Menusu Kur
/// </summary>
public class PauseMenu : MonoBehaviour
{
    /// <summary>Oyun su an duraklatilmis mi?</summary>
    public static bool IsPaused { get; private set; }

    /// <summary>
    /// Oyuncu scriptleri bu true iken input okumamali. Menu kapandigi karede de true kalir;
    /// boylece "Devam Et"e tiklayan fare tusu karakterin saldirmasina sebep olmaz.
    /// </summary>
    public static bool BlocksGameplayInput => IsPaused || ModalUI.Blocks || Time.frameCount <= resumeFrame;
    private static int resumeFrame = -1;

    [SerializeField] private CanvasGroup root;
    [SerializeField] private Button firstSelected;
    [Tooltip("Ana Menu butonunun acacagi sahne (Build Settings'te ekli olmali)")]
    [SerializeField] private string mainMenuScene = "MainMenu";
    [SerializeField] private float fadeDuration = 0.15f;
    [Tooltip("Duraklatildiginda genel ses seviyesi")]
    [SerializeField, Range(0f, 1f)] private float pausedVolume = 0.4f;
    [SerializeField] private InputAction pauseAction = new InputAction("Pause", InputActionType.Button);
    [Tooltip("Duraklatma icindeki ayarlar paneli (kurulum menusu baglar)")]
    [SerializeField] private SettingsMenu settings;

    private Coroutine fadeRoutine;
    private bool leaving;

    /// <summary>Resources icindeki prefab: Assets/UI/Resources/PauseMenu.prefab</summary>
    public const string ResourcePath = "PauseMenu";

    // "Enter Play Mode Options" ile Domain Reload kapaliyken static degerler bir onceki Play'den
    // kalabilir; her Play basinda sifirla.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsPaused = false;
        resumeFrame = -1;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Duraklatma menusu oyuncu olan her sahneye otomatik eklenir; sahnelere elle koymaya gerek yok.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitAutoSpawn()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SpawnIfNeeded();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SpawnIfNeeded();

    private static void SpawnIfNeeded()
    {
        if (FindAnyObjectByType<PauseMenu>(FindObjectsInactive.Include) != null) return;
        if (FindAnyObjectByType<PlayerMovement>() == null) return; // sadece oyun sahnelerinde (ana menude degil)

        var prefab = Resources.Load<GameObject>(ResourcePath);
        if (prefab == null)
        {
            Debug.LogWarning("PauseMenu: Assets/UI/Resources/PauseMenu.prefab bulunamadi. Tools > FarToHell > Duraklatma Menusu Kur ile olustur.");
            return;
        }
        var go = Instantiate(prefab);
        go.name = prefab.name;
    }

    private void Awake()
    {
        if (pauseAction == null) pauseAction = new InputAction("Pause", InputActionType.Button);
        if (pauseAction.bindings.Count == 0)
        {
            pauseAction.AddBinding("<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");
        }

        EnsureEventSystem();
        AddExtraButtons();
        IsPaused = false;
        SetVisible(false, true);
    }

    /// <summary>Ayarlar butonunu kopyalayip DEVAM ET'in altina ENVANTER ve KONTROLLER ekler, paneli buyutur.</summary>
    private void AddExtraButtons()
    {
        if (root == null) return;
        Button settingsBtn = null, resumeBtn = null;
        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            if (b.name == "Ayarlar_Button") settingsBtn = b;
            if (b.name == "DevamEt_Button") resumeBtn = b;
            if (b.name == "Envanter_Button") return;   // zaten eklenmis
        }
        if (settingsBtn == null || resumeBtn == null) return;
        var list = settingsBtn.transform.parent as RectTransform;
        if (list == null) return;

        Button Clone(string name, string text, int index)
        {
            var go = Instantiate(settingsBtn.gameObject, list);
            go.name = name;
            go.transform.SetSiblingIndex(index);
            var label = go.GetComponentInChildren<Text>(true);
            if (label != null) label.text = text;
            var btn = go.GetComponent<Button>();
            btn.onClick = new Button.ButtonClickedEvent();   // kopyalanan Ayarlar baglantisini sil
            return btn;
        }

        int at = resumeBtn.transform.GetSiblingIndex() + 1;
        var inv = Clone("Envanter_Button", "ENVANTER", at);
        var ctl = Clone("Kontroller_Button", "KONTROLLER", at + 1);
        inv.onClick.AddListener(() => InventoryUI.Open(InventoryUI.Tab.Charms, inv.gameObject));
        ctl.onClick.AddListener(() => InventoryUI.Open(InventoryUI.Tab.Controls, ctl.gameObject));

        // 2 buton daha sigsin: liste ve panel uzasin
        int count = 0;
        foreach (Transform c in list) if (c.GetComponent<Button>() != null) count++;
        var vlg = list.GetComponent<VerticalLayoutGroup>();
        float spacing = vlg != null ? vlg.spacing : 6f;
        float h = ((RectTransform)settingsBtn.transform).sizeDelta.y;
        float needed = count * h + (count - 1) * spacing + 8f;
        if (needed > list.sizeDelta.y)
        {
            float grow = needed - list.sizeDelta.y;
            list.sizeDelta = new Vector2(list.sizeDelta.x, needed);
            if (list.parent is RectTransform panel) panel.sizeDelta = new Vector2(panel.sizeDelta.x, panel.sizeDelta.y + grow + 20f);
        }

        // yukari / asagi gezinme (dongusel)
        var buttons = new System.Collections.Generic.List<Button>();
        foreach (Transform c in list) { var b = c.GetComponent<Button>(); if (b != null) buttons.Add(b); }
        for (int i = 0; i < buttons.Count; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = buttons[(i - 1 + buttons.Count) % buttons.Count];
            nav.selectOnDown = buttons[(i + 1) % buttons.Count];
            buttons[i].navigation = nav;
        }
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    private void OnEnable() => pauseAction.Enable();

    private void OnDisable()
    {
        pauseAction.Disable();
        if (IsPaused) RestoreGame();
    }

    private void Update()
    {
        if (leaving) return;
        if (ModalUI.Blocks && !IsPaused) return;   // satici gibi bir pencere acik: ESC onu kapatir, duraklatma acilmaz
        if (InventoryUI.IsOpenOrJustClosed) return;   // envanter acikken ESC onu kapatir
        if (pauseAction.WasPressedThisFrame())
        {
            // Ayarlar aciksa ESC once ayarlari kapatir (SettingsMenu kendisi yapar), oyuna donmez
            if (settings != null && (settings.IsOpen || settings.LastCloseFrame == Time.frameCount)) return;
            if (IsPaused) Resume();
            else Pause();
        }
    }

    public void Pause()
    {
        if (IsPaused || leaving) return;
        IsPaused = true;
        Time.timeScale = 0f;
        GameSettings.SetMasterDuck(pausedVolume); // ayarlardaki genel sesin uzerine kisar
        SetVisible(true, false);

        if (firstSelected != null && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
        }
    }

    public void Resume()
    {
        if (!IsPaused || leaving) return;
        if (settings != null) settings.CloseImmediate();
        RestoreGame();
        SetVisible(false, false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    public void GoToMainMenu()
    {
        if (leaving) return;
        if (!Application.CanStreamedLevelBeLoaded(mainMenuScene))
        {
            Debug.LogError($"PauseMenu: '{mainMenuScene}' sahnesi Build Settings'te yok. Tools > FarToHell > Ana Menu Kur ile olustur.", this);
            return;
        }
        leaving = true;
        StartCoroutine(LeaveToMenu());
    }

    public void QuitGame()
    {
        if (leaving) return;
        leaving = true;
#if UNITY_EDITOR
        RestoreGame();
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private IEnumerator LeaveToMenu()
    {
        yield return FadeRoot(root != null ? root.alpha : 1f, 0f, fadeDuration);
        RestoreGame();
        SceneManager.LoadScene(mainMenuScene);
    }

    private void RestoreGame()
    {
        IsPaused = false;
        resumeFrame = Time.frameCount;
        Time.timeScale = 1f;
        GameSettings.SetMasterDuck(1f);
    }

    private void SetVisible(bool visible, bool instant)
    {
        if (root == null) return;
        root.interactable = visible;
        root.blocksRaycasts = visible;
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        if (instant || !isActiveAndEnabled)
        {
            root.alpha = visible ? 1f : 0f;
            root.gameObject.SetActive(visible);
            return;
        }
        root.gameObject.SetActive(true);
        fadeRoutine = StartCoroutine(FadeRoot(root.alpha, visible ? 1f : 0f, fadeDuration, !visible));
    }

    private IEnumerator FadeRoot(float from, float to, float duration, bool deactivateAtEnd = false)
    {
        if (root == null) yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            root.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        root.alpha = to;
        if (deactivateAtEnd) root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (IsPaused) RestoreGame();
    }
}
