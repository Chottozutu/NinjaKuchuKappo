using UnityEngine;

public class GoalTrigger : MonoBehaviour
{
    [SerializeField] private GameManager gameManager;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // プレイヤー以外が触れても反応しない
        if (other.GetComponent<PlayerMovement>() == null) return;

        gameManager.Clear();
    }
}