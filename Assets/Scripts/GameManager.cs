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

    [Header("References")]
    public BubbleGrid bubbleGrid;
    public CannonController cannonController;

    public GameState CurrentState { get; private set; } = GameState.Playing;
    public int Health { get; private set; } = MaxHealth;

    public bool IsPlaying => CurrentState == GameState.Playing;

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

        bubbleGrid.ResetBoard();
        cannonController.ResetCannon();

        Debug.Log($"New game started! Health: {Health}/{MaxHealth}");
    }

    // Called by CannonController after a shot's snap, pop, and floating drop finish
    public void OnShotResolved(bool placementFailed, int poppedCount, int droppedCount, bool wasBankShot)
    {
        if (!IsPlaying)
            return;

        // If no empty cell above the finish line was available, the board overflowed
        if (placementFailed)
        {
            TriggerLose();
            return;
        }

        if (poppedCount > 0)
        {
            string dropNote = droppedCount > 0 ? $" | Dropped: {droppedCount}" : "";
            string bounceNote = wasBankShot ? " | Bank Shot x1.5!" : "";
            Debug.Log($"Hit! Popped: {poppedCount}{dropNote}{bounceNote} | Health: {Health}/{MaxHealth}");

            // Win check: all bubbles cleared from the board
            if (bubbleGrid.GetRemainingBubbleCount() == 0)
            {
                TriggerWin();
                return;
            }
        }
        else
        {
            // Missed shot: lose 1 health
            Health--;
            Debug.Log($"Miss! Health: {Health}/{MaxHealth}");

            // When health reaches 0, push the grid down 2 rows and refill health to 5
            if (Health <= 0)
            {
                bool overflowed = bubbleGrid.PushDownTwoRows();
                Health = MaxHealth;
                Debug.Log($"Health depleted! Pushed board down 2 rows. Health reset to {Health}/{MaxHealth}");

                if (overflowed)
                {
                    TriggerLose();
                    return;
                }
            }
        }

        // Lose check: any bubble reached the 17th row (finish line)
        if (bubbleGrid.HasBubbleAtFinishLine())
        {
            TriggerLose();
        }
    }

    private void TriggerWin()
    {
        CurrentState = GameState.Won;
        cannonController.SetAimingEnabled(false);
        Debug.Log("YOU WIN! All bubbles cleared! Press [Enter] to play again.");
    }

    private void TriggerLose()
    {
        CurrentState = GameState.Lost;
        cannonController.SetAimingEnabled(false);
        Debug.Log("GAME OVER! A bubble reached the finish line. Press [Enter] to play again.");
    }
}