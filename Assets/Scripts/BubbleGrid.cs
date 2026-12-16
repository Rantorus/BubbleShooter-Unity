using System.Collections.Generic;
using UnityEngine;

public class BubbleGrid : MonoBehaviour
{
    // Board dimensions defined in the GDD
    public const int MaxRows = 17;             // 17 rows (indices 0..16; row 16 is the finish line)
    public const int MaxCols = 20;             // Even rows hold 20 bubbles, odd rows hold 19
    public const int StartRows = 9;            // Initial 9 rows (5x20 + 4x19 = 176 bubbles)

    public const float BubbleDiameter = 1f;    // With PPU = 39, each bubble equals 1 Unity world unit
    public const float RowHeight = 0.8660254f; // sqrt(3) / 2 for tight hexagonal packing
    public const float CollisionDiameter = 0.85f; // Slightly smaller than visual size so shots can squeeze through gaps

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

    public bool IsValidCell(int row, int col)
    {
        return row >= 0 && row < MaxRows && col >= 0 && col < GetColCount(row);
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

    // Returns up to 6 valid hexagonal neighbor coordinates around (row, col)
    public List<Vector2Int> GetNeighbors(int row, int col)
    {
        List<Vector2Int> neighbors = new List<Vector2Int>(6);

        // Even and odd rows use different diagonal column offsets because odd rows are shifted right
        int[,] offsets = (row % 2 == 0)
            ? new int[,] { { 0, -1 }, { 0, 1 }, { -1, -1 }, { -1, 0 }, { 1, -1 }, { 1, 0 } }
            : new int[,] { { 0, -1 }, { 0, 1 }, { -1, 0 }, { -1, 1 }, { 1, 0 }, { 1, 1 } };

        for (int i = 0; i < 6; i++)
        {
            int nRow = row + offsets[i, 0];
            int nCol = col + offsets[i, 1];

            if (IsValidCell(nRow, nCol))
                neighbors.Add(new Vector2Int(nRow, nCol));
        }

        return neighbors;
    }

    // Fast collision check: only inspects the 3 grid rows closest to worldPos.y
    public bool HasBubbleCollision(Vector2 worldPos)
    {
        float radius = BubbleDiameter * 0.5f;
        int approxRow = Mathf.RoundToInt((TopWallY - radius - worldPos.y) / RowHeight);
        float thresholdSqr = CollisionDiameter * CollisionDiameter;

        int minRow = Mathf.Max(0, approxRow - 1);
        int maxRow = Mathf.Min(MaxRows - 1, approxRow + 1);

        for (int row = minRow; row <= maxRow; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                if (grid[row, col] == null)
                    continue;

                Vector2 cellPos = GridToWorld(row, col);
                if ((worldPos - cellPos).sqrMagnitude <= thresholdSqr)
                    return true;
            }
        }

        return false;
    }

    private bool HasOccupiedNeighbor(int row, int col)
    {
        List<Vector2Int> neighbors = GetNeighbors(row, col);
        for (int i = 0; i < neighbors.Count; i++)
        {
            Vector2Int n = neighbors[i];
            if (grid[n.x, n.y] != null)
                return true;
        }

        return false;
    }

    // Finds the closest valid empty cell attached to the ceiling or an existing bubble, and spawns a bubble there
    public Bubble SnapBubble(Vector2 hitPos, int colorIndex)
    {
        int bestRow = -1;
        int bestCol = -1;
        float bestDistSqr = float.MaxValue;

        for (int row = 0; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                if (grid[row, col] != null)
                    continue;

                // Only allow snapping to the top ceiling row or next to an existing bubble
                if (row > 0 && !HasOccupiedNeighbor(row, col))
                    continue;

                float distSqr = (hitPos - GridToWorld(row, col)).sqrMagnitude;
                if (distSqr < bestDistSqr)
                {
                    bestDistSqr = distSqr;
                    bestRow = row;
                    bestCol = col;
                }
            }
        }

        if (bestRow == -1)
            return null;

        return SpawnBubbleAt(bestRow, bestCol, colorIndex);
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