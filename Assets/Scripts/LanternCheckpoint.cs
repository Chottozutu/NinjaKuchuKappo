using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class LanternCheckpoint : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private Color unlitColor = new Color(0.4f, 0.4f, 0.4f); // 未点火の色
    [SerializeField] private Color litColor = new Color(1f, 0.75f, 0.2f);    // 点火後の色（金色系）

    private SpriteRenderer spriteRenderer;
    private bool isLit;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        // すでにこの提灯が有効なチェックポイントなら点灯状態にしておく
        if (CheckpointManager.HasCheckpoint &&
            Vector2.Distance(CheckpointManager.RespawnPosition, transform.position) < 0.1f)
        {
            SetLit(true);
        }
        else
        {
            SetLit(false);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isLit) return;
        if (!other.TryGetComponent<PlayerMovement>(out _)) return;

        CheckpointManager.SetCheckpoint(transform.position);
        SetLit(true);
    }

    private void SetLit(bool lit)
    {
        isLit = lit;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = lit ? litColor : unlitColor;
        }
    }
}