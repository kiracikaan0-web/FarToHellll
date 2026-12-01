using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tabut (yetenek gelistirme yeri) kurulumu.
/// Unity menusu:
///   Tools > FarToHell > Tabut Ekle
///     - Animasyonu ve prefabi kurar (yoksa), oyuncunun 5 birim soluna zemine bir tabut koyar
///       (boyu karakterin boyuna gore ayarlanir) ve sahneyi kaydeder
///   Tools > FarToHell > Tabut Animasyonunu Yeniden Kur
///     - Sheet degisirse klipleri, Animator'u ve prefabi bastan kurar
///
/// Olusan dosyalar:
///   Assets/Sprites/Tabut/Tabut_Acilma_Sheet.png   (1. satir acilma, 2. satir kapanma; 8'er kare, 520x560)
///   Assets/Sprites/Tabut/Tabut_Acilma.anim, Tabut_Kapanma.anim, Tabut_Kapali.anim, Tabut_Acik.anim
///   Assets/Animations/World/Tabut.controller     (durumlar: Kapali, Acilma, Acik, Kapanma)
///   Assets/Prefabs/Tabut.prefab
/// </summary>
public static class TabutSetup
{
    private const string ArtFolder = "Assets/Sprites/Tabut/";
    private const string SheetPath = ArtFolder + "Tabut_Acilma_Sheet.png";
    private const string ControllerPath = "Assets/Animations/World/Tabut.controller";
    private const string PrefabPath = "Assets/Prefabs/Tabut.prefab";

    // Tools/ArtGen/Coffin.cs ile ayni olculer
    private const int FrameW = 520, FrameH = 560, Frames = 8;
    private const float Fps = 16f, Ppu = 200f;
    private const float CoffinHeightPx = 522f;                         // tabutun gorunen boyu
    private static readonly Vector2 Pivot = new Vector2(370f / 520f, 19f / 560f); // tabutun alt ortasi
    private const float HeightVsPlayer = 1.6f;                         // tabut, karakterin 1.6 kati (iri kafa sigsin)

