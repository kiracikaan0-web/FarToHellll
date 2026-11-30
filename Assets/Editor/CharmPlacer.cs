using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > FarToHell > Muska Ekle: Scene gorunumunun ortasina bir muska koyar (karakterin boyuna gore olceklenir).
/// Sonra Inspector'dan Charm Id'yi sec ve istedigin yere surukle:
///   ruh_emici_kafatasi, catlak_kaburga, acgozlu_dis, golge_omur, cam_kemik
/// Demo onerisi: catlak_kaburga ilk kontrol noktasinin onune, acgozlu_dis ve cam_kemik gizli koselere.
/// (ruh_emici_kafatasi ve golge_omur saticida satiliyor.)
/// </summary>
public static class CharmPlacer
{
    [MenuItem("Tools/FarToHell/Muska Ekle")]
    public static void Add()
    {
        Vector3 pos = Vector3.zero;
        var view = SceneView.lastActiveSceneView;
        if (view != null) pos = view.pivot;
        pos.z = 0f;

        var player = Object.FindAnyObjectByType<PlayerMovement>();
        float k = player != null ? Mathf.Abs(player.transform.lossyScale.y) : 1f;

        var go = new GameObject("Muska_" + "yeni");
        Undo.RegisterCreatedObjectUndo(go, "Muska Ekle");
        go.transform.position = pos;
        go.transform.localScale = new Vector3(k, k, 1f);
        go.AddComponent<CharmPickup>();
        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
    }
}
