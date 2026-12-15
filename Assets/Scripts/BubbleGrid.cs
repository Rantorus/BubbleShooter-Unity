using UnityEngine;

public class BubbleGrid : MonoBehaviour
{
    // Board dimensions defined in the GDD
    public const int MaxRows = 17;             // 17 rows (indices 0..16; row 16 is the finish line)
    public const int MaxCols = 20;             // Even rows hold 20 bubbles, odd rows hold 19
    public const int StartRows = 9;            // Initial 9 rows (5x20 + 4x19 = 176 bubbles)

    public const float BubbleDiameter = 1f;    // With PPU = 39, each bubble equals 1 Unity world unit
    public const float RowHeight = 0.8660254f; // sqrt(3) / 2 for tight hexagonal packing

    // Playfield boundaries in world coordinates
    public const float LeftWallX = -10f;       // Total width = 20 units (-10 to +10)
    public const float RightWallX = 10f;
    public const float TopWallY = 9f;          // Top ceiling line

    [Header("References")]
    public Bubble bubblePrefab;

    [Header("Bubble Color Palette")]
    public Color[] colorPalette = new Color[]
    {
        new Color32(253, 249, 0, 255),   // 0: Yellow
        new Color32(0, 121, 241, 255),   // 1: Blue
        new Color32(255, 161, 0, 255),   // 2: Orange
        new Color32(230, 41, 55, 255),   // 3: Red
        new Color32(200, 122, 255, 255), // 4: Purple
        new Color32(0, 228, 48, 255)     // 5: Green
    };

    // Single source of truth for the board state (null means empty cell)
    private Bubble[,] grid = new Bubble[MaxRows, MaxCols];

    void Start()
    {
        CreateInitialGrid();
    }

    // Even rows (0, 2, 4...) have 20 columns; odd rows (1, 3, 5...) have 19
    public int GetColCount(int row)
    {
        return (row % 2 == 0) ? MaxCols : MaxCols - 1;
    }

    // Converts (row, col) grid coordinates into Unity world (x, y) position
    public Vector2 GridToWorld(int row, int col)
    {
        float radius = BubbleDiameter * 0.5f;

        // Shift odd rows right by half a bubble to form the hexagonal layout
        float rowOffsetX = (row % 2 == 1) ? radius : 0f;

        float x = LeftWallX + radius + rowOffsetX + (col * BubbleDiameter);
        float y = TopWallY - radius - (row * RowHeight);

        return new Vector2(x, y);
    }

    public void CreateInitialGrid()
    {
        for (int row = 0; row < StartRows; row++)
        {
            int colCount = GetColCount(row);

            for (int col = 0; col < colCount; col++)
            {
                int randomColor = Random.Range(0, colorPalette.Length);
                SpawnBubbleAt(row, col, randomColor);
            }
        }
    }

    public Bubble SpawnBubbleAt(int row, int col, int colorIndex)
    {
        Vector2 worldPos = GridToWorld(row, col);

        // Parent spawned bubbles under BubbleGrid to keep the Hierarchy clean
        Bubble newBubble = Instantiate(bubblePrefab, worldPos, Quaternion.identity, transform);
        newBubble.name = $"Bubble_{row}_{col}";
        newBubble.Setup(row, col, colorIndex, colorPalette[colorIndex]);

        grid[row, col] = newBubble;
        return newBubble;
    }

    // Draws board borders and the finish line in the Scene view for debugging
    void OnDrawGizmos()
    {
        float finishLineY = TopWallY - ((MaxRows - 1) * RowHeight) - BubbleDiameter;

        // Left, right, and top walls (white)
        Gizmos.color = Color.white;
        Gizmos.DrawLine(new Vector3(LeftWallX, TopWallY, 0), new Vector3(RightWallX, TopWallY, 0));
        Gizmos.DrawLine(new Vector3(LeftWallX, TopWallY, 0), new Vector3(LeftWallX, finishLineY, 0));
        Gizmos.DrawLine(new Vector3(RightWallX, TopWallY, 0), new Vector3(RightWallX, finishLineY, 0));

        // 17th-row finish line (red)
        Gizmos.color = Color.red;
        Gizmos.DrawLine(new Vector3(LeftWallX, finishLineY, 0), new Vector3(RightWallX, finishLineY, 0));
    }
}