using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PlayerMovement : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 8f;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 15f;          // 大ジャンプの初速
    [SerializeField] private float smallJumpHeight = 1.9f;   // 小ジャンプの高さ
    [SerializeField] private float holdThreshold = 0.1f;     // この時間までに離したら小ジャンプ（秒）
    [SerializeField] private float minBrakeDistance = 0.5f;  // ブレーキに使う最低の距離

    [Header("Dash (5 Directions)")]
    [SerializeField] private int defaultDashes = 1;          // 着地時のデフォルトダッシュ回数
    [SerializeField] private float dashSpeed = 18f;          // ダッシュ速度
    [SerializeField] private float dashDuration = 0.16f;     // ダッシュ持続時間（秒）

    [Header("Wall Cling & Wall Jump (Gold Scroll Unlock)")]
    [SerializeField] private bool canWallJump = false;       // 初期はオフ（金の巻物で解禁）
    [SerializeField] private float wallSlideSpeed = 0f;      // 張り付き中の最大落下速度（0でピタッと張り付き）
    [SerializeField] private Vector2 wallJumpForce = new Vector2(10f, 14f); // 壁キックの横・縦初速
    [SerializeField] private float wallJumpLockTime = 0.15f; // 壁キック直後に横入力で上書きしない時間
    [SerializeField] private float wallCheckDistance = 0.06f;
    [SerializeField, Range(0.1f, 1f)] private float wallCheckHeightRatio = 0.7f;

    [Header("Feel")]
    [SerializeField] private float coyoteTime = 0.1f;        // 足場から離れたあとも地上ジャンプできる時間（秒）
    [SerializeField] private float jumpBufferTime = 0.1f;    // 着地・壁前に押したジャンプを覚えておく時間（秒）

    [Header("Ground Check")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundCheckDistance = 0.05f;
    [SerializeField, Range(0.1f, 1f)] private float groundCheckWidthRatio = 0.75f;

    // 頭上UIとの互換性を保つためイベント名は維持（中身はダッシュ残数を通知）
    public event Action<int, int> OnJumpsChanged;
    public int JumpsLeft => dashesLeft;
    public int MaxJumps => defaultDashes;
    public bool IsGrounded => isGrounded;
    public bool IsDashing => isDashing;
    public bool IsFalling => rb.linearVelocity.y <= 0.01f;
    public float BottomY => col.bounds.min.y;
    public bool CanWallJump => canWallJump;

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer spriteRenderer;
    private InputAction jumpAction;
    private float baseGravityScale;

    private Vector2 moveInput;
    private int facingDir = 1; // 1: 右, -1: 左
    private int dashesLeft;

    private bool isGrounded;
    private bool isDashing;
    private float dashTimer;
    private Vector2 dashDir;

    private int wallDir; // -1: 左に壁, 1: 右に壁, 0: 壁なし
    private bool hasWallJump; // 解禁後の1回制限用（着地・踏みつけで回復）
    private bool isWallClinging;
    private float wallJumpLockTimer;

    private float coyoteTimer;
    private float bufferTimer;

    private bool checkingRelease;
    private bool braking;
    private float holdTimer;
    private float jumpStartY;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        jumpAction = GetComponent<PlayerInput>().actions["Jump"];
        baseGravityScale = rb.gravityScale;
        dashesLeft = defaultDashes;
        hasWallJump = true;
    }

    private void Start()
    {
        // 有効な提灯チェックポイントがあれば、その位置からリスタート
        if (CheckpointManager.HasCheckpoint)
        {
            transform.position = CheckpointManager.RespawnPosition;
            rb.position = CheckpointManager.RespawnPosition;
        }

        OnJumpsChanged?.Invoke(dashesLeft, defaultDashes);
    }

    // ミス時（横接触・落下など）に呼ぶ
    public void Die()
    {
        GameManager gm = FindAnyObjectByType<GameManager>();
        if (gm != null)
        {
            gm.GameOver();
        }
        else
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    // 金の巻物などで壁キックを解禁するときに呼ぶ
    public void UnlockWallJump(bool unlocked = true)
    {
        canWallJump = unlocked;
    }

    // 緑の巻物用：次に着地するまでダッシュ回数を増やす
    public void AddDash(int amount = 1)
    {
        SetDashesLeft(dashesLeft + amount);
    }

    private void SetDashesLeft(int value)
    {
        if (dashesLeft == value) return;
        dashesLeft = value;
        OnJumpsChanged?.Invoke(dashesLeft, defaultDashes);
    }

    private void SetFacing(int dir)
    {
        if (dir == 0) return;
        facingDir = dir > 0 ? 1 : -1;
        if (spriteRenderer != null)
        {
            // 元画像が右向きの場合。逆なら facingDir > 0 に変更
            spriteRenderer.flipX = facingDir < 0;
        }
    }

    public void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
        if (!isDashing && wallJumpLockTimer <= 0f && Mathf.Abs(moveInput.x) > 0.1f)
        {
            SetFacing(moveInput.x > 0f ? 1 : -1);
        }
    }

    public void OnJump(InputValue value)
    {
        if (!value.isPressed) return;

        // 1. 壁キック解禁済み、かつ壁に接触中で権利が残っている場合のみ壁キック
        if (canWallJump && !isGrounded && wallDir != 0 && hasWallJump)
        {
            DoWallJump();
            return;
        }

        // 2. 地上またはコヨーテタイム中なら地上ジャンプ（空中ジャンプは廃止）
        if (isGrounded || coyoteTimer > 0f)
        {
            DoJump();
            return;
        }

        // 3. それ以外はジャンプバッファに記録
        bufferTimer = jumpBufferTime;
    }

    public void OnDash(InputValue value)
    {
        if (!value.isPressed) return;
        if (isDashing || dashesLeft <= 0) return;

        Vector2 inputDir = GetFiveWayDashDirection(moveInput);
        if (inputDir == Vector2.zero)
        {
            // 下・斜め下のみが入力されている場合はダッシュ不発（急降下と分離）
            return;
        }

        StartDash(inputDir);
    }

    // 5方向（左・左上・上・右上・右）に丸める
    private Vector2 GetFiveWayDashDirection(Vector2 rawInput)
    {
        float x = 0f;
        float y = 0f;

        if (rawInput.x > 0.25f) x = 1f;
        else if (rawInput.x < -0.25f) x = -1f;

        if (rawInput.y > 0.25f) y = 1f;
        else if (rawInput.y < -0.25f) y = -1f;

        // 下入力が含まれる場合はダッシュ不可（真下の急降下と役割分離）
        if (y < 0f)
        {
            return Vector2.zero;
        }

        // ニュートラルなら現在向いている方向へ横ダッシュ
        if (x == 0f && y == 0f)
        {
            return new Vector2(facingDir, 0f);
        }

        return new Vector2(x, y).normalized;
    }

    private void StartDash(Vector2 dir)
    {
        RestoreGravity();
        checkingRelease = false;
        isWallClinging = false;
        wallJumpLockTimer = 0f;
        coyoteTimer = 0f;
        bufferTimer = 0f;

        isDashing = true;
        dashTimer = dashDuration;
        dashDir = dir;

        if (Mathf.Abs(dir.x) > 0.1f)
        {
            SetFacing(dir.x > 0f ? 1 : -1);
        }

        SetDashesLeft(dashesLeft - 1);
        rb.gravityScale = 0f;
        rb.linearVelocity = dashDir * dashSpeed;
    }

    private void EndDash()
    {
        isDashing = false;
        RestoreGravity();

        // ダッシュ終了時の余韻を少し抑えて操作感を締める
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.5f, Mathf.Min(rb.linearVelocity.y, jumpForce * 0.6f));
    }

    private void DoJump()
    {
        if (isDashing) EndDash();
        RestoreGravity();

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);

        coyoteTimer = 0f;
        bufferTimer = 0f;

        jumpStartY = rb.position.y;
        checkingRelease = true;
        holdTimer = 0f;
    }

    private void DoWallJump()
    {
        if (isDashing) EndDash();
        RestoreGravity();

        int kickDir = -wallDir; // 壁と反対方向へ蹴り出す
        rb.linearVelocity = new Vector2(kickDir * wallJumpForce.x, wallJumpForce.y);
        SetFacing(kickDir);

        hasWallJump = false; // 解禁後の壁キックは1回のみ（使用後は壁につかまれずずり落ちる）
        isWallClinging = false;
        wallJumpLockTimer = wallJumpLockTime;

        coyoteTimer = 0f;
        bufferTimer = 0f;

        jumpStartY = rb.position.y;
        checkingRelease = true;
        holdTimer = 0f;
    }

    private void FixedUpdate()
    {
        UpdateGrounded();
        UpdateWallState();

        // ダッシュ中は重力なし＆等速移動
        if (isDashing)
        {
            dashTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = dashDir * dashSpeed;
            if (dashTimer <= 0f)
            {
                EndDash();
            }
            return;
        }

        HandleJumpBuffer();

        if (braking && rb.linearVelocity.y <= 0f)
        {
            RestoreGravity();
        }

        if (checkingRelease)
        {
            if (!jumpAction.IsPressed())
            {
                StartBrake();
                checkingRelease = false;
            }
            else
            {
                holdTimer += Time.fixedDeltaTime;
                if (holdTimer >= holdThreshold)
                {
                    checkingRelease = false;
                }
            }
        }

        // 横移動
        float velocityX = rb.linearVelocity.x;
        if (wallJumpLockTimer > 0f)
        {
            wallJumpLockTimer -= Time.fixedDeltaTime;
        }
        else
        {
            float effectiveInputX = moveInput.x;

            // 壁キック未解禁、または使用後は壁に引っかからずずり落ちるよう壁側への入力を無効化
            if (!isGrounded && wallDir != 0 && (!canWallJump || !hasWallJump) && Mathf.Sign(effectiveInputX) == wallDir)
            {
                effectiveInputX = 0f;
            }

            velocityX = effectiveInputX * moveSpeed;
        }

        // 縦移動（壁張り付き中は落下速度を制限）
        float velocityY = rb.linearVelocity.y;
        if (isWallClinging && velocityY < -wallSlideSpeed)
        {
            velocityY = -wallSlideSpeed;
        }

        rb.linearVelocity = new Vector2(velocityX, velocityY);
    }

    private void UpdateGrounded()
    {
        isGrounded = CheckGrounded();

        if (isGrounded && rb.linearVelocity.y <= 0.01f)
        {
            // 非ダッシュ状態かつ接地しているとき、ダッシュ回数を初期値にリセット（増えた分も戻す）
            if (!isDashing)
            {
                SetDashesLeft(defaultDashes);
                RestoreGravity();
            }
            hasWallJump = true;
            coyoteTimer = coyoteTime;
        }
        else
        {
            coyoteTimer -= Time.fixedDeltaTime;
        }
    }

    private void UpdateWallState()
    {
        wallDir = CheckWall();

        // 壁キック解禁済み かつ 未使用（hasWallJump == true）のときだけ壁に張り付く
        bool pushingWall = wallDir != 0 && Mathf.Abs(moveInput.x) > 0.1f && Mathf.Sign(moveInput.x) == wallDir;
        isWallClinging = canWallJump && !isGrounded && !isDashing && hasWallJump && pushingWall && wallJumpLockTimer <= 0f;

        if (isWallClinging)
        {
            RestoreGravity();
            checkingRelease = false;
        }
    }

    private void HandleJumpBuffer()
    {
        if (bufferTimer <= 0f) return;

        bufferTimer -= Time.fixedDeltaTime;

        if (canWallJump && !isGrounded && wallDir != 0 && hasWallJump)
        {
            DoWallJump();
        }
        else if (isGrounded || coyoteTimer > 0f)
        {
            DoJump();
        }
    }

    // 敵や壺を踏んだときの跳ね返り＆ダッシュストック+1（上限なし）＆壁キック権回復
    public void StompBounce(float bounceForce)
    {
        if (isDashing) EndDash();
        RestoreGravity();
        checkingRelease = false;
        isWallClinging = false;
        hasWallJump = true;
        coyoteTimer = 0f;
        bufferTimer = 0f;

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, bounceForce);
        SetDashesLeft(dashesLeft + 1);
    }

    private bool CheckGrounded()
    {
        Bounds b = col.bounds;
        Vector2 center = new Vector2(b.center.x, b.min.y - groundCheckDistance / 2f);
        Vector2 size = new Vector2(b.size.x * groundCheckWidthRatio, groundCheckDistance);
        return Physics2D.OverlapBox(center, size, 0f, groundLayer) != null;
    }

    private int CheckWall()
    {
        Bounds b = col.bounds;
        Vector2 size = new Vector2(wallCheckDistance, b.size.y * wallCheckHeightRatio);

        Vector2 leftCenter = new Vector2(b.min.x - wallCheckDistance / 2f, b.center.y);
        if (Physics2D.OverlapBox(leftCenter, size, 0f, groundLayer) != null) return -1;

        Vector2 rightCenter = new Vector2(b.max.x + wallCheckDistance / 2f, b.center.y);
        if (Physics2D.OverlapBox(rightCenter, size, 0f, groundLayer) != null) return 1;

        return 0;
    }

    private void StartBrake()
    {
        float v = rb.linearVelocity.y;
        if (v <= 0f) return;

        float g = Mathf.Abs(Physics2D.gravity.y);
        float naturalDecel = g * baseGravityScale;

        float risen = rb.position.y - jumpStartY;
        float remaining = Mathf.Max(smallJumpHeight - risen, minBrakeDistance);

        float decel = v * v / (2f * remaining);
        if (decel <= naturalDecel) return;

        rb.gravityScale = decel / g;
        braking = true;
    }

    private void RestoreGravity()
    {
        rb.gravityScale = baseGravityScale;
        braking = false;
    }

    private void OnDrawGizmosSelected()
    {
        Collider2D c = GetComponent<Collider2D>();
        if (c == null) return;

        Bounds b = c.bounds;

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(
            new Vector3(b.center.x, b.min.y - groundCheckDistance / 2f, 0f),
            new Vector3(b.size.x * groundCheckWidthRatio, groundCheckDistance, 0f)
        );

        Gizmos.color = Color.cyan;
        Vector3 wallSize = new Vector3(wallCheckDistance, b.size.y * wallCheckHeightRatio, 0f);
        Gizmos.DrawWireCube(new Vector3(b.min.x - wallCheckDistance / 2f, b.center.y, 0f), wallSize);
        Gizmos.DrawWireCube(new Vector3(b.max.x + wallCheckDistance / 2f, b.center.y, 0f), wallSize);
    }
}