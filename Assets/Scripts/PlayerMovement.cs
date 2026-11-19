using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private int maxJumps = 2;

    [Header("Jump")]
    [SerializeField] private float jumpForce = 15f;          // 大ジャンプの初速
    [SerializeField] private float smallJumpHeight = 1.9f;   // 小ジャンプの高さ
    [SerializeField] private float holdThreshold = 0.1f;     // この時間までに離したら小ジャンプ（秒）
    [SerializeField] private float minBrakeDistance = 0.5f;  // ブレーキに使う最低の距離

    [Header("Ground Check")]
    [SerializeField] private LayerMask groundLayer;          // 地面として扱うレイヤー
    [SerializeField] private float groundCheckDistance = 0.05f;
    [SerializeField, Range(0.1f, 1f)] private float groundCheckWidthRatio = 0.5f;  // プレイヤーの幅に対する、判定の箱の幅の割合

    private Rigidbody2D rb;
    private Collider2D col;
    private InputAction jumpAction;
    private float baseGravityScale;
    private float moveInput;
    private int jumpsLeft;
    private bool isGrounded;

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
        jumpsLeft = maxJumps;
    }

    public void OnMove(InputValue value)
    {
        moveInput = value.Get<float>();
    }

    public void OnJump(InputValue value)
    {
        if (!value.isPressed) return;
        if (jumpsLeft <= 0) return;

        RestoreGravity();

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        jumpsLeft--;

        jumpStartY = rb.position.y;
        checkingRelease = true;
        holdTimer = 0f;
    }

    private void FixedUpdate()
    {
        // 接地判定：地面にいて、上昇していなければジャンプ回数を回復する
        isGrounded = CheckGrounded();
        if (isGrounded && rb.linearVelocity.y <= 0.01f)
        {
            if (jumpsLeft != maxJumps) Debug.Log("着地：ジャンプ回数を回復");
            jumpsLeft = maxJumps;
            RestoreGravity();
        }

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

    // 足元の少し下に、地面レイヤーのものがあるか調べる
    private bool CheckGrounded()
    {
        GetGroundCheckBox(out Vector2 center, out Vector2 size);
        return Physics2D.OverlapBox(center, size, 0f, groundLayer) != null;
    }

    // 判定に使う箱（足元の下に、プレイヤーより少し細い箱）
    private void GetGroundCheckBox(out Vector2 center, out Vector2 size)
    {
        Bounds b = col.bounds;
        center = new Vector2(b.center.x, b.min.y - groundCheckDistance / 2f);
        size = new Vector2(b.size.x * groundCheckWidthRatio, groundCheckDistance);
    }

    // 小ジャンプの頂点に、ちょうど止まるだけの重力をかける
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

    // Sceneビューで、判定の箱を見えるようにする（Playerを選ぶと表示）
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