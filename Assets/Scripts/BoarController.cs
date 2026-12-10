using UnityEngine;

public class BoarController : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 2.5f;   // 移動速度
    [SerializeField] private float moveRange = 2.5f;   // 初期位置から左右に動く幅
    [SerializeField] private int startDirection = 1;   // 1: 右スタート, -1: 左スタート

    [Header("Stomp")]
    [SerializeField] private float bounceForce = 13f;  // 踏んだときの跳ね返り初速
    [SerializeField] private float stompMargin = 0.1f; // 踏み判定を少し甘くする余裕

    private Collider2D col;
    private float startX;
    private int direction;

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        startX = transform.position.x;
        direction = startDirection >= 0 ? 1 : -1;
        UpdateFacing();
    }

    private void Update()
    {
        // 左右往復移動
        transform.Translate(Vector2.right * (direction * moveSpeed * Time.deltaTime));

        float offset = transform.position.x - startX;
        if (offset >= moveRange && direction > 0)
        {
            direction = -1;
            UpdateFacing();
        }
        else if (offset <= -moveRange && direction < 0)
        {
            direction = 1;
            UpdateFacing();
        }
    }

    private void UpdateFacing()
    {
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * direction;
        transform.localScale = scale;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.TryGetComponent<PlayerMovement>(out var player)) return;

        // 条件1: プレイヤーが落下中であること
        if (!player.IsFalling) return;

        // 条件2: プレイヤーの足元がイノシシの中心（上半分）より上にあること
        float boarCenterY = col.bounds.center.y - stompMargin;
        if (player.BottomY < boarCenterY) return;

        // 踏みつけ成立
        player.StompBounce(bounceForce);
        Destroy(gameObject);
    }

    // シーンビューで移動範囲を確認できるようにする
    private void OnDrawGizmosSelected()
    {
        float centerX = Application.isPlaying ? startX : transform.position.x;
        Vector3 left = new Vector3(centerX - moveRange, transform.position.y, 0f);
        Vector3 right = new Vector3(centerX + moveRange, transform.position.y, 0f);

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(left, right);
    }
}