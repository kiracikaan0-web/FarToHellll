using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Manivela kurulumu.
/// Unity menusu:
///   Tools > FarToHell > Manivela Ekle
///     - Animasyonu ve prefabi kurar (yoksa), oyuncunun 3 birim sagina zemine bir manivela koyar, sahneyi kaydeder
///   Tools > FarToHell > Manivela Animasyonunu Yeniden Kur
///     - Sheet degisirse klipleri, Animator'u ve prefabi bastan kurar
///
/// Olusan dosyalar:
///   Assets/Sprites/Manivela/Manivela_Acilma_Sheet.png   (1. satir acilma, 2. satir kapanma; 15'er kare, 320x320)
///   Assets/Sprites/Manivela/Manivela_Acilma.anim        (24 fps, 0.40 sn'de OnLeverImpact olayi)
///   Assets/Sprites/Manivela/Manivela_Kapanma.anim
///   Assets/Sprites/Manivela/Manivela_Kapali.anim / Manivela_Acik.anim (tek kare, bekleme)
///   Assets/Animations/World/Manivela.controller        (durumlar: Kapali, Acilma, Acik, Kapanma)
///   Assets/Prefabs/Manivela.prefab
/// Baska yerlere koymak icin prefabi sahneye surukle.
/// </summary>
public static class ManivelaSetup
{
    private const string ArtFolder = "Assets/Sprites/Manivela/";
    private const string SheetPath = ArtFolder + "Manivela_Acilma_Sheet.png";
    private const string ControllerFolder = "Assets/Animations/World";
    private const string ControllerPath = ControllerFolder + "/Manivela.controller";
    private const string PrefabPath = "Assets/Prefabs/Manivela.prefab";

    // Tools/ArtGen/Lever.cs ile ayni olculer
    private const int FrameW = 320, FrameH = 320, Frames = 15;
    private const float Fps = 24f, ImpactTime = 0.40f, Ppu = 160f;
    private static readonly Vector2 Pivot = new Vector2(0.5f, 19f / 320f);

    [MenuItem("Tools/FarToHell/Manivela Ekle")]
    public static void AddLever()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null || prefab.GetComponentInChildren<Animator>() == null)
        {
            prefab = BuildAll();
            if (prefab == null) return;
        }

        var player = PlayerStatsSetup.FindPlayerOpeningSceneIfNeeded();
        if (player == null) return;

        var ground = ReadGroundLayer(player);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(instance, "Manivela");
        instance.transform.position = FindGroundPoint(player.transform.position + new Vector3(3f, 0f, 0f), ground);
        EditorSceneManager.MarkSceneDirty(instance.scene);
        EditorSceneManager.SaveScene(instance.scene);
        Selection.activeGameObject = instance;

        EditorUtility.DisplayDialog("Manivela",
            "Oyuncunun 3 birim sagina bir manivela eklendi ve sahne kaydedildi.\n\n" +
            "Oyunda yanina gelip E'ye bas: acilma animasyonu oynar.\n" +
            "Bir sey acmasini istersen manivelayi sec > Inspector > On Opened > + ile bagla.\n\n" +
            "Animasyon: " + ArtFolder + "Manivela_Acilma.anim\n" +
            "Daha fazla manivela icin " + PrefabPath + " dosyasini sahneye surukle.", "Tamam");
    }

    [MenuItem("Tools/FarToHell/Manivela Animasyonunu Yeniden Kur")]
    public static void Rebuild()
    {
        if (BuildAll() != null)
            EditorUtility.DisplayDialog("Manivela", "Animasyon, Animator ve prefab yeniden kuruldu.", "Tamam");
    }

    private static GameObject BuildAll()
    {
        var sprites = SliceSheet();
        if (sprites == null) return null;
        var opening = sprites.Take(Frames).ToArray();
        var closing = sprites.Skip(Frames).Take(Frames).ToArray();

        var clipOpen = BuildClip(ArtFolder + "Manivela_Acilma.anim", opening, true);
        var clipClose = BuildClip(ArtFolder + "Manivela_Kapanma.anim", closing, true);
        var clipClosed = BuildClip(ArtFolder + "Manivela_Kapali.anim", new[] { opening[0] }, false);
        var clipOpenIdle = BuildClip(ArtFolder + "Manivela_Acik.anim", new[] { opening[Frames - 1] }, false);
        var controller = BuildController(clipClosed, clipOpen, clipOpenIdle, clipClose);
        return BuildPrefab(opening[0], controller);
    }

    // ---------------- Sheet / klipler / Animator ----------------

    private static Sprite[] SliceSheet()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) { EditorUtility.DisplayDialog("Manivela", "Sheet bulunamadi: " + SheetPath, "Tamam"); return null; }
        imp.GetSourceTextureWidthAndHeight(out int w, out int h);
        int cols = w / FrameW, rows = h / FrameH;
