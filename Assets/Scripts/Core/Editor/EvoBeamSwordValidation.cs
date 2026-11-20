using System;
using UnityEditor;
using UnityEngine;

/// <summary>進化先の接続、十字斬撃、突きクリップを実アセットから検証する。</summary>
public static class EvoBeamSwordValidation
{
    private const string DataFolder = "Assets/Datas/WeaponDatas/MainWepaonDatas/BeamSword/";

    [MenuItem("Tools/Validation/Evo BeamSword Assets")]
    public static void RunBatch()
    {
        WeaponData levelFive = Load<WeaponData>(DataFolder + "BeamSword_05.asset");
        WeaponData evolved = Load<WeaponData>(DataFolder + "BeamSword_Evo.asset");
        Require(levelFive.NextLevelData == evolved, "Lv5から進化先へ接続されていません");
        Require(evolved.NextLevelData == null, "進化武器の終端が不正です");
        Require(evolved.WeaponId == levelFive.WeaponId, "進化で武器IDが変わっています");
        var fire = new SerializedObject(evolved.FireModeData);
        Require(fire.FindProperty("offset").vector3Value == new Vector3(0f, 0f, 0.6f),
            "カメラ中央基準の元の発射オフセットと一致しません");
        var projectile = fire.FindProperty("prefab").objectReferenceValue as GameObject;
        Require(projectile != null, "進化用の発射Prefabがありません");
        var damage = projectile.GetComponent<BeamSwordProjectile>();
        Require(damage != null, "斬撃弾のダメージ処理がありません");
        var effects = new SerializedObject(damage).FindProperty("effectRoot").objectReferenceValue as Transform;
        Require(effects != null && effects.childCount == 2, "十字斬撃の描画ルートが不正です");
        Require(effects.GetComponentsInChildren<ParticleSystem>(true).Length == 2, "斬撃が2つありません");
        Require(effects.localPosition == Vector3.zero && effects.GetChild(0).localPosition == Vector3.zero &&
            effects.GetChild(1).localPosition == Vector3.zero, "十字の描画中心が弾の中心からずれています");
        Quaternion relative = effects.GetChild(1).localRotation * Quaternion.Inverse(effects.GetChild(0).localRotation);
        Require(Quaternion.Angle(relative, Quaternion.AngleAxis(90f, Vector3.forward)) < 0.1f,
            "斬撃が進行方向に対して90度交差していません");
        BoxCollider[] colliders = projectile.GetComponents<BoxCollider>();
        Require(colliders.Length == 2 && colliders[0].isTrigger && colliders[1].isTrigger,
            "十字の当たり判定がありません");
        foreach (BoxCollider collider in colliders)
            Require(Mathf.Abs(collider.center.x) < 0.001f && Mathf.Abs(collider.center.y) < 0.001f,
                "十字の当たり判定が照準の軸からずれています");
        Require(Mathf.Abs(colliders[0].size.x - colliders[1].size.y) < 0.001f &&
            Mathf.Abs(colliders[0].size.y - colliders[1].size.x) < 0.001f,
            "縦横の当たり判定の寸法が一致しません");
        var binding = new SerializedObject(projectile.GetComponent<DamageTargetBinding>());
        Require(binding.FindProperty("targetColliders").arraySize == 2, "両方の判定が登録されていません");

        GameObject model = UnityEngine.Object.Instantiate(evolved.WeaponModelPrefab);
        try
        {
            Require(model.GetComponent<WeaponSwingPresentation>() == null, "突きに振り抜き補正が残っています");
            var timing = new SerializedObject(model.GetComponent<WeaponAnimationTiming>());
            var thrust = timing.FindProperty("fireClip").objectReferenceValue as AnimationClip;
            Require(thrust != null && Array.Exists(model.GetComponent<Animator>().runtimeAnimatorController.animationClips,
                clip => clip == thrust), "突きクリップがAnimatorと再生速度設定で一致しません");
            thrust.SampleAnimation(model, 0f);
            Vector3 start = model.transform.localPosition;
            Quaternion forwardPose = Quaternion.Euler(0f, 90f, 0f);
            for (int frame = 0; frame <= 30; frame++)
            {
                thrust.SampleAnimation(model, thrust.length * frame / 30f);
                Vector3 position = model.transform.localPosition;
                Require(Mathf.Abs(position.x - start.x) < 0.001f && Mathf.Abs(position.y - start.y) < 0.001f,
                    "突きが上下または左右へずれています");
                Require(position.z >= start.z - 0.001f, "突きが後方へ引かれています");
                Require(Quaternion.Angle(model.transform.localRotation, forwardPose) < 0.1f,
                    "突きの途中で刀身が回転しています");
            }
            thrust.SampleAnimation(model, 0.05f);
            Require(model.transform.localPosition.z > start.z + 1.35f, "突きが素早く十分な距離まで伸びていません");
            Require(Quaternion.Angle(model.transform.localRotation, Quaternion.Euler(0f, 90f, 0f)) < 0.1f,
                "突きの刀身が前方を向いていません");
            thrust.SampleAnimation(model, thrust.length);
            Require(Vector3.Distance(model.transform.localPosition, start) < 0.001f, "突きの後に構えへ戻っていません");
            var idle = Load<AnimationClip>("Assets/Animations/Weapons/beansword/EvoBeamSwordIdle.anim");
            idle.SampleAnimation(model, 0f);
            Require(Quaternion.Angle(model.transform.localRotation, Quaternion.Euler(0f, 90f, -61.3f)) < 0.1f,
                "待機姿勢が元のBeamSwordの構えと一致しません");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(model);
        }
        Debug.Log("EVO_BEAMSWORD_PASS: カメラ中央基準の発射設定、十字の描画中心・判定、前後のみの突き31点、回転固定を検証しました");
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        Require(asset != null, "アセットを読み込めません: " + path);
        return asset;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
