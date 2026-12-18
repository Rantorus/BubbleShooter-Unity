using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HUDController : MonoBehaviour
{
    [Header("References")]
    public GameManager gameManager;

    [Header("Left Panel - Health")]
    public Image[] healthPips; // 5 rectangular bars representing the 5 health points
    public Color activeHealthColor = new Color32(235, 77, 75, 255);
    public Color emptyHealthColor = new Color32(75, 85, 100, 150);

    [Header("Right Panel - Score & Combo")]
    public TMP_Text scoreText;
    public TMP_Text highScoreText;
    public TMP_Text comboText;
    public TMP_Text feedbackText;

    [Header("Game Over / Win Overlay")]
    public GameObject gameOverPanel;
    public TMP_Text gameOverTitleText;
    public TMP_Text gameOverStatsText;

    void OnEnable()
    {
        if (gameManager != null)
        {
            gameManager.OnStatsChanged += RefreshHUD;
            gameManager.OnGameStateChanged += HandleGameStateChanged;
        }
    }

    void OnDisable()
    {
        if (gameManager != null)
        {
            gameManager.OnStatsChanged -= RefreshHUD;
            gameManager.OnGameStateChanged -= HandleGameStateChanged;
        }
    }

    void Start()
    {
        RefreshHUD();
        if (gameManager != null)
            HandleGameStateChanged(gameManager.CurrentState);
    }

    private void RefreshHUD()
    {
        if (gameManager == null)
            return;

        // Update the 5 health bars
        if (healthPips != null)
        {
            for (int i = 0; i < healthPips.Length; i++)
            {
                if (healthPips[i] != null)
                    healthPips[i].color = (i < gameManager.Health) ? activeHealthColor : emptyHealthColor;
            }
        }

        if (scoreText != null)
            scoreText.text = $"SCORE\n{gameManager.Score:N0}";

        if (highScoreText != null)
            highScoreText.text = $"BEST\n{gameManager.HighScore:N0}";

        if (comboText != null)
        {
            comboText.text = $"COMBO\nx{gameManager.ComboMultiplier:0.0}";
            comboText.color = (gameManager.ComboMultiplier > 1.0f)
                ? new Color32(255, 215, 64, 255)
                : Color.white;
        }

        if (feedbackText != null)
            feedbackText.text = gameManager.LastShotFeedback;
    }

    private void HandleGameStateChanged(GameState state)
    {
        if (gameOverPanel == null)
            return;

        bool isFinished = (state != GameState.Playing);
        gameOverPanel.SetActive(isFinished);

        if (!isFinished)
            return;

        if (gameOverTitleText != null)
            gameOverTitleText.text = (state == GameState.Won) ? "YOU WIN!" : "GAME OVER";

        if (gameOverStatsText != null)
            gameOverStatsText.text = $"SCORE: {gameManager.Score:N0}\nBEST: {gameManager.HighScore:N0}\n\nPress [ENTER] to Play Again";
    }
}