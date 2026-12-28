using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(WallVision))]
public sealed class WallVisionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        var content = serializedObject.FindProperty("content").objectReferenceValue as Transform;
        var ink = serializedObject.FindProperty("ink").objectReferenceValue as MeshRenderer;
        if (content == null || ink == null || content.childCount != 1)
            return;

        Transform instance = content.GetChild(0);
        if (!PrefabUtility.IsAnyPrefabInstanceRoot(instance.gameObject))
            return;

        if (GUILayout.Button("Edit memory"))
        {
            OpenMemory(instance, ink.transform);
            GUIUtility.ExitGUI();
        }
    }

    private static void OpenMemory(Transform instance, Transform opening)
    {
        // Frame the part facing the room, even when the scenery extends far beyond it.
        string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(instance);
        Vector3 focus = instance.InverseTransformPoint(opening.position + opening.forward * 3.5f);
        Quaternion facing = Quaternion.Inverse(instance.rotation) * opening.rotation;
        var stage = PrefabStageUtility.OpenPrefab(path);
        if (stage == null || SceneView.lastActiveSceneView == null)
            return;

        Transform root = stage.prefabContentsRoot.transform;
        SceneView view = SceneView.lastActiveSceneView;
        view.in2DMode = false;
        view.orthographic = false;
        view.LookAtDirect(root.TransformPoint(focus), root.rotation * facing, 4.5f);
        Selection.activeGameObject = root.gameObject;
    }
}
