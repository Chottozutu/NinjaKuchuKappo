using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class GreenScroll : MonoBehaviour
{
    [SerializeField] private int bonusDashes = 1; // æ“¾‚É‘‚¦‚éƒ_ƒbƒVƒ…‰ñ”

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.TryGetComponent<PlayerMovement>(out var player)) return;

        player.AddDash(bonusDashes);
        Destroy(gameObject);
    }
}