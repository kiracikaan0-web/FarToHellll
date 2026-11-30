using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Agir saldiri (Ruh Dalgasi) icin ayri vurus animasyonu: tus birakilinca kilic bir anda asagidan yukari,
/// havaya kaldirilir (Attack karelerinin tersi: 3 -> 2 -> 1 -> 0) ve kilic tepedeyken ruh dalgasi cikar,
/// kilic bir sure havada kalir. Player.controller'a "HeavyStrike" state'i ekler (bitince Idle'a doner).
/// Kendi animasyonun gelince klibin karelerini degistirmen yeterli.
/// Derlemeden sonra bir kez kendiliginden calisir. Elle: Tools > FarToHell > Agir Saldiri Animasyonunu Kur
/// </summary>
public static class HeavyStrikeSetup
{
    private const string SheetPath = "Assets/Sprites/SkeletonAttack/SkeletonAttack_Sheet.png";
    private const string ClipPath = "Assets/Sprites/SkeletonAttack/SkeletonHeavyStrike.anim";
    private const string ControllerPath = "Assets/Animations/Player/Player.controller";
    private const string StateName = "HeavyStrike";
    private const string Key = "FarToHell.HeavyStrike.v1";

    // (kare, zaman sn): asagidan yukari hizli kaldirma, tepede bekleme
    private static readonly (int frame, float time)[] Keys =
    {
        (3, 0f), (2, 0.04f), (1, 0.08f), (0, 0.12f),
    };
    private const float ClipLength = 0.45f;   // son kare (kilic havada) bu sureye kadar kalir

    [InitializeOnLoadMethod]
    private static void Auto()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorPrefs.GetBool(Key, false)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (Build(false)) { EditorPrefs.SetBool(Key, true); Debug.Log("[Agir Saldiri] HeavyStrike animasyonu kuruldu (Player.controller)."); }
        };
    }

    [MenuItem("Tools/FarToHell/Agir Saldiri Animasyonunu Kur")]
    public static void Menu()
    {
        if (Build(true)) EditorUtility.DisplayDialog("Agir Saldiri", "HeavyStrike animasyonu kuruldu (Player.controller).\nPlay'e basip sol tiki basili tut, birak.", "Tamam");
    }

    private static bool Build(bool dialogs)
    {
        var sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().ToDictionary(s => s.name);
        if (sprites.Count < 4)
        {
            if (dialogs) EditorUtility.DisplayDialog("Agir Saldiri", "Saldiri kareleri bulunamadi: " + SheetPath, "Tamam");
            return false;
        }

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, ClipPath); }
        clip.frameRate = 60f;
        var keys = new ObjectReferenceKeyframe[Keys.Length + 1];
        for (int i = 0; i < Keys.Length; i++)
        {
            if (!sprites.TryGetValue("SkeletonAttack_" + Keys[i].frame, out var sp))
            {
                if (dialogs) EditorUtility.DisplayDialog("Agir Saldiri", "Kare bulunamadi: SkeletonAttack_" + Keys[i].frame, "Tamam");
                return false;
            }
            keys[i] = new ObjectReferenceKeyframe { time = Keys[i].time, value = sp };
        }
        keys[Keys.Length] = new ObjectReferenceKeyframe { time = ClipLength, value = keys[Keys.Length - 1].value };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
        var st = AnimationUtility.GetAnimationClipSettings(clip);
        st.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, st);
        EditorUtility.SetDirty(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            if (dialogs) EditorUtility.DisplayDialog("Agir Saldiri", "Controller bulunamadi: " + ControllerPath, "Tamam");
            return false;
        }
        var sm = controller.layers[0].stateMachine;
        var state = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == StateName);
        if (state == null) { state = sm.AddState(StateName, new Vector3(50, 130, 0)); state.writeDefaultValues = false; }
        state.motion = clip;

        // bitince Idle'a don (Attack'teki gibi)
        var idle = sm.states.Select(x => x.state).FirstOrDefault(x => x.name == "Idle");
        if (idle != null && !state.transitions.Any(t => t.destinationState == idle))
        {
            var tr = state.AddTransition(idle);
            tr.hasExitTime = true;
            tr.exitTime = 1f;
            tr.duration = 0f;
            tr.hasFixedDuration = true;
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return true;
    }
}
