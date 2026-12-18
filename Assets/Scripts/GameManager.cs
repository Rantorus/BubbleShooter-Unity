using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum GameState
{
    Playing,
    Won,
    Lost
}

public class GameManager : MonoBehaviour
{
    public const int MaxHealth = 5;
    private const string HighScoreKey = "BubbleShooter_HighScore";

    [Header("References")]
    public BubbleGrid bubbleGrid;
    public CannonController cannonController;

    public GameState CurrentState { get; private set; } = GameState.Playing;
    public int Health { get; private set; } = MaxHealth;
    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public float ComboMultiplier { get; private set; } = 1.0f;
    public string LastShotFeedback { get; private set; } = "";

    public bool IsPlaying => CurrentState == GameState.Playing;

    // Observer events: UI scripts subscribe to these instead of polling every frame
    public event Action OnStatsChanged;
    public event Action<GameState> OnGameStateChanged;

    private int comboStreak;

    void Awake()
    {
        // Load saved high score from disk
        HighScore = PlayerPrefs.GetInt(HighScoreKey, 0);
    }

    void Start()
    {
        StartNewGame();
    }

    void Update()
    {
        // Fast one-key restart from Game Over or Win state (GDD requirement)
        if (!IsPlaying && Keyboard.current != null)
        {
            if (Keyboard.current.enterKey.wasPressedThisFrame ||
                Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            {
                StartNewGame();
            }
        }
    }

    public void StartNewGame()
    {
        CurrentState = GameState.Playing;
        Health = MaxHealth;
        Score = 0;
        comboStreak = 0;
        ComboMultiplier = 1.0f;
        LastShotFeedback = "";

        bubbleGrid.ResetBoard();
        cannonController.ResetCannon();

        OnStatsChanged?.Invoke();
        OnGameStateChanged?.Invoke(CurrentState);
    }

    // Called by CannonController after a shot's snap, pop, and floating drop finish
    public void OnShotResolved(bool placementFailed, int poppedCount, int droppedCount, bool wasBankShot)
    {
        if (!IsPlaying)
            return;

        if (placementFailed)
        {
            TriggerLose();
            return;
        }

        if (poppedCount > 0)
        {
            // Increase consecutive hit streak: 1.0 -> 1.5 -> 2.0 -> 2.5 -> 3.0 (max)
            comboStreak++;
            ComboMultiplier = Mathf.Min(3.0f, 1.0f + (comboStreak - 1) * 0.5f);

            int baseScore = (poppedCount * 10) + (droppedCount * 15);
            float bounceMultiplier = wasBankShot ? 1.5f : 1.0f;
            int bigDropBonus = (droppedCount >= 5) ? 50 : 0;

            int shotScore = Mathf.RoundToInt(baseScore * ComboMultiplier * bounceMultiplier) + bigDropBonus;
            AddScore(shotScore);

            LastShotFeedback = BuildShotFeedback(shotScore, wasBankShot, bigDropBonus > 0);
            OnStatsChanged?.Invoke();

            // Win check: all bubbles cleared from the board (+500 bonus)
            if (bubbleGrid.GetRemainingBubbleCount() == 0)
            {
                AddScore(500);
                LastShotFeedback = "BOARD CLEARED!\n+500 BONUS";
                OnStatsChanged?.Invoke();
                TriggerWin();
                return;
            }
        }
        else
        {
            // Missed shot: reset combo and lose 1 health
            comboStreak = 0;
            ComboMultiplier = 1.0f;
            Health--;
            LastShotFeedback = "MISS! -1 HEALTH";

            if (Health <= 0)
            {
                bool overflowed = bubbleGrid.PushDownTwoRows();
                Health = MaxHealth;
                LastShotFeedback = "ROWS PUSHED DOWN!";
                OnStatsChanged?.Invoke();

                if (overflowed)
                {
                    TriggerLose();
                    return;
                }
            }
            else
            {
                OnStatsChanged?.Invoke();
            }
        }

        // Lose check: any bubble reached the 17th row (finish line)
        if (bubbleGrid.HasBubbleAtFinishLine())
        {
            TriggerLose();
        }
    }

    private void AddScore(int amount)
    {
        Score += amount;

        if (Score > HighScore)
        {
            HighScore = Score;
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
            PlayerPrefs.Save();
        }
    }

    private string BuildShotFeedback(int shotScore, bool wasBankShot, bool hadBigDrop)
    {
        string text = $"+{shotScore}";
        if (wasBankShot)
            text += "\nBANK SHOT x1.5!";
        if (hadBigDrop)
            text += "\nBIG DROP +50!";
        return text;
    }

    private void TriggerWin()
    {
        CurrentState = GameState.Won;
        cannonController.SetAimingEnabled(false);
        OnGameStateChanged?.Invoke(CurrentState);
    }

    private void TriggerLose()
    {
        CurrentState = GameState.Lost;
        cannonController.SetAimingEnabled(false);
        OnGameStateChanged?.Invoke(CurrentState);
    }
}