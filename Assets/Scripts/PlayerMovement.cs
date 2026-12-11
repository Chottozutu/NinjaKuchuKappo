using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private int defaultJumps = 2;           // 着地時のデフォルト回数（地上1 + 空中1）

    [Header("Jump")]
    [SerializeField] private float jumpForce = 15f;          // 大ジャンプの初速
    [SerializeField] private float smallJumpHeight = 1.9f;   // 小ジャンプの高さ
    [SerializeField] private float holdThreshold = 0.1f;     // この時間までに離したら小ジャンプ（秒）
    [SerializeField] private float minBrakeDistance = 0.5f;  // ブレーキに使う最低の距離

    [Header("Wall Cling & Wall Jump")]
    [SerializeField] private float wallSlideSpeed = 0f;      // 張り付き中の最大落下速度（0でピタッと張り付き）
    [SerializeField] private Vector2 wallJumpForce = new Vector2(10f, 14f); // 壁キックの横・縦初速
    [SerializeField] private float wallJumpLockTime = 0.15f; // 壁キック直後に横入力で上書きしない時間
    [SerializeField] private float wallCheckDistance = 0.06f;
    [SerializeField, Range(0.1f, 1f)] private float wallCheckHeightRatio = 0.7f;

    [Header("Feel")]
    [SerializeField] private float coyoteTime = 0.1f;        // 足場から離れたあとも、ジャンプできる時間（秒）
    [SerializeField] private float jumpBufferTime = 0.1f;    // 着地の前に押したジャンプを覚えておく時間（秒）

    [Header("Ground Check")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float groundCheckDistance = 0.05f;
    [SerializeField, Range(0.1f, 1f)] private float groundCheckWidthRatio = 0.75f;

    public event Action<int, int> OnJumpsChanged;
    public int JumpsLeft => jumpsLeft;
    public int MaxJumps => defaultJumps;
    public bool IsGrounded => isGrounded;
    public bool IsFalling => rb.linearVelocity.y <= 0.01f;
    public float BottomY => col.bounds.min.y;

    private Rigidbody2D rb;
    private Collider2D col;
    private SpriteRenderer spriteRenderer;
    private InputAction jumpAction;
    private float baseGravityScale;
    private float moveInput;
    private int facingDir = 1;     // 1: 右向き, -1: 左向き
    private int jumpsLeft;
    private bool hasGroundJump;
    private bool isGrounded;

    private int wallDir;           // -1: 左に壁, 1: 右に壁, 0: 壁なし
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
        jumpsLeft = defaultJumps;
        hasGroundJump = true;
    }

    private void SetJumpsLeft(int value)
    {
        if (jumpsLeft == value) return;
        jumpsLeft = value;
        OnJumpsChanged?.Invoke(jumpsLeft, defaultJumps);
    }

    public void OnMove(InputValue value)
    {
        moveInput = value.Get<float>();
    }

    public void OnJump(InputValue value)
    {
        if (!value.isPressed) return;

        // 壁張り付き中（または空中で壁に接していて残数があるとき）は壁キックを優先
        if (!isGrounded && wallDir != 0 && jumpsLeft > 0)
        {
            DoWallJump();
            return;
        }

        if (jumpsLeft > 0)
        {
            DoJump();
        }
        else
        {
            bufferTimer = jumpBufferTime;
        }
    }

    private void DoJump()
    {
        RestoreGravity();

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);

        if (hasGroundJump)
        {
            hasGroundJump = false;
        }
        SetJumpsLeft(jumpsLeft - 1);

        coyoteTimer = 0f;
        bufferTimer = 0f;

        jumpStartY = rb.position.y;
        checkingRelease = true;
        holdTimer = 0f;
    }

    private void DoWallJump()
    {
        RestoreGravity();

        int kickDir = -wallDir; // 壁と反対方向へ蹴り出す
        rb.linearVelocity = new Vector2(kickDir * wallJumpForce.x, wallJumpForce.y);
        SetFacing(kickDir);

        hasGroundJump = false;
        isWallClinging = false;
        wallJumpLockTimer = wallJumpLockTime;
        SetJumpsLeft(jumpsLeft - 1);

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

        // 横移動の計算
        float velocityX = rb.linearVelocity.x;
        if (wallJumpLockTimer > 0f)
        {
            wallJumpLockTimer -= Time.fixedDeltaTime;
        }
        else
        {
            float effectiveInput = moveInput;

            // 空中で壁に触れていて残数0のときは、摩擦で引っかからないよう壁側への入力を無効化
            if (!isGrounded && wallDir != 0 && jumpsLeft <= 0 && Mathf.Sign(effectiveInput) == wallDir)
            {
                effectiveInput = 0f;
            }

            velocityX = effectiveInput * moveSpeed;

            // 入力方向に応じて画像の向きを更新
            if (Mathf.Abs(moveInput) > 0.01f)
            {
                SetFacing(moveInput > 0f ? 1 : -1);
            }
        }

        // 縦移動の計算（壁張り付き中は落下速度を制限）
        float velocityY = rb.linearVelocity.y;
        if (isWallClinging && velocityY < -wallSlideSpeed)
        {
            velocityY = -wallSlideSpeed;
        }

        rb.linearVelocity = new Vector2(velocityX, velocityY);
    }

    private void SetFacing(int dir)
    {
        if (facingDir == dir) return;
        facingDir = dir;

        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = (facingDir < 0);
        }
    }

    private void UpdateGrounded()
    {
        isGrounded = CheckGrounded();

        if (isGrounded && rb.linearVelocity.y <= 0.01f)
        {
            SetJumpsLeft(defaultJumps);
            hasGroundJump = true;
            coyoteTimer = coyoteTime;
            RestoreGravity();
        }
        else
        {
            coyoteTimer -= Time.fixedDeltaTime;

            if (coyoteTimer <= 0f && hasGroundJump)
            {
                hasGroundJump = false;
                SetJumpsLeft(jumpsLeft - 1);
            }
        }
    }

    private void UpdateWallState()
    {
        wallDir = CheckWall();

        // 空中で壁に接触しており、残存ジャンプが1以上、かつ壁方向へ入力しているときに張り付く
        bool pushingWall = wallDir != 0 && Mathf.Abs(moveInput) > 0.1f && Mathf.Sign(moveInput) == wallDir;
        isWallClinging = !isGrounded && jumpsLeft > 0 && pushingWall && wallJumpLockTimer <= 0f;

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

        if (jumpsLeft > 0)
        {
            if (!isGrounded && wallDir != 0)
            {
                DoWallJump();
            }
            else
            {
                DoJump();
            }
        }
    }

    public void StompBounce(float bounceForce)
    {
        RestoreGravity();
        checkingRelease = false;
        hasGroundJump = false;
        isWallClinging = false;
        coyoteTimer = 0f;
        bufferTimer = 0f;

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, bounceForce);
        SetJumpsLeft(jumpsLeft + 1);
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

        // 接地判定（緑）
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(
            new Vector3(b.center.x, b.min.y - groundCheckDistance / 2f, 0f),
            new Vector3(b.size.x * groundCheckWidthRatio, groundCheckDistance, 0f)
        );

        // 左右の壁判定（シアン）
        Gizmos.color = Color.cyan;
        Vector3 wallSize = new Vector3(wallCheckDistance, b.size.y * wallCheckHeightRatio, 0f);
        Gizmos.DrawWireCube(new Vector3(b.min.x - wallCheckDistance / 2f, b.center.y, 0f), wallSize);
        Gizmos.DrawWireCube(new Vector3(b.max.x + wallCheckDistance / 2f, b.center.y, 0f), wallSize);
    }
}