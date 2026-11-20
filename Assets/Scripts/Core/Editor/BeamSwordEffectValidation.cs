using System;
using UnityEditor;
using UnityEngine;

/// <summary>Fireクリップと実際の武器発射経路を使う刀身演出の検証。</summary>
[InitializeOnLoad]
public static class BeamSwordEffectValidation
{
    private const string PendingKey = "BeamSwordEffectValidation.Pending";
    private const string Folder = "Assets/Animations/Weapons/beansword/";
    private static Weapon weapon;
    private static WeaponBeamSwordEffect effect;
    private static Transform blade;
    private static ParticleSystem particles;
    private static Renderer bladeRenderer;
    private static float baselineLength;
    private static Vector3 baselinePosition;
    private static Vector3 baselineParticleScale;
    private static Color baselineEmission;
    private static float expectedLength;
    private static float expectedEmission;
    private static float phaseStart;
    private static int phase;
    private static int firedCount;
    private static bool ownsPlay;
    private static WeaponController controller;
    private static bool controllerWasEnabled;

    static BeamSwordEffectValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                ownsPlay = true;
                StartCheck();
            }
        };
    }

    [MenuItem("Tools/Validation/Bind BeamSword Swing Curves")]
    public static void BindCurves()
    {
        var binding = EditorCurveBinding.FloatCurve("", typeof(WeaponBeamSwordEffect), "swingStrength");
        foreach (string name in new[] { "BeamSwordFire", "BeamSwordFireRight", "BeamSwordIdle", "BeamSwordReload" })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + name + ".anim");
            if (clip == null) throw new Exception("クリップが見つかりません: " + name);
            float length = Mathf.Max(clip.length, 0.01f);
            bool firing = name.StartsWith("BeamSwordFire", StringComparison.Ordinal);
            AnimationCurve curve = firing
                ? new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(length * 0.12f, 1f), new Keyframe(length * 0.72f, 1f), new Keyframe(length, 0f))
                : new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(length, 0f));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
        }
        Debug.Log("BEAMSWORD_CURVES_BOUND: 左右のFireとIdle/Reloadに刀身演出カーブを設定しました");
    }

    [MenuItem("Tools/Validation/BeamSword Effects")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            ownsPlay = false;
            StartCheck();
        }
        else
        {
            BindCurves();
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }
    }

    private static void StartCheck()
    {
        try
        {
            foreach (Weapon candidate in UnityEngine.Object.FindObjectsByType<Weapon>(FindObjectsSortMode.None))
            {
                var candidateEffect = candidate.WeaponView.GetComponentInChildren<WeaponBeamSwordEffect>(true);
                if (candidateEffect == null) continue;
                weapon = candidate;
                effect = candidateEffect;
                break;
            }
            if (weapon == null) throw new Exception("ゲーム中に装備されたBeamSwordが見つかりません");
            controller = weapon.GetComponent<WeaponController>();
            if (controller != null)
            {
                controllerWasEnabled = controller.enabled;
                controller.enabled = false;
            }
            var settings = new SerializedObject(effect);
            blade = settings.FindProperty("bladeRoot").objectReferenceValue as Transform;
            if (blade == null) throw new Exception("表示中の刀身参照が未設定です");
            bladeRenderer = blade.GetComponent<Renderer>();
            particles = blade.GetComponentInChildren<ParticleSystem>(true);
            expectedLength = settings.FindProperty("swingLengthMultiplier").floatValue;
            expectedEmission = settings.FindProperty("swingEmissionMultiplier").floatValue;
            baselineLength = blade.localScale.z;
            baselinePosition = blade.localPosition;
            baselineParticleScale = particles.transform.localScale;
            baselineEmission = bladeRenderer.sharedMaterial.GetColor("_EmissionColor");
            weapon.Fired += OnFired;
            firedCount = 0;
            phase = 0;
            phaseStart = Time.time;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }
        catch (Exception exception) { Finish(exception); }
    }

    private static void OnFired(Weapon source) { firedCount++; }

    private static void Attack()
    {
        weapon.Reload();
        weapon.StateMachine.ChangeState<WeaponIdleState>();
        int before = firedCount;
        weapon.StateMachine.OnFire();
        weapon.StateMachine.Update(true);
        if (firedCount != before + 1) throw new Exception("武器の実発射イベントが発生しませんでした");
        phaseStart = Time.time;
    }

    private static void CheckWeakening()
    {
        float strength = new SerializedObject(effect).FindProperty("swingStrength").floatValue;
        var properties = new MaterialPropertyBlock();
        bladeRenderer.GetPropertyBlock(properties);
        float length = blade.localScale.z / baselineLength;
        float glowSize = particles.transform.localScale.x / baselineParticleScale.x;
        float emission = properties.GetColor("_EmissionColor").g / baselineEmission.g;
        Debug.Log($"BEAMSWORD_ATTACK_CHECK shot={firedCount} strength={strength:F3} length={length:F3} glowSize={glowSize:F3} emission={emission:F3} weapon={weapon.name}");
        if (strength < 0.9f || Mathf.Abs(length - expectedLength) > 0.03f || Mathf.Abs(glowSize - expectedLength) > 0.03f || Mathf.Abs(emission - expectedEmission) > 0.03f)
            throw new Exception("実際の攻撃と刀身の変化が連動していません");
    }

    private static void CheckRestored()
    {
        var properties = new MaterialPropertyBlock();
        bladeRenderer.GetPropertyBlock(properties);
        if (Mathf.Abs(blade.localScale.z / baselineLength - 1f) > 0.02f || Vector3.Distance(blade.localPosition, baselinePosition) > 0.02f ||
            Vector3.Distance(particles.transform.localScale, baselineParticleScale) > 0.001f || Mathf.Abs(properties.GetColor("_EmissionColor").g / baselineEmission.g - 1f) > 0.02f)
            throw new Exception("攻撃後の刀身が復元されていません");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || effect == null) { Finish(null); return; }
        try
        {
            if (phase == 0 && Time.time >= phaseStart + 0.2f) { Attack(); phase = 1; }
            else if (phase == 1 || phase == 3)
            {
                // Editor.updateと描画更新の順序を仮定せず、クリップと描画が揃ったフレームを測る。
                float strength = new SerializedObject(effect).FindProperty("swingStrength").floatValue;
                if (strength >= 0.98f && Mathf.Abs(blade.localScale.z / baselineLength - expectedLength) < 0.03f)
                {
                    CheckWeakening();
                    phase++;
                }
                else if (Time.time > phaseStart + weapon.WeaponData.FireInterval * 5f + 1f)
                    throw new Exception("攻撃クリップの短縮・減光が発生しませんでした");
            }
            else if ((phase == 2 || phase == 4) && Time.time >= phaseStart + Mathf.Max(0.45f, weapon.WeaponData.FireInterval * 3f))
            {
                CheckRestored();
                if (phase == 2) { Attack(); phase = 3; }
                else
                {
                    Debug.Log("BEAMSWORD_ATTACK_PASS: ゲーム中の武器の実攻撃2回、Fireカーブ、刀身・発光粒子の短縮、減光、復元を検証しました");
                    Finish(null);
                }
            }
        }
        catch (Exception exception) { Finish(exception); }
    }

    private static void Finish(Exception exception)
    {
        EditorApplication.update -= Tick;
        if (weapon != null) weapon.Fired -= OnFired;
        if (controller != null) controller.enabled = controllerWasEnabled;
        weapon = null;
        if (exception != null) Debug.LogException(exception);
        if (ownsPlay) EditorApplication.ExitPlaymode();
    }
}
