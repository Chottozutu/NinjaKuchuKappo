using TMPro;
using UnityEngine;

public class JumpCountUI : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Vector3 offset = new Vector3(0f, 1.1f, 0f); // 頭上の高さ調整

    [Header("Display Settings")]
    [SerializeField] private int compactThreshold = 5; // 5回以上で「○5」表示（6回以上にしたい場合は6に変更）

    [Header("UI References")]
    [SerializeField] private GameObject dotsGroup;      // 1〜4回用：丸を並べる親
    [SerializeField] private GameObject[] dotIcons;     // 丸のアイコン（4〜5個）
    [SerializeField] private GameObject compactGroup;   // 5回以上用：「○＋数字」の親
    [SerializeField] private TMP_Text compactCountText; // 数字テキスト
    [SerializeField] private GameObject zeroMark;       // 0回用：赤いバツ

    private void OnEnable()
    {
        if (player != null)
        {
            player.OnJumpsChanged += UpdateDisplay;
        }
    }

    private void OnDisable()
    {
        if (player != null)
        {
            player.OnJumpsChanged -= UpdateDisplay;
        }
    }

    private void Start()
    {
        if (player != null)
        {
            UpdateDisplay(player.JumpsLeft, player.MaxJumps);
        }
    }

    private void LateUpdate()
    {
        if (player == null) return;
        transform.position = player.transform.position + offset;
    }

    private void UpdateDisplay(int current, int max)
    {
        // 0回：赤いバツを表示
        if (current <= 0)
        {
            SetGroupActive(dots: false, compact: false, zero: true);
            return;
        }

        // 5回以上（閾値以上）：「○5」形式で表示
        if (current >= compactThreshold)
        {
            SetGroupActive(dots: false, compact: true, zero: false);
            if (compactCountText != null)
            {
                compactCountText.text = current.ToString();
            }
            return;
        }

        // 1〜4回：丸を個数分だけ表示
        SetGroupActive(dots: true, compact: false, zero: false);
        for (int i = 0; i < dotIcons.Length; i++)
        {
            if (dotIcons[i] != null)
            {
                dotIcons[i].SetActive(i < current);
            }
        }
    }

    private void SetGroupActive(bool dots, bool compact, bool zero)
    {
        if (dotsGroup != null) dotsGroup.SetActive(dots);
        if (compactGroup != null) compactGroup.SetActive(compact);
        if (zeroMark != null) zeroMark.SetActive(zero);
    }
}