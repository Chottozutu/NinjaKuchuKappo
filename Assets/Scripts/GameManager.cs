using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject clearText;
    [SerializeField] private GameObject gameOverText;
    [SerializeField] private TMP_Text timerText;

    [Header("Time Limit")]
    [SerializeField] private float timeLimit = 60f;          // 制限時間（秒）

    private float remainingTime;
    private bool isCleared;
    private bool isGameOver;

    private void Start()
    {
        Time.timeScale = 1f;
        remainingTime = timeLimit;
        isCleared = false;
        isGameOver = false;

        if (clearText != null) clearText.SetActive(false);
        if (gameOverText != null) gameOverText.SetActive(false);

        UpdateTimerUI();
    }

    public void Clear()
    {
        if (isCleared || isGameOver) return;

        isCleared = true;
        if (clearText != null)
        {
            clearText.SetActive(true);
        }
        Time.timeScale = 0f;

        // クリア時は次のプレイのためにチェックポイントをリセット
        CheckpointManager.ClearCheckpoint();
    }

    public void GameOver()
    {
        if (isCleared || isGameOver) return;

        isGameOver = true;
        if (gameOverText != null)
        {
            gameOverText.SetActive(true);
        }
        Time.timeScale = 0f;
    }

    private void Update()
    {
        // Rキー / Startボタンでリスタート
        bool restart =
            (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (restart)
        {
            // ゲームオーバー以外のとき（プレイ中・クリア後）の手動リセットは提灯を消去
            if (!isGameOver)
            {
                CheckpointManager.ClearCheckpoint();
            }
            Restart();
            return;
        }

        // クリア後やゲームオーバー後はタイマーを止める
        if (isCleared || isGameOver) return;

        remainingTime -= Time.deltaTime;
        if (remainingTime <= 0f)
        {
            remainingTime = 0f;
            UpdateTimerUI();
            GameOver();
            return;
        }

        UpdateTimerUI();
    }

    private void UpdateTimerUI()
    {
        if (timerText == null) return;

        int seconds = Mathf.CeilToInt(remainingTime);
        int minutes = seconds / 60;
        int sec = seconds % 60;
        timerText.text = $"{minutes:00}:{sec:00}";
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}