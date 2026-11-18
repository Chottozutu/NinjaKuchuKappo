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

    private Rigidbody2D rb;
    private InputAction jumpAction;
    private float baseGravityScale;
    private float moveInput;
    private int jumpsLeft;

    private bool checkingRelease;
    private bool braking;
    private float holdTimer;
    private float jumpStartY;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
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
        // ブレーキ中に上昇が終わったら、重力を元に戻す
        if (braking && rb.linearVelocity.y <= 0f)
        {
            RestoreGravity();
        }

        if (checkingRelease)
        {
            if (!jumpAction.IsPressed())
            {
                // 閾値より前に離した：小ジャンプにする
                StartBrake();
                checkingRelease = false;
            }
            else
            {
                holdTimer += Time.fixedDeltaTime;
                if (holdTimer >= holdThreshold)
                {
                    // 閾値まで押し続けた：大ジャンプで確定
                    checkingRelease = false;
                }
            }
        }

        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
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

        // v の速さで remaining の距離を進む間に止まるのに必要な減速
        float decel = v * v / (2f * remaining);
        if (decel <= naturalDecel) return;   // 何もしなくても低い所で止まる

        rb.gravityScale = decel / g;
        braking = true;
    }

    private void RestoreGravity()
    {
        rb.gravityScale = baseGravityScale;
        braking = false;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag("Ground"))
        {
            jumpsLeft = maxJumps;
            RestoreGravity();
        }
    }
}