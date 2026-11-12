using System.IO;
using UnityEditor;
using UnityEngine;

internal static class PlayerExperienceCurveGUI
{
    public static void DrawSelector(PlayerProgressionSettings settings, bool editable)
    {
        using (new EditorGUI.DisabledScope(!editable))
        {
            var so = new SerializedObject(settings);
            EditorGUILayout.PropertyField(so.FindProperty("experienceCurve"), new GUIContent("成長曲線プリセット"));
            so.ApplyModifiedProperties();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("プリセット選択"))
                {
                    var menu = new GenericMenu();
                    foreach (string guid in AssetDatabase.FindAssets("t:PlayerExperienceCurve"))
                    {
                        string path = AssetDatabase.GUIDToAssetPath(guid);
                        var curve = AssetDatabase.LoadAssetAtPath<PlayerExperienceCurve>(path);
                        menu.AddItem(new GUIContent(curve.name), settings.ExperienceCurve == curve, () => Assign(settings, curve));
                    }
                    menu.ShowAsContext();
                }
                if (GUILayout.Button(settings.ExperienceCurve == null ? "現在の曲線をSOに保存…" : "曲線を複製して編集…")) SaveCopy(settings);
                using (new EditorGUI.DisabledScope(settings.ExperienceCurve == null))
                    if (GUILayout.Button("SOを選択", GUILayout.Width(85))) Selection.activeObject = settings.ExperienceCurve;
            }
        }
        if (settings.ExperienceCurve != null)
            EditorGUILayout.HelpBox("共有プリセットを編集中です。別パターンを作る場合は「曲線を複製して編集」を使ってください。", MessageType.None);
    }

    private static void Assign(PlayerProgressionSettings settings, PlayerExperienceCurve curve)
    {
        var so = new SerializedObject(settings);
        so.FindProperty("experienceCurve").objectReferenceValue = curve;
        so.ApplyModifiedProperties();
    }

    private static void SaveCopy(PlayerProgressionSettings settings)
    {
        string path = EditorUtility.SaveFilePanelInProject("成長曲線を保存", "ExperienceCurve_Custom", "asset", "新しいプリセットの保存先", "Assets/Datas/Player");
        if (string.IsNullOrEmpty(path)) return;
        if (AssetDatabase.LoadMainAssetAtPath(path) != null)
        { EditorUtility.DisplayDialog("成長曲線を保存", "別のファイル名を指定してください。", "OK"); return; }
        var curve = ScriptableObject.CreateInstance<PlayerExperienceCurve>();
        curve.name = Path.GetFileNameWithoutExtension(path);
        var so = new SerializedObject(curve);
        so.FindProperty("levelUpRequiredExp").floatValue = settings.LevelUpRequiredExp;
        so.FindProperty("levelUpRate").floatValue = settings.LevelUpRate;
        float[] values = settings.CopyLevelRequirements();
        SerializedProperty table = so.FindProperty("requiredExpByLevel");
        table.arraySize = values?.Length ?? 0;
        for (int i = 0; i < table.arraySize; i++) table.GetArrayElementAtIndex(i).floatValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.CreateAsset(curve, path);
        Assign(settings, curve);
        EditorGUIUtility.PingObject(curve);
    }
}

[CustomEditor(typeof(PlayerExperienceCurve))]
public sealed class PlayerExperienceCurveEditor : Editor
{
    private PlayerProgressionSettings preview;
    private readonly PlayerExperienceGraph graph = new PlayerExperienceGraph();

    private void OnEnable()
    {
        preview = CreateInstance<PlayerProgressionSettings>();
        preview.hideFlags = HideFlags.HideAndDontSave;
        var so = new SerializedObject(preview);
        so.FindProperty("experienceCurve").objectReferenceValue = target;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    private void OnDisable() { if (preview != null) DestroyImmediate(preview); }
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "levelUpRequiredExp", "levelUpRate");
        using (new EditorGUI.DisabledScope(((PlayerExperienceCurve)target).UsesLevelRequirements))
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("levelUpRequiredExp"), new GUIContent("初回必要EXP"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("levelUpRate"), new GUIContent("増加倍率"));
        }
        serializedObject.ApplyModifiedProperties();
        if (!((PlayerExperienceCurve)target).Validate(out string error)) EditorGUILayout.HelpBox(error, MessageType.Error);
        graph.Draw(preview, showPresetSelector: false);
    }
}

public sealed class PlayerExperienceCurveWindow : EditorWindow
{
    [SerializeField] private PlayerProgressionSettings settings;
    private PlayerProgressionSettings preview;
    private readonly PlayerExperienceGraph graph = new PlayerExperienceGraph();
    private Vector2 scroll;
    [MenuItem("Tools/Player/成長曲線エディター")]
    public static void Open() => Show(null);
    internal static void Show(PlayerProgressionSettings target)
    {
        var window = GetWindow<PlayerExperienceCurveWindow>("プレイヤー成長曲線");
        window.minSize = new Vector2(650, 450);
        if (target != null)
        {
            if (window.preview != null) DestroyImmediate(window.preview);
            if (!AssetDatabase.Contains(target))
            {
                window.preview = Instantiate(target);
                window.preview.hideFlags = HideFlags.HideAndDontSave;
                window.settings = window.preview;
            }
            else window.settings = target;
        }
        if (window.settings == null)
            window.settings = Selection.activeObject as PlayerProgressionSettings
                ?? AssetDatabase.LoadAssetAtPath<PlayerProgressionSettings>("Assets/Datas/Player/GameSceneProgressionSettings.asset");
    }
    private void OnInspectorUpdate() => Repaint();
    private void OnDisable() { if (preview != null) DestroyImmediate(preview); }
    private void OnGUI()
    {
        settings = (PlayerProgressionSettings)EditorGUILayout.ObjectField("レベル成長設定", settings, typeof(PlayerProgressionSettings), false);
        if (settings == null) return;
        using (var view = new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll = view.scrollPosition;
            graph.Draw(settings, graphHeight: Mathf.Clamp(position.height * 0.5f, 220, 500));
            if (GUILayout.Button("成長設定と曲線SOを保存"))
            {
                if (AssetDatabase.Contains(settings)) AssetDatabase.SaveAssetIfDirty(settings);
                if (settings.ExperienceCurve != null) AssetDatabase.SaveAssetIfDirty(settings.ExperienceCurve);
            }
        }
    }
}
