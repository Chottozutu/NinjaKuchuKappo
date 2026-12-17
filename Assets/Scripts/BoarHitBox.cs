using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class BoarHitBox : MonoBehaviour
{
    private BoarController parentBoar;

    private void Awake()
    {
        parentBoar = GetComponentInParent<BoarController>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        parentBoar?.HandlePlayerTrigger(other);
    }
}