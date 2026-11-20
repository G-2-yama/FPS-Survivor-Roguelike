using UnityEngine;

/// <summary>振り抜き時の柄を画面中央付近へ寄せ、保持側にわずかに残す。</summary>
[RequireComponent(typeof(Animator))]
public sealed class WeaponSwingPresentation : MonoBehaviour
{
    [SerializeField, Min(0f), Tooltip("振り抜いた柄をカメラ中央から保持側に残す距離")]
    private float finishSideOffset = 0.12f;
    [SerializeField] private AnimationClip sourceFireClip;
    [SerializeField] private AnimationClip rightHandFireClip;

    private static readonly int MeleeFireTag = Animator.StringToHash("MeleeFire");
    private Animator animator;
    private Transform cameraTransform;
    private float holdingSide;
    private AnimatorOverrideController handedController;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        Camera viewCamera = GetComponentInParent<Camera>();
        if (viewCamera == null)
            return;

        cameraTransform = viewCamera.transform;
        // アニメーション中の位置ではなく、装備スロットの位置で保持側を決める。
        Transform holder = transform.parent != null ? transform.parent : transform;
        holdingSide = cameraTransform.InverseTransformPoint(holder.position).x < 0f ? -1f : 1f;
        if (holdingSide > 0f && sourceFireClip != null && rightHandFireClip != null && animator.runtimeAnimatorController != null)
        {
            // 保持側ごとに固定する。攻撃するたびに向きを切り替えることはしない。
            handedController = new AnimatorOverrideController(animator.runtimeAnimatorController);
            handedController[sourceFireClip] = rightHandFireClip;
            animator.runtimeAnimatorController = handedController;
        }
    }

    private void OnDestroy()
    {
        if (handedController != null)
            Destroy(handedController);
    }

    private void LateUpdate()
    {
        if (cameraTransform == null)
            return;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.tagHash != MeleeFireTag)
            return;

        float weight = GetFollowThroughWeight(state.normalizedTime);
        if (weight <= 0f)
            return;

        // Animatorの奥行きと高さを保ったまま、柄だけを画面中央付近へ運ぶ。
        Vector3 viewPosition = cameraTransform.InverseTransformPoint(transform.position);
        viewPosition.x = Mathf.Lerp(viewPosition.x, holdingSide * finishSideOffset, weight);
        transform.position = cameraTransform.TransformPoint(viewPosition);
    }

    internal static float GetFollowThroughWeight(float progress)
    {
        // 構え→大きく振り抜く→中央付近で余韻→元の構え、の順で補正する。
        if (progress < 0.24f || progress >= 1f)
            return 0f;
        if (progress < 0.6f)
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.6f, progress));
        if (progress <= 0.76f)
            return 1f;
        return Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.76f, 1f, progress));
    }
}
