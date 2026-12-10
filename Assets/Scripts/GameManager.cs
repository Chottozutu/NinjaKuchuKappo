using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [SerializeField] private GameObject clearText;

    private bool isCleared;

    private void Start()
    {
        Time.timeScale = 1f;
        clearText.SetActive(false);
    }

    public void Clear()
    {
        if (isCleared) return;

        isCleared = true;
        clearText.SetActive(true);
        Time.timeScale = 0f;   // ƒQ[ƒ€‚ÌŠÔ‚ğ~‚ß‚é
    }

    private void Update()
    {
        bool restart =
            (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (restart)
        {
            Restart();
        }
    }

    public void Restart()
    {
        Time.timeScale = 1f;   // ~‚ß‚½ŠÔ‚ğ–ß‚µ‚Ä‚©‚ç“Ç‚İ‚Ş
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}