#pragma warning disable 0618
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Multiple;
        imp.spritePixelsPerUnit = Ppu;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.maxTextureSize = 8192;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var meta = new SpriteMetaData[cols * rows];
        for (int i = 0; i < meta.Length; i++)
            meta[i] = new SpriteMetaData
            {
                name = "Manivela_" + i,
                rect = new Rect((i % cols) * FrameW, h - (i / cols + 1) * FrameH, FrameW, FrameH),
                alignment = (int)SpriteAlignment.Custom,
                pivot = Pivot
            };
        imp.spritesheet = meta;
#pragma warning restore 0618
        imp.SaveAndReimport();
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
            .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
        if (sprites.Length < Frames * 2)
        {
            EditorUtility.DisplayDialog("Manivela", "Sheet bolunemedi, Console'a bak: " + SheetPath, "Tamam");
            return null;
        }
        return sprites;
    }

    private static AnimationClip BuildClip(string path, Sprite[] sprites, bool withImpact)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
        for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / Fps, value = sprites[sprites.Length - 1] };
        // Animator kokte, sprite "Gorsel" cocugunda
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("Gorsel", typeof(SpriteRenderer), "m_Sprite"), keys);
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        AnimationUtility.SetAnimationEvents(clip, withImpact
            ? new[] { new AnimationEvent { time = ImpactTime, functionName = "OnLeverImpact" } }
            : new AnimationEvent[0]);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static AnimatorController BuildController(AnimationClip closed, AnimationClip opening, AnimationClip open, AnimationClip closing)
    {
        UIBuildUtil.EnsureFolder("Assets", "Animations");
        UIBuildUtil.EnsureFolder("Assets/Animations", "World");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = controller.layers[0].stateMachine;
        AnimatorState Get(string name, Vector3 pos, Motion motion)
        {
            var st = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == name);
            if (st == null) { st = sm.AddState(name, pos); st.writeDefaultValues = false; }
            st.motion = motion;
            return st;
        }
        var sClosed = Get(Manivela.StateClosed, new Vector3(250, 0), closed);
        var sOpening = Get(Manivela.StateOpening, new Vector3(500, 0), opening);
        var sOpen = Get(Manivela.StateOpen, new Vector3(500, 150), open);
        var sClosing = Get(Manivela.StateClosing, new Vector3(250, 150), closing);
        sm.defaultState = sClosed;
        Link(sOpening, sOpen);
        Link(sClosing, sClosed);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void Link(AnimatorState from, AnimatorState to)
    {
        if (from.transitions.Any(t => t.destinationState == to)) return;
        var t = from.AddTransition(to);
        t.hasExitTime = true; t.exitTime = 1f; t.hasFixedDuration = true; t.duration = 0f;
    }

    // ---------------- Prefab ----------------

    private static GameObject BuildPrefab(Sprite firstFrame, AnimatorController controller)
    {
        var theme = UIBuildUtil.GetOrCreateTheme();

        var root = new GameObject("Manivela");
        var lever = root.AddComponent<Manivela>();
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;

        var visual = new GameObject("Gorsel");
        visual.transform.SetParent(root.transform, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.sprite = firstFrame;
        sr.sortingOrder = -1;

        // Etkilesim yazisi (Checkpoint ile ayni stil)
        var promptGO = new GameObject("Prompt", typeof(RectTransform));
        promptGO.transform.SetParent(root.transform, false);
        var pc = promptGO.AddComponent<Canvas>();
        pc.renderMode = RenderMode.WorldSpace;
        pc.sortingOrder = 30;
        var prt = (RectTransform)promptGO.transform;
        prt.sizeDelta = new Vector2(600f, 100f);
        prt.localScale = Vector3.one * 0.01f;
        prt.localPosition = new Vector3(0f, 2.6f, 0f);
        var bg = UIBuildUtil.CreateImage("Back", prt, null, new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        var bgr = bg.rectTransform;
        bgr.anchorMin = bgr.anchorMax = new Vector2(0.5f, 0.5f);
        bgr.sizeDelta = new Vector2(420f, 70f);
        var txt = UIBuildUtil.CreateText("Text", prt, theme.buttonFont, "E  ·  Manivelayı çek", 40, theme.bannerColor);
        UIBuildUtil.Stretch(txt.rectTransform);

        var so = new SerializedObject(lever);
        so.FindProperty("animator").objectReferenceValue = animator;
        so.FindProperty("visual").objectReferenceValue = visual.transform;
        so.FindProperty("prompt").objectReferenceValue = promptGO;
        so.FindProperty("promptText").objectReferenceValue = txt;
        so.ApplyModifiedPropertiesWithoutUndo();

        UIBuildUtil.EnsureFolder("Assets", "Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------- Yardimcilar ----------------

    private static LayerMask ReadGroundLayer(PlayerMovement player)
    {
        var so = new SerializedObject(player);
        var prop = so.FindProperty("groundLayer");
        int v = prop != null ? prop.intValue : 0;
        return v != 0 ? v : (1 << 6);
    }

    private static Vector3 FindGroundPoint(Vector3 around, LayerMask ground)
    {
        Physics2D.SyncTransforms();
        var hit = Physics2D.Raycast((Vector2)around + Vector2.up * 6f, Vector2.down, 30f, ground);
        return hit.collider != null ? (Vector3)hit.point : around;
    }
}
