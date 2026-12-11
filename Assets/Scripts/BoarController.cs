using UnityEngine;

public class BoarController : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 2.5f;         // 移動速度（0にすると最初から待機）
    [SerializeField] private int startDirection = 1;         // 1: 右向き, -1: 左向き

    [Header("Ground & Wall Detection")]
    [SerializeField] private LayerMask groundLayer;          // 足場のレイヤー（Ground を指定）
    [SerializeField] private float edgeForwardOffset = 0.1f; // 体の端からどれだけ前方を調べるか
    [SerializeField] private float groundRayLength = 0.5f;   // 足元へ向けて飛ばすレイの長さ
    [SerializeField] private float wallRayLength = 0.15f;    // 正面の壁を検知するレイの長さ

    [Header("Stomp & Stun")]
    [SerializeField] private float bounceForce = 13f;        // 踏んだときの跳ね返り初速
    [SerializeField] private float stompMargin = 0.1f;       // 踏み判定を少し甘くする余裕
    [SerializeField] private float stunDuration = 5f;        // プレイヤーが着地してから復活するまでの秒数

    [Header("Stun Visual")]
    [SerializeField, Range(0.1f, 1f)] private float stunnedAlpha = 0.45f;   // 気絶中の透明度
    [SerializeField, Range(0.5f, 1f)] private float stunnedSquashY = 0.75f; // 気絶中の縦の潰れ具合
    [SerializeField] private float recoverWarningTime = 1.2f;               // 復活直前に点滅を始める残り秒数

    private Collider2D col;
    private SpriteRenderer spriteRenderer;
    private PlayerMovement stompedPlayer;
    private int direction;
    private float stunTimer;
    private bool hasPlayerLanded;
    private Vector3 initialScale;
    private Color initialColor;

    private bool IsStunned => stunTimer > 0f;

    private void Awake()
    {
        col = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        initialScale = transform.localScale;
        if (spriteRenderer != null)
        {
            initialColor = spriteRenderer.color;
        }

        direction = startDirection >= 0 ? 1 : -1;
        UpdateFacing();
    }

    private void Update()
    {
        // 気絶中の処理
        if (IsStunned)
        {
            // プレイヤーがまだ地面に着地していなければタイマーを進めない（壁張り付き・空中滞空での時間稼ぎ防止）
            if (!hasPlayerLanded)
            {
                if (stompedPlayer == null || stompedPlayer.IsGrounded)
                {
                    hasPlayerLanded = true;
                }
                return;
            }

            // 着地後から5秒カウントダウン
            stunTimer -= Time.deltaTime;
            if (stunTimer <= 0f)
            {
                RecoverFromStun();
            }
            else
            {
                UpdateStunVisual();
            }
            return;
        }

        // 移動スピードが0以下の場合はその場で待機
        if (moveSpeed <= 0f) return;

        // 前方の足場に床があるか、正面に壁がないかをチェック
        if (!HasGroundAhead() || HasWallAhead())
        {
            direction = -direction;
            UpdateFacing();
        }

        transform.Translate(Vector2.right * (direction * moveSpeed * Time.deltaTime));
    }

    private bool HasGroundAhead()
    {
        Bounds b = col.bounds;
        Vector2 origin = new Vector2(
            b.center.x + direction * (b.extents.x + edgeForwardOffset),
            b.min.y + 0.05f
        );
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, groundRayLength, groundLayer);
        return hit.collider != null;
    }

    private bool HasWallAhead()
    {
        Bounds b = col.bounds;
        Vector2 origin = new Vector2(
            b.center.x + direction * b.extents.x,
            b.center.y
        );
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.right * direction, wallRayLength, groundLayer);
        return hit.collider != null;
    }

    private void UpdateFacing()
    {
        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(initialScale.x) * direction;
        transform.localScale = scale;
    }

    private void EnterStun(PlayerMovement player)
    {
        stompedPlayer = player;
        hasPlayerLanded = false;
        stunTimer = stunDuration;

        if (spriteRenderer != null)
        {
            Color c = initialColor;
            c.a = stunnedAlpha;
            spriteRenderer.color = c;
        }

        Vector3 scale = transform.localScale;
        scale.y = initialScale.y * stunnedSquashY;
        transform.localScale = scale;
    }

    private void UpdateStunVisual()
    {
        if (spriteRenderer == null) return;

        // 復活直前（残り1.2秒）になったら点滅させて予兆を出す
        if (stunTimer <= recoverWarningTime)
        {
            float blink = Mathf.PingPong(Time.time * 10f, 1f);
            Color c = initialColor;
            c.a = Mathf.Lerp(stunnedAlpha, initialColor.a, blink);
            spriteRenderer.color = c;
        }
    }

    private void RecoverFromStun()
    {
        stunTimer = 0f;
        hasPlayerLanded = false;
        stompedPlayer = null;

        if (spriteRenderer != null)
        {
            spriteRenderer.color = initialColor;
        }

        Vector3 scale = transform.localScale;
        scale.y = initialScale.y;
        transform.localScale = scale;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 気絶中は踏み判定を無効化
        if (IsStunned) return;

        if (!other.TryGetComponent<PlayerMovement>(out var player)) return;
        if (!player.IsFalling) return;

        float boarCenterY = col.bounds.center.y - stompMargin;
        if (player.BottomY < boarCenterY) return;

        player.StompBounce(bounceForce);
        EnterStun(player);
    }

    private void OnDrawGizmosSelected()
    {
        Collider2D c = GetComponent<Collider2D>();
        if (c == null) return;

        int dir = Application.isPlaying ? direction : (startDirection >= 0 ? 1 : -1);
        Bounds b = c.bounds;

        Gizmos.color = Color.yellow;
        Vector3 groundOrigin = new Vector3(
            b.center.x + dir * (b.extents.x + edgeForwardOffset),
            b.min.y + 0.05f,
            0f
        );
        Gizmos.DrawLine(groundOrigin, groundOrigin + Vector3.down * groundRayLength);

        Gizmos.color = Color.red;
        Vector3 wallOrigin = new Vector3(
            b.center.x + dir * b.extents.x,
            b.center.y,
            0f
        );
        Gizmos.DrawLine(wallOrigin, wallOrigin + Vector3.right * (dir * wallRayLength));
    }
}