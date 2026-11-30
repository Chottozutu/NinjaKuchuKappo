using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;       // 追いかける対象（Player）
    [SerializeField] private float smoothTime = 0.15f; // 小さいほど、きびきび追う
    [SerializeField] private float yOffset = 1.5f;   // プレイヤーより少し上を映す
    [SerializeField] private bool followX = false;   // 縦コースなので、横は追わない

    private Vector3 velocity;

    private void LateUpdate()
    {
        if (target == null) return;

        float goalX = followX ? target.position.x : transform.position.x;
        Vector3 goal = new Vector3(goalX, target.position.y + yOffset, transform.position.z);

        transform.position = Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime);
    }
}