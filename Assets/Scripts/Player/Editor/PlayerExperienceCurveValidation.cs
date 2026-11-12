using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>プリセット切替・範囲外編集・実行時の独立性を一時SOで検証する。</summary>
public static class PlayerExperienceCurveValidation
{
    [MenuItem("Tools/Player/成長曲線プリセットを検証")]
    public static void Validate()
    {
        var settings = ScriptableObject.CreateInstance<PlayerProgressionSettings>();
        var curve = ScriptableObject.CreateInstance<PlayerExperienceCurve>();
        var alternate = ScriptableObject.CreateInstance<PlayerExperienceCurve>();
        PlayerProgressionSettings snapshot = null;
        int checks = 0;
        void Check(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); checks++; }
        try
        {
            Set(settings, "levelUpRequiredExp", 50f);
            Set(settings, "levelUpRate", 1.08f);
            Check(Math.Abs(settings.RequiredAtLevel(2) - 54) < 0.001, "旧設定の互換性");
            Set(settings, "experienceCurve", curve);
            Check(settings.LevelUpRequiredExp == 100 && Math.Abs(settings.RequiredAtLevel(2) - 110) < 0.001, "曲線SOの読取");
            Set(alternate, "levelUpRequiredExp", 60f);
            Set(settings, "experienceCurve", alternate);
            Check(settings.LevelUpRequiredExp == 60 && curve.FirstRequirement == 100, "曲線付け替え時に元SOを変更しない");
            Set(settings, "experienceCurve", curve);
            PlayerExperienceGraph.EnsureTable(settings, 50);
            float[] original = settings.CopyLevelRequirements();
            Check(original.Length == 50 && Math.Abs(original[1] - 110) < 0.001, "倍率式からの変換");
            PlayerExperienceGraph.EnsureTable(settings, 100);
            Check(settings.EditableLevelCount == 100 && settings.RequiredAtLevel(1) == 100
                && settings.RequiredAtLevel(100) == original[49], "範囲外まで自動延長して既存値を保つ");
            var so = new SerializedObject(curve);
            so.FindProperty("requiredExpByLevel").GetArrayElementAtIndex(99).floatValue = 5000;
            so.ApplyModifiedPropertiesWithoutUndo();
            Check(settings.RequiredAtLevel(100) == 5000, "延長した点を編集できる");
            snapshot = settings.CreateRuntimeCopy();
            PlayerExperienceGraph.SetTable(settings, new[] { 10f, 20f, 30f });
            Check(snapshot.RequiredAtLevel(100) == 5000 && snapshot.ExperienceCurve == null, "実行時スナップショットは共有曲線から独立");
            float[] copy = settings.CopyLevelRequirements(); copy[0] = 999;
            Check(settings.RequiredAtLevel(1) == 10, "配列コピーの独立性");
            Check(settings.RequiredForRange(1, 4) == 60, "ゲーム・区間合計の一致");
            var player = new PlayerProgression(settings);
            Check(player.AddExperience(30) == 2 && player.Level == 3 && player.RequiredExperience == 30, "実際のレベルアップに適用");
            foreach (string name in new[] { "Standard", "FastStart", "Linear", "LateChallenge" })
            {
                var preset = AssetDatabase.LoadAssetAtPath<PlayerExperienceCurve>("Assets/Datas/Player/ExperienceCurves/ExperienceCurve_" + name + ".asset");
                Check(preset != null && preset.Validate(out _), name + "プリセットの検証");
            }
        }
        finally
        {
            if (snapshot != null) Object.DestroyImmediate(snapshot);
            Object.DestroyImmediate(settings); Object.DestroyImmediate(curve); Object.DestroyImmediate(alternate);
        }
        Debug.Log($"PlayerExperienceCurveValidation: {checks} checks passed");
    }

    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target); so.FindProperty(field).objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo();
    }
    private static void Set(Object target, string field, float value)
    {
        var so = new SerializedObject(target); so.FindProperty(field).floatValue = value; so.ApplyModifiedPropertiesWithoutUndo();
    }
}
