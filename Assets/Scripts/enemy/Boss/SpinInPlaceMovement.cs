using UnityEngine;

/// <summary>水平移動を止め、その場でワールドのY軸を中心に回転する。</summary>
[CreateAssetMenu(menuName = "Enemy/Movement/Spin In Place")]
public sealed class SpinInPlaceMovement : MovementPattern
{
    [SerializeField, Tooltip("Y軸まわりの回転速度（度/秒）。負の値で逆回転")]
    private float degreesPerSecond = 180f;

    public override void Move(Rigidbody rb, Transform self, Transform target, Vector3 targetPosition, int steps)
    {
        if (!rb.isKinematic)
        {
            float verticalSpeed = rb.useGravity ? rb.linearVelocity.y : 0f;
            rb.linearVelocity = new Vector3(0f, verticalSpeed, 0f);
            rb.angularVelocity = Vector3.zero;
        }

        float yaw = rb.rotation.eulerAngles.y + degreesPerSecond * Time.fixedDeltaTime * steps;
        rb.MoveRotation(Quaternion.Euler(0f, yaw, 0f));
    }
}
