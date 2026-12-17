using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class BoarController : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 2.5f;         // 移動速度（0にすると最初から待機）
    [SerializeField] private int startDirection = 1;         // 1: 右向き, -1: 左向き
    [SerializeField] private bool turnAtEdge = true;         // 足場の端で折り返すか（オフで段差を降りる）

    [Header("Ground & Wall Detection")]
    [SerializeField] private LayerMask groundLayer;          // 足場のレイヤー（Ground を指定）
    [SerializeField] private float edgeForwardOffset = 0.1f; // 体の端からどれだけ前方を調べるか
    [SerializeField] private float groundRayLength = 0.5f;   // 足元へ向けて飛ばすレイの長さ
    [SerializeField] private float wallRayLength = 0.15f;    // 正面の壁を検知するレイの長さ

    [Header("Stomp & Freeze")]
    [SerializeField] private float bounceForce = 13f;        // 踏んだときの跳ね返り初速
    [SerializeField] private float stompMargin = 0.1f;       // 踏み判定を少し甘くする余裕
    [SerializeField] private float recoverTime = 5f;         // 気絶から復帰するまでの時間（秒）
    [SerializeField] private float blinkDuration = 1.2f;     // 復帰前に点滅する時間（秒）

    [Header("Frozen Visual")]
    [SerializeField, Range(0.1f, 1f)] private float frozenAlpha = 0.6f;     // 気絶中の透明度
    [SerializeField, Range(0.5f, 1f)] private float frozenSquashY = 0.8f;   // 気絶中の縦の潰れ具合

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer spriteRenderer;
    private int direction;
    private bool isFrozen;
    private Vector3 initialScale;
    private Color initialColor;
    private Coroutine recoverCoroutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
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

    private void FixedUpdate()
    {
        // 気絶中、または移動スピードが0以下の場合は横移動を止める（重力はそのまま働く）
        if (isFrozen || moveSpeed <= 0f)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // 正面に壁があるか、（turnAtEdgeがオンなら）前方に床がないかで折り返し
        bool shouldTurn = HasWallAhead() || (turnAtEdge && !HasGroundAhead());
        if (shouldTurn)
        {
            direction = -direction;
            UpdateFacing();
        }

        rb.linearVelocity = new Vector2(direction * moveSpeed, rb.linearVelocity.y);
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

    // 子オブジェクト HitBox の OnTriggerEnter2D から呼ばれる
    public void HandlePlayerTrigger(Collider2D other)
    {
        if (isFrozen) return;
        if (!other.TryGetComponent<PlayerMovement>(out var player)) return;

        float boarCenterY = col.bounds.center.y - stompMargin;

        // 落下中かつ上半分に接触したら踏みつけ成功
        if (player.IsFalling && player.BottomY >= boarCenterY)
        {
            player.StompBounce(bounceForce);
            StartFreeze();
            return;
        }

        // それ以外（横・下からの接触）はミス
        player.Die();
    }

    private void StartFreeze()
    {
        isFrozen = true;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        // 視覚変化：半透明＆縦に少し潰す
        if (spriteRenderer != null)
        {
            Color c = initialColor;
            c.a = frozenAlpha;
            spriteRenderer.color = c;
        }

        Vector3 scale = transform.localScale;
        scale.y = initialScale.y * frozenSquashY;
        transform.localScale = scale;

        if (recoverCoroutine != null)
        {
            StopCoroutine(recoverCoroutine);
        }
        recoverCoroutine = StartCoroutine(RecoverRoutine());
    }

    private IEnumerator RecoverRoutine()
    {
        float waitBeforeBlink = Mathf.Max(0f, recoverTime - blinkDuration);
        yield return new WaitForSeconds(waitBeforeBlink);

        // 復帰前の点滅予兆
        float elapsed = 0f;
        const float blinkInterval = 0.12f;
        bool visible = true;

        while (elapsed < blinkDuration)
        {
            visible = !visible;
            if (spriteRenderer != null)
            {
                Color c = initialColor;
                c.a = visible ? frozenAlpha : 0.15f;
                spriteRenderer.color = c;
            }
            yield return new WaitForSeconds(blinkInterval);
            elapsed += blinkInterval;
        }

        // 元の状態に復帰
        if (spriteRenderer != null)
        {
            spriteRenderer.color = initialColor;
        }

        Vector3 scale = transform.localScale;
        scale.y = initialScale.y;
        transform.localScale = scale;

        isFrozen = false;
        recoverCoroutine = null;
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