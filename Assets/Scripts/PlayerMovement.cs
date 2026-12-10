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
    public bool IsFalling => rb.linearVelocity.y <= 0.01f;
    public float BottomY => col.bounds.min.y;

    private Rigidbody2D rb;
    private Collider2D col;
    private InputAction jumpAction;
    private float baseGravityScale;
    private float moveInput;
    private int jumpsLeft;
    private bool hasGroundJump;
    private bool isGrounded;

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

    // 押した瞬間：跳べるなら跳ぶ。跳べないなら、先行入力として覚えておく
    public void OnJump(InputValue value)
    {
        if (!value.isPressed) return;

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
        if (!isGrounded && coyoteTimer > 0f && hasGroundJump)
        {
            Debug.Log("コヨーテタイム内のジャンプ");
        }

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

    private void FixedUpdate()
    {
        UpdateGrounded();
        HandleJumpBuffer();

        // ブレーキ中に上昇が終わったら、重力を元に戻す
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

        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
    }

    // 接地の状態と、コヨーテタイムを更新する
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

            // 跳ばずに落ちて猶予が切れたら、地上からの1回分だけを失う
            if (coyoteTimer <= 0f && hasGroundJump)
            {
                hasGroundJump = false;
                SetJumpsLeft(jumpsLeft - 1);
            }
        }
    }

    // 覚えておいたジャンプを、跳べるようになった瞬間に実行する
    private void HandleJumpBuffer()
    {
        if (bufferTimer <= 0f) return;

        bufferTimer -= Time.fixedDeltaTime;

        if (jumpsLeft > 0)
        {
            Debug.Log("先行入力のジャンプ");
            DoJump();
        }
    }

    // イノシシを踏んだときの跳ね返り＆ジャンプ回数ストック増加（上限なし）
    public void StompBounce(float bounceForce)
    {
        RestoreGravity();
        checkingRelease = false;
        hasGroundJump = false;
        coyoteTimer = 0f;
        bufferTimer = 0f;

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, bounceForce);
        SetJumpsLeft(jumpsLeft + 1);
    }

    private bool CheckGrounded()
    {
        GetGroundCheckBox(out Vector2 center, out Vector2 size);
        return Physics2D.OverlapBox(center, size, 0f, groundLayer) != null;
    }

    private void GetGroundCheckBox(out Vector2 center, out Vector2 size)
    {
        Bounds b = col.bounds;
        center = new Vector2(b.center.x, b.min.y - groundCheckDistance / 2f);
        size = new Vector2(b.size.x * groundCheckWidthRatio, groundCheckDistance);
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
        Vector3 center = new Vector3(b.center.x, b.min.y - groundCheckDistance / 2f, 0f);
        Vector3 size = new Vector3(b.size.x * groundCheckWidthRatio, groundCheckDistance, 0f);

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(center, size);
    }
}