    [MenuItem("Tools/FarToHell/Tabut Ekle")]
    public static void AddCoffin()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null || prefab.transform.Find("Gorsel/Kapak") == null)   // yoksa ya da eski tek katmanli surumse
        {
            prefab = BuildAll();
            if (prefab == null) return;
        }

        var player = PlayerStatsSetup.FindPlayerOpeningSceneIfNeeded();
        if (player == null) return;

        // Boy: karakterin gorunen (seffaf olmayan) boyuna gore
        float scale = Mathf.Abs(player.transform.lossyScale.y);
        var psr = player.GetComponentsInChildren<SpriteRenderer>().Where(r => r.sprite != null)
            .OrderByDescending(r => r.bounds.size.y).FirstOrDefault();
        float visible = psr != null ? VisibleHeight(psr) : 0f;
        if (visible > 0.1f)
            scale = visible * HeightVsPlayer / (CoffinHeightPx / Ppu);

        var ground = ReadGroundLayer(player);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(instance, "Tabut");
        instance.transform.localScale = new Vector3(scale, scale, 1f);
        float k = Mathf.Abs(player.transform.lossyScale.y);
        instance.transform.position = FindGroundPoint(player.transform.position + new Vector3(-5f * k, 0f, 0f), ground);
        EditorSceneManager.MarkSceneDirty(instance.scene);
        EditorSceneManager.SaveScene(instance.scene);
        Selection.activeGameObject = instance;

        EditorUtility.DisplayDialog("Tabut",
            "Oyuncunun soluna bir tabut eklendi ve sahne kaydedildi.\n\n" +
            "Oyunda yanina gelip E'ye bas: kapak acilir, karakter icine girer,\n" +
            "kapak kapanir ve yetenek agaci acilir. ESC / Q ile cikarsin.\n\n" +
            "Pencere basligi ve sozu: tabutu sec > Inspector > Display Name / Greeting.\n" +
            "Daha fazla tabut icin " + PrefabPath + " dosyasini sahneye surukle.", "Tamam");
    }

    [MenuItem("Tools/FarToHell/Tabut Animasyonunu Yeniden Kur")]
    public static void Rebuild()
    {
        if (BuildAll() != null)
            EditorUtility.DisplayDialog("Tabut", "Animasyon, Animator ve prefab yeniden kuruldu.", "Tamam");
    }

    private static GameObject BuildAll()
    {
        var sprites = SliceSheet();
        if (sprites == null) return null;
        var opening = sprites.Take(Frames).ToArray();
        var closing = sprites.Skip(Frames).Take(Frames).ToArray();

        var clipOpen = BuildClip(ArtFolder + "Tabut_Acilma.anim", opening);
        var clipClose = BuildClip(ArtFolder + "Tabut_Kapanma.anim", closing);
        var clipClosed = BuildClip(ArtFolder + "Tabut_Kapali.anim", new[] { opening[0] });
        var clipOpenIdle = BuildClip(ArtFolder + "Tabut_Acik.anim", new[] { opening[Frames - 1] });
        var controller = BuildController(clipClosed, clipOpen, clipOpenIdle, clipClose);
        var interior = ImportSingle(InteriorPath);
        if (interior == null) { EditorUtility.DisplayDialog("Tabut", "Gorsel bulunamadi: " + InteriorPath, "Tamam"); return null; }
        return BuildPrefab(opening[0], interior, controller);
    }

    private const string InteriorPath = ArtFolder + "Tabut_Ic.png";

    private static Sprite ImportSingle(string path)
    {
        AssetDatabase.ImportAsset(path);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return null;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spritePixelsPerUnit = Ppu;
        imp.mipmapEnabled = false;
        imp.filterMode = FilterMode.Bilinear;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        imp.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = Pivot;
        imp.SetTextureSettings(settings);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ---------------- Sheet / klipler / Animator ----------------

    private static Sprite[] SliceSheet()
    {
        AssetDatabase.Refresh();
        var imp = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
        if (imp == null) { EditorUtility.DisplayDialog("Tabut", "Sheet bulunamadi: " + SheetPath, "Tamam"); return null; }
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
                name = "Tabut_" + i,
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
            EditorUtility.DisplayDialog("Tabut", "Sheet bolunemedi, Console'a bak: " + SheetPath, "Tamam");
            return null;
        }
        return sprites;
    }

    private static AnimationClip BuildClip(string path, Sprite[] sprites)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.frameRate = Fps;
        var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
        for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / Fps, value = sprites[i] };
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / Fps, value = sprites[sprites.Length - 1] };
        // Animator kokte, animasyonlu kapak "Gorsel/Kapak" cocugunda
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("Gorsel/Kapak", typeof(SpriteRenderer), "m_Sprite"), keys);
        var s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, s);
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
        var sClosed = Get(Tabut.StateClosed, new Vector3(250, 0), closed);
        var sOpening = Get(Tabut.StateOpening, new Vector3(500, 0), opening);
        var sOpen = Get(Tabut.StateOpen, new Vector3(500, 150), open);
        var sClosing = Get(Tabut.StateClosing, new Vector3(250, 150), closing);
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

    private static GameObject BuildPrefab(Sprite firstFrame, Sprite interiorSprite, AnimatorController controller)
    {
        var theme = UIBuildUtil.GetOrCreateTheme();

        var root = new GameObject("Tabut");
        var coffin = root.AddComponent<Tabut>();
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;

        // Gorsel (sarsilan ebeveyn) > Ic (tabutun ici) + Kapak (animasyonlu). Siralamayi oyunda Tabut.cs
        // karakterin katmanina gore ayarlar; buradaki degerler sadece editorde gorunum icin.
        var visual = new GameObject("Gorsel");
        visual.transform.SetParent(root.transform, false);
        var inner = new GameObject("Ic");
        inner.transform.SetParent(visual.transform, false);
        var innerSr = inner.AddComponent<SpriteRenderer>();
        innerSr.sprite = interiorSprite;
        innerSr.sortingOrder = -3;
        var lidGo = new GameObject("Kapak");
        lidGo.transform.SetParent(visual.transform, false);
        var lidSr = lidGo.AddComponent<SpriteRenderer>();
        lidSr.sprite = firstFrame;
        lidSr.sortingOrder = -2;
        // Kapak kapanirken karakteri tabutun sekline kirpan maske (Tabut.cs acar/kapatir)
        var maskGo = new GameObject("Maske");
        maskGo.transform.SetParent(visual.transform, false);
        var mask = maskGo.AddComponent<SpriteMask>();
        mask.sprite = interiorSprite;
        mask.enabled = false;

        // Etkilesim yazisi (Checkpoint ile ayni stil)
        var promptGO = new GameObject("Prompt", typeof(RectTransform));
        promptGO.transform.SetParent(root.transform, false);
        var pc = promptGO.AddComponent<Canvas>();
        pc.renderMode = RenderMode.WorldSpace;
        pc.sortingOrder = 30;
        var prt = (RectTransform)promptGO.transform;
        prt.sizeDelta = new Vector2(600f, 100f);
        prt.localScale = Vector3.one * 0.01f;
        prt.localPosition = new Vector3(0f, CoffinHeightPx / Ppu + 0.5f, 0f);
        var bg = UIBuildUtil.CreateImage("Back", prt, null, new Color(0f, 0f, 0f, 0.6f));
        bg.raycastTarget = false;
        var bgr = bg.rectTransform;
        bgr.anchorMin = bgr.anchorMax = new Vector2(0.5f, 0.5f);
        bgr.sizeDelta = new Vector2(360f, 70f);
        var txt = UIBuildUtil.CreateText("Text", prt, theme.buttonFont, "E  ·  Tabuta gir", 40, theme.bannerColor);
        UIBuildUtil.Stretch(txt.rectTransform);

        var so = new SerializedObject(coffin);
        so.FindProperty("animator").objectReferenceValue = animator;
        so.FindProperty("visual").objectReferenceValue = visual.transform;
        so.FindProperty("interior").objectReferenceValue = innerSr;
        so.FindProperty("lid").objectReferenceValue = lidSr;
        so.FindProperty("mask").objectReferenceValue = mask;
        so.FindProperty("prompt").objectReferenceValue = promptGO;
        so.FindProperty("promptText").objectReferenceValue = txt;
        so.ApplyModifiedPropertiesWithoutUndo();

        UIBuildUtil.EnsureFolder("Assets", "Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------- Yardimcilar ----------------

    /// <summary>
    /// Sprite'in seffaf olmayan kisminin dunya birimindeki yuksekligi (ustteki/alttaki bos alan sayilmaz).
    /// PNG diskten okunur; okunamazsa sprite'in tam boyu kullanilir.
    /// </summary>
    private static float VisibleHeight(SpriteRenderer sr)
    {
        var sprite = sr.sprite;
        float worldPerPx = sr.bounds.size.y / sprite.rect.height;
        string path = AssetDatabase.GetAssetPath(sprite.texture);
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return sr.bounds.size.y;
        var tex = new Texture2D(2, 2);
        try
        {
            if (!tex.LoadImage(System.IO.File.ReadAllBytes(path))) return sr.bounds.size.y;
            // Sprite sheet ise sprite.rect, dokunun kaynak boyutuna gore olceklenir
            float sx = (float)tex.width / sprite.texture.width, sy = (float)tex.height / sprite.texture.height;
            var r = sprite.rect;
            int x0 = Mathf.FloorToInt(r.x * sx), y0 = Mathf.FloorToInt(r.y * sy);
            int w = Mathf.FloorToInt(r.width * sx), h = Mathf.FloorToInt(r.height * sy);
            var px = tex.GetPixels(x0, y0, w, h);
            int top = -1, bottom = -1;
            for (int y = 0; y < h && bottom < 0; y++)
                for (int x = 0; x < w; x += 2) if (px[y * w + x].a > 0.3f) { bottom = y; break; }
            for (int y = h - 1; y >= 0 && top < 0; y--)
                for (int x = 0; x < w; x += 2) if (px[y * w + x].a > 0.3f) { top = y; break; }
            if (top < 0 || bottom < 0) return sr.bounds.size.y;
            return (top - bottom + 1) / sy * worldPerPx;
        }
        finally { Object.DestroyImmediate(tex); }
    }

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
