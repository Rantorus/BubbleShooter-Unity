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
    public const int MaxJokerCharges = 3;
    private const string HighScoreKey = "BubbleShooter_HighScore";

    [Header("References")]
    public BubbleGrid bubbleGrid;
    public CannonController cannonController;

    [Header("Joker Charge Costs (GDD v0.2)")]
    public int freezeChargeCost = 1500;
    public int bombChargeCost = 3000;

    public GameState CurrentState { get; private set; } = GameState.Playing;
    public int Health { get; private set; } = MaxHealth;
    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public float ComboMultiplier { get; private set; } = 1.0f;
    public string LastShotFeedback { get; private set; } = "";

    public int FreezeCharges { get; private set; }
    public int BombCharges { get; private set; }
    public int FreezeProgress { get; private set; }
    public int BombProgress { get; private set; }

    public bool IsPlaying => CurrentState == GameState.Playing;
    public bool CanUseFreeze => IsPlaying && FreezeCharges >= 1 && Health < MaxHealth;
    public bool CanUseBomb => IsPlaying && BombCharges >= 1 && cannonController != null && !cannonController.IsBombLoaded;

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

        FreezeCharges = 0;
        BombCharges = 0;
        FreezeProgress = 0;
        BombProgress = 0;

        bubbleGrid.ResetBoard();
        cannonController.ResetCannon();

        OnStatsChanged?.Invoke();
        OnGameStateChanged?.Invoke(CurrentState);
    }

    // Freeze Joker: immediately refills health back to 5
    public void UseFreezeJoker()
    {
        if (!CanUseFreeze)
            return;

        FreezeCharges--;
        Health = MaxHealth;
        LastShotFeedback = "FREEZE!\nHEALTH FULL!";
        OnStatsChanged?.Invoke();
    }

    // Bomb Bubble Joker: loads an explosive bubble into the cannon
    public void UseBombJoker()
    {
        if (!CanUseBomb || cannonController.IsBusy)
            return;

        BombCharges--;
        cannonController.LoadBombBubble();
        LastShotFeedback = "BOMB LOADED!\nAIM & SHOOT!";
        OnStatsChanged?.Invoke();
    }

    // Called by CannonController after a shot's snap/explosion, pop, and floating drop finish
    public void OnShotResolved(bool placementFailed, int poppedCount, int droppedCount, bool wasBankShot, bool wasBombShot = false)
    {
        if (!IsPlaying)
            return;

        if (placementFailed)
        {
            TriggerLose();
            return;
        }

        if (wasBombShot)
        {
            // GDD rule: bubbles removed by a joker give normal points without multipliers
            int jokerScore = (poppedCount * 10) + (droppedCount * 15);
            if (jokerScore > 0)
                AddScore(jokerScore);

            LastShotFeedback = $"BOOM!\n+{jokerScore}";
            OnStatsChanged?.Invoke();

            if (bubbleGrid.GetRemainingBubbleCount() == 0)
            {
                AddScore(500);
                LastShotFeedback = "BOARD CLEARED!\n+500 BONUS";
                OnStatsChanged?.Invoke();
                TriggerWin();
            }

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
        ChargeJokers(amount);

        if (Score > HighScore)
        {
            HighScore = Score;
            PlayerPrefs.SetInt(HighScoreKey, HighScore);
            PlayerPrefs.Save();
        }
    }

    private void ChargeJokers(int pointsEarned)
    {
        // Charge Freeze Joker
        if (FreezeCharges < MaxJokerCharges)
        {
            FreezeProgress += pointsEarned;
            while (FreezeProgress >= freezeChargeCost && FreezeCharges < MaxJokerCharges)
            {
                FreezeProgress -= freezeChargeCost;
                FreezeCharges++;
            }

            if (FreezeCharges >= MaxJokerCharges)
                FreezeProgress = 0;
        }

        // Charge Bomb Bubble Joker
        if (BombCharges < MaxJokerCharges)
        {
            BombProgress += pointsEarned;
            while (BombProgress >= bombChargeCost && BombCharges < MaxJokerCharges)
            {
                BombProgress -= bombChargeCost;
                BombCharges++;
            }

            if (BombCharges >= MaxJokerCharges)
                BombProgress = 0;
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