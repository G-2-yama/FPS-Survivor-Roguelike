using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

/// <summary>プレイヤー設定SOに数値検証の説明を表示する</summary>
[CustomEditor(typeof(PlayerSettingsAsset), true)]
public sealed class PlayerSettingsAssetEditor : Editor
{
    private readonly PlayerExperienceGraph experienceGraph = new PlayerExperienceGraph();

    /// <summary>設定項目と不正な設定の日本語説明を描画する</summary>
    public override void OnInspectorGUI()
    {
        if (target is PlayerProgressionSettings settings)
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "levelUpRequiredExp", "levelUpRate", "experienceCurve");
            if (settings.ExperienceCurve == null)
            using (new EditorGUI.DisabledScope(settings.UsesLevelRequirements))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("levelUpRequiredExp"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("levelUpRate"));
            }
            serializedObject.ApplyModifiedProperties();
        }
        else DrawDefaultInspector();
        if (!((PlayerSettingsAsset)target).Validate(out string error))
            EditorGUILayout.HelpBox(error, MessageType.Error);
        if (target is PlayerProgressionSettings progression)
            experienceGraph.Draw(progression);
    }
}

/// <summary>レベル別の必要EXPを可視化・編集する。表示操作は設定アセットに保存しない</summary>
internal sealed class PlayerExperienceGraph
{
    private int firstLevel;
    private int levelCount = 50;
    private int selectedLevel;
    private int rangeStartLevel;
    private int rangeTargetLevel;
    private double verticalMinimum;
    private double verticalMaximum;
    private double dragMinimum;
    private Vector2 panStart;
    private int panFirstLevel;
    private double panMinimum, panMaximum;
    private bool panning;
    private double dragMaximum;
    private int dragIndex = -1;
    private int dragUndoGroup;
    private int dragControl;
    private readonly HashSet<int> selectedLevels = new HashSet<int>();
    private readonly Dictionary<int, float> dragValues = new Dictionary<int, float>();
    private float dragStartY;
    private double dragValueOffset;
    private int selectionTarget;
    private static readonly Color CurveColor = new Color(0.25f, 0.8f, 1f);

    public void Draw(PlayerProgressionSettings settings, int currentLevel = -1, bool editable = true, float graphHeight = 190f, bool showPresetSelector = true)
    {
        if (settings == null) return;
        if (showPresetSelector) PlayerExperienceCurveGUI.DrawSelector(settings, editable);
        if (!settings.Validate(out string validationError)) { EditorGUILayout.HelpBox(validationError, MessageType.Error); return; }
        if (selectionTarget != DataTarget(settings).GetInstanceID())
        {
            selectedLevels.Clear();
            selectionTarget = DataTarget(settings).GetInstanceID();
            firstLevel = settings.InitialLevel;
            selectedLevel = firstLevel;
            verticalMinimum = verticalMaximum = 0;
        }
        selectedLevels.RemoveWhere(level => level < settings.InitialLevel
            || (long)level - settings.InitialLevel >= 10000);
        if (firstLevel == 0) firstLevel = settings.InitialLevel;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("必要経験値の推移", EditorStyles.boldLabel);
        if (settings.InitialLevel == int.MaxValue)
        {
            EditorGUILayout.HelpBox("初期レベルが整数の上限のため、次のレベルはありません。", MessageType.Info);
            return;
        }
        EditorGUILayout.LabelField("横軸：レベル / 縦軸：次のレベルに必要な経験値", EditorStyles.miniLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("全点を表示"))
            {
                firstLevel = settings.InitialLevel;
                levelCount = Mathf.Max(2, settings.EditableLevelCount > 0 ? settings.EditableLevelCount : 50);
                verticalMinimum = verticalMaximum = 0;
            }
            if (GUILayout.Button("表示範囲に縦軸を合わせる")) verticalMinimum = verticalMaximum = 0;
            using (new EditorGUI.DisabledScope(!editable))
                if (GUILayout.Button("大きな画面で編集")) PlayerExperienceCurveWindow.Show(settings);
        }
        firstLevel = Mathf.Clamp(EditorGUILayout.IntField("表示開始レベル", firstLevel),
            settings.InitialLevel, int.MaxValue - 1);
        int maximumCount = (int)System.Math.Min(10000L, (long)int.MaxValue - firstLevel);
        levelCount = EditorGUILayout.IntSlider("表示レベル数", Mathf.Min(levelCount, maximumCount),
            Mathf.Min(2, maximumCount), maximumCount);
        int lastLevel = firstLevel + levelCount - 1;
        DrawEditingControls(settings, lastLevel, editable);
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("表示範囲を全選択"))
                {
                    selectedLevels.Clear();
                    for (int level = firstLevel; level <= lastLevel; level++)
                        if ((long)level - settings.InitialLevel < 10000) selectedLevels.Add(level);
                }
                if (GUILayout.Button("選択を解除")) selectedLevels.Clear();
            }
            EditorGUILayout.LabelField($"選択中：{selectedLevels.Count}点", EditorStyles.miniLabel);
        }
        double maxExperience = 1d;
        for (int i = 0; i < levelCount; i++)
            maxExperience = System.Math.Max(maxExperience, RequiredExperience(settings, firstLevel + i));
        verticalMinimum = EditorGUILayout.DoubleField("縦軸下限", verticalMinimum);
        if (double.IsNaN(verticalMinimum) || double.IsInfinity(verticalMinimum) || verticalMinimum < 0) verticalMinimum = 0;
        verticalMaximum = EditorGUILayout.DoubleField("縦軸上限（0で自動）", verticalMaximum);
        if (double.IsNaN(verticalMaximum) || double.IsInfinity(verticalMaximum) || verticalMaximum < 0d)
            verticalMaximum = 0d;
        maxExperience = dragIndex >= 0 ? dragMaximum
            : verticalMaximum > verticalMinimum ? verticalMaximum : System.Math.Max(verticalMinimum + 1, maxExperience * 1.15d);
        double minExperience = dragIndex >= 0 ? dragMinimum : verticalMinimum;

        Rect area = GUILayoutUtility.GetRect(0f, graphHeight, GUILayout.ExpandWidth(true));
        Rect plot = new Rect(area.x + 66f, area.y + 8f,
            Mathf.Max(1f, area.width - 78f), area.height - 34f);
        selectedLevel = Mathf.Clamp(selectedLevel, settings.InitialLevel, int.MaxValue - 1);
        HandleNavigation(plot, minExperience, maxExperience, settings.InitialLevel);
        HandleVertices(settings, plot, minExperience, maxExperience, editable);

        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(plot, EditorGUIUtility.isProSkin
                ? new Color(0.12f, 0.12f, 0.12f) : new Color(0.9f, 0.9f, 0.9f));
            Handles.BeginGUI();
            Color previousColor = Handles.color;
            try
            {
                Handles.color = new Color(0.5f, 0.5f, 0.5f, 0.35f);
                for (int i = 0; i <= 4; i++)
                {
                    float y = plot.yMax - plot.height * i / 4f;
                    Handles.DrawLine(new Vector3(plot.x, y), new Vector3(plot.xMax, y));
                    GUI.Label(new Rect(area.x, y - 8f, 63f, 18f),
                        Format(minExperience + (maxExperience - minExperience) * i / 4d), EditorStyles.miniLabel);
                }
                var points = new Vector3[levelCount];
                for (int i = 0; i < levelCount; i++)
                    points[i] = Point(plot, i, levelCount, Normalize(RequiredExperience(settings, firstLevel + i), minExperience, maxExperience));
                Handles.color = CurveColor;
                if (points.Length > 1) Handles.DrawAAPolyLine(2f, points);
                for (int i = 0; i < points.Length; i++)
                {
                    bool selected = selectedLevels.Contains(firstLevel + i);
                    float size = selected ? 7f : 4f;
                    EditorGUI.DrawRect(new Rect(points[i].x - size / 2f, points[i].y - size / 2f, size, size),
                        selected ? new Color(1f, 0.55f, 0.2f) : CurveColor);
                }

                if (currentLevel >= firstLevel && currentLevel <= lastLevel)
                {
                    float x = points[currentLevel - firstLevel].x;
                    Handles.color = new Color(1f, 0.75f, 0.25f);
                    Handles.DrawLine(new Vector3(x, plot.y), new Vector3(x, plot.yMax));
                }
                if (selectedLevel >= firstLevel && selectedLevel <= lastLevel)
                {
                    Vector3 selectedPoint = points[selectedLevel - firstLevel];
                    EditorGUI.DrawRect(new Rect(selectedPoint.x - 3f, selectedPoint.y - 3f, 6f, 6f), CurveColor);
                }
            }
            finally
            {
                Handles.color = previousColor;
                Handles.EndGUI();
            }
            GUI.Label(new Rect(plot.x, plot.yMax + 3f, 100f, 18f), $"Lv {firstLevel}", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.xMax - 100f, plot.yMax + 3f, 100f, 18f),
                $"Lv {lastLevel}", new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperRight });
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            selectedLevel = Mathf.Clamp(EditorGUILayout.IntField("確認・編集するレベル", selectedLevel), settings.InitialLevel, int.MaxValue - 1);
            if (GUILayout.Button("このレベルへ移動", GUILayout.Width(130)))
            {
                firstLevel = Mathf.Max(settings.InitialLevel, selectedLevel - levelCount / 2);
                verticalMinimum = verticalMaximum = 0;
            }
        }
        EditorGUILayout.LabelField($"Lv {selectedLevel} → {selectedLevel + 1}",
            $"{Format(RequiredExperience(settings, selectedLevel))} EXP");
        if ((long)selectedLevel - settings.InitialLevel < 10000)
        {
            using (new EditorGUI.DisabledScope(!editable))
            {
                EditorGUI.BeginChangeCheck();
                float value = EditorGUILayout.FloatField("選択レベルの必要EXP", (float)RequiredExperience(settings, selectedLevel));
                if (EditorGUI.EndChangeCheck() && !float.IsNaN(value) && !float.IsInfinity(value))
                    SetRequirement(settings, selectedLevel, Mathf.Max(1f, value));
            }
        }
        DrawRangeTotal(settings);
        if (currentLevel >= 0)
            EditorGUILayout.LabelField("現在のレベル（黄色線）", $"Lv {currentLevel}");
        else if (Application.isPlaying)
            EditorGUILayout.HelpBox("設定アセットのプレビューです。変更は次回のプレイ開始時に反映されます。", MessageType.Info);
        EditorGUILayout.HelpBox(settings.UsesLevelRequirements
            ? editable ? "点を上下にドラッグして編集。範囲外の点はデータを自動延長します。Shift+クリックで複数選択。Ctrl+ホイールで横軸拡大、Alt+ホイールで縦軸拡大、中ボタンドラッグで移動。Ctrl+Zで元に戻せます。"
                : "Play開始時の設定を表示しています。実行中のグラフは読み取り専用です。"
            : "現在は倍率式です。点をドラッグするか数値を変更すると表示範囲までレベル別データへ変換します。Ctrl+ホイールで横軸拡大、Alt+ホイールで縦軸拡大、中ボタンで移動。", MessageType.None);
    }

    private void DrawEditingControls(PlayerProgressionSettings settings, int lastLevel, bool editable)
    {
        // 倍率式→表への変換中もコントロールの数と配置を保ち、ドラッグを途切れさせない。
        using (new EditorGUI.DisabledScope(!editable))
        {
            int maxCount = (int)System.Math.Min(10000L, (long)int.MaxValue - settings.InitialLevel);
            int current = settings.UsesLevelRequirements ? settings.EditableLevelCount
                : (int)System.Math.Min(maxCount, (long)lastLevel - settings.InitialLevel + 1);
            int count = Mathf.Clamp(EditorGUILayout.DelayedIntField("編集するレベル数", current), 1, maxCount);
            if (count != current)
            {
                var values = new float[count];
                for (int i = 0; i < count; i++) values[i] = (float)RequiredExperience(settings, settings.InitialLevel + i);
                SetTable(settings, values);
            }
            if (GUILayout.Button(settings.UsesLevelRequirements ? "倍率式に戻す（編集データを解除）" : "倍率式から編集用データを作成"))
            {
                if (settings.UsesLevelRequirements) SetTable(settings, new float[0]);
                else EnsureTable(settings, current);
            }
        }
        EditorGUILayout.HelpBox("編集データ外の点もそのまま操作できます。変更時に自動延長します。レベル別データの末尾以降は最後の必要EXPで一定です。", MessageType.None);
    }

    private void HandleVertices(PlayerProgressionSettings settings, Rect plot, double minimumView, double maximum, bool editable)
    {
        int control = GUIUtility.GetControlID(FocusType.Passive);
        Event evt = Event.current;
        if (evt.type == EventType.MouseDown && evt.button == 0
            && new Rect(plot.x - 6f, plot.y - 6f, plot.width + 12f, plot.height + 12f).Contains(evt.mousePosition))
        {
            float nearestDistance = 100f;
            int nearest = -1;
            for (int i = 0; i < levelCount; i++)
            {
                Vector3 point = Point(plot, i, levelCount, Normalize(RequiredExperience(settings, firstLevel + i), minimumView, maximum));
                float distance = ((Vector2)point - evt.mousePosition).sqrMagnitude;
                if (distance < nearestDistance) { nearestDistance = distance; nearest = i; }
            }
            if (nearest < 0) return;
            selectedLevel = firstLevel + nearest;
            if (editable && (long)selectedLevel - settings.InitialLevel < 10000)
            {
                if (evt.shift)
                {
                    if (!selectedLevels.Add(selectedLevel))
                    {
                        selectedLevels.Remove(selectedLevel);
                        GUI.changed = true;
                        evt.Use();
                        return;
                    }
                }
                else if (!selectedLevels.Contains(selectedLevel))
                {
                    selectedLevels.Clear();
                    selectedLevels.Add(selectedLevel);
                }
                dragControl = GUIUtility.hotControl = control;
                dragIndex = selectedLevel;
                dragMaximum = maximum;
                dragMinimum = minimumView;
                dragStartY = evt.mousePosition.y;
                double grabbedValue = settings.RequiredAtLevel(selectedLevel);
                dragValueOffset = System.Math.Max(minimumView, System.Math.Min(maximum, grabbedValue)) - grabbedValue;
                dragValues.Clear();
                foreach (int level in selectedLevels)
                    dragValues.Add(level, (float)RequiredExperience(settings, level));
                Undo.IncrementCurrentGroup();
                dragUndoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("選択した必要EXPの点を移動");
            }
            GUI.changed = true;
            evt.Use();
        }
        else if (GUIUtility.hotControl == dragControl && dragIndex >= 0)
        {
            if (evt.type == EventType.MouseDrag)
            {
                long requiredCount = (long)firstLevel + levelCount - settings.InitialLevel;
                foreach (int level in dragValues.Keys) requiredCount = System.Math.Max(requiredCount, (long)level - settings.InitialLevel + 1);
                EnsureTable(settings, (int)System.Math.Min(10000L, requiredCount));
                double delta = (dragStartY - evt.mousePosition.y) / plot.height * (dragMaximum - dragMinimum) + dragValueOffset;
                double minimum = float.MaxValue;
                double maximumValue = 1d;
                foreach (float value in dragValues.Values)
                {
                    minimum = System.Math.Min(minimum, value);
                    maximumValue = System.Math.Max(maximumValue, value);
                }
                delta = System.Math.Max(1d - minimum, System.Math.Min(float.MaxValue - maximumValue, delta));
                var serialized = new SerializedObject(DataTarget(settings));
                serialized.Update();
                SerializedProperty table = serialized.FindProperty("requiredExpByLevel");
                foreach (var pair in dragValues)
                    table.GetArrayElementAtIndex(pair.Key - settings.InitialLevel).floatValue = (float)(pair.Value + delta);
                serialized.ApplyModifiedProperties();
                GUI.changed = true;
                evt.Use();
            }
            else if (evt.type == EventType.MouseUp || evt.type == EventType.Ignore)
            {
                GUIUtility.hotControl = 0;
                dragIndex = -1;
                dragValues.Clear();
                Undo.CollapseUndoOperations(dragUndoGroup);
                evt.Use();
            }
        }
    }

    internal static UnityEngine.Object DataTarget(PlayerProgressionSettings settings) =>
        settings.ExperienceCurve != null ? (UnityEngine.Object)settings.ExperienceCurve : settings;

    /// <summary>未作成・範囲外のレベルも編集できるよう、評価済みの値を保ったまま延長する。</summary>
    internal static void EnsureTable(PlayerProgressionSettings settings, int count)
    {
        count = (int)System.Math.Min(System.Math.Min(10000, count), (long)int.MaxValue - settings.InitialLevel);
        if (count <= settings.EditableLevelCount) return;
        var values = new float[count];
        for (int i = 0; i < count; i++) values[i] = (float)RequiredExperience(settings, settings.InitialLevel + i);
        SetTable(settings, values);
    }

    private void HandleNavigation(Rect plot, double minimum, double maximum, int initialLevel)
    {
        Event evt = Event.current;
        int control = GUIUtility.GetControlID(FocusType.Passive);
        if (plot.Contains(evt.mousePosition) && evt.type == EventType.ScrollWheel && (evt.control || evt.alt || evt.shift))
        {
            if (evt.alt)
            {
                double anchor = minimum + (plot.yMax - evt.mousePosition.y) / plot.height * (maximum - minimum);
                double range = System.Math.Max(0.001, System.Math.Min(float.MaxValue, (maximum - minimum) * System.Math.Exp(evt.delta.y * 0.12)));
                verticalMinimum = System.Math.Max(0, anchor - range * (plot.yMax - evt.mousePosition.y) / plot.height);
                verticalMaximum = verticalMinimum + range;
            }
            else if (evt.control)
            {
                double fraction = (evt.mousePosition.x - plot.x) / plot.width;
                double anchor = firstLevel + fraction * (levelCount - 1);
                levelCount = Mathf.Clamp(Mathf.RoundToInt(levelCount * Mathf.Exp(evt.delta.y * 0.12f)), 2, 10000);
                firstLevel = (int)System.Math.Max(initialLevel, System.Math.Min(int.MaxValue - (long)levelCount, System.Math.Round(anchor - fraction * (levelCount - 1))));
            }
            else firstLevel = (int)System.Math.Max(initialLevel, System.Math.Min(int.MaxValue - (long)levelCount, firstLevel + (long)System.Math.Round(evt.delta.y * System.Math.Max(1, levelCount / 10f))));
            GUI.changed = true;
            evt.Use();
        }
        if (plot.Contains(evt.mousePosition) && evt.type == EventType.MouseDown && evt.button == 2)
        {
            panning = true;
            panStart = evt.mousePosition;
            panFirstLevel = firstLevel;
            panMinimum = minimum; panMaximum = maximum;
            GUIUtility.hotControl = control;
            evt.Use();
        }
        if (!panning || GUIUtility.hotControl != control) return;
        if (evt.type == EventType.MouseDrag)
        {
            Vector2 delta = evt.mousePosition - panStart;
            firstLevel = (int)System.Math.Max(initialLevel, System.Math.Min(int.MaxValue - (long)levelCount,
                panFirstLevel - System.Math.Round(delta.x / plot.width * (levelCount - 1))));
            verticalMinimum = System.Math.Max(0, panMinimum + delta.y / plot.height * (panMaximum - panMinimum));
            verticalMaximum = verticalMinimum + panMaximum - panMinimum;
            GUI.changed = true;
            evt.Use();
        }
        else if (evt.type == EventType.MouseUp || evt.type == EventType.Ignore)
        {
            panning = false;
            GUIUtility.hotControl = 0;
            evt.Use();
        }
    }

    private static double Normalize(double value, double minimum, double maximum) =>
        System.Math.Max(0, System.Math.Min(1, (value - minimum) / (maximum - minimum)));

    private void SetRequirement(PlayerProgressionSettings settings, int level, float value)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        EnsureTable(settings, (int)System.Math.Min(10000L, System.Math.Max((long)level + 1, (long)firstLevel + levelCount) - settings.InitialLevel));
        var serialized = new SerializedObject(DataTarget(settings));
        serialized.Update();
        serialized.FindProperty("requiredExpByLevel").GetArrayElementAtIndex(level - settings.InitialLevel).floatValue = value;
        serialized.ApplyModifiedProperties();
        Undo.SetCurrentGroupName("必要EXPを編集");
        Undo.CollapseUndoOperations(group);
    }

    internal static void SetTable(PlayerProgressionSettings settings, float[] values)
    {
        var serialized = new SerializedObject(DataTarget(settings));
        serialized.Update();
        SerializedProperty table = serialized.FindProperty("requiredExpByLevel");
        table.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) table.GetArrayElementAtIndex(i).floatValue = values[i];
        serialized.ApplyModifiedProperties();
    }

    /// <summary>開始レベルの経験値0から到達レベルまでの合計を表示する</summary>
    private void DrawRangeTotal(PlayerProgressionSettings settings)
    {
        if (rangeStartLevel == 0)
        {
            rangeStartLevel = settings.InitialLevel;
            rangeTargetLevel = (int)System.Math.Min(int.MaxValue, (long)rangeStartLevel + 49);
        }
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("区間の累計必要EXP", EditorStyles.boldLabel);
        rangeStartLevel = Mathf.Clamp(EditorGUILayout.IntField("開始レベル", rangeStartLevel),
            settings.InitialLevel, int.MaxValue);
        rangeTargetLevel = Mathf.Clamp(EditorGUILayout.IntField("到達レベル", rangeTargetLevel),
            rangeStartLevel, int.MaxValue);
        double total = RequiredForRange(settings, rangeStartLevel, rangeTargetLevel);
        string totalText = double.IsInfinity(total) ? "計算可能な範囲を超えています" : total.ToString("G10") + " EXP";
        EditorGUILayout.LabelField($"Lv {rangeStartLevel} → {rangeTargetLevel} の合計", totalText);
        EditorGUILayout.LabelField("開始レベルの経験値0から計算（現在の所持EXPは差し引きません）", EditorStyles.wordWrappedMiniLabel);
    }

    // 実際のレベルアップと同じ設定で、到達レベル直前までを合計する。
    internal static double RequiredForRange(PlayerProgressionSettings settings, int startLevel, int targetLevel)
    {
        return settings.RequiredForRange(startLevel, targetLevel);
    }

    private static Vector3 Point(Rect plot, int index, int count, double normalizedExperience) =>
        new Vector3(plot.x + plot.width * index / Mathf.Max(1, count - 1),
            plot.yMax - plot.height * (float)normalizedExperience);

    // ゲーム本体と同じ設定を評価し、描画可能なfloat範囲に収める。
    private static double RequiredExperience(PlayerProgressionSettings settings, int level) =>
        System.Math.Min(float.MaxValue, settings.RequiredAtLevel(level));

    private static string Format(double value) => value >= 1000000d ? value.ToString("0.##E+0") : value.ToString("0.##");
}
