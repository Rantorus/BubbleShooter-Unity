using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BubbleGrid : MonoBehaviour
{
    // Board dimensions defined in the GDD
    public const int MaxRows = 17;                // 17 rows (indices 0..16; row 16 is the finish line)
    public const int MaxCols = 20;                // Even rows hold 20 bubbles, odd rows hold 19
    public const int StartRows = 9;               // Initial 9 rows (5x20 + 4x19 = 176 bubbles)

    public const float BubbleDiameter = 1f;       // With PPU = 39, each bubble equals 1 Unity world unit
    public const float RowHeight = 0.8660254f;    // sqrt(3) / 2 for tight hexagonal packing
    public const float CollisionDiameter = 0.85f; // Slightly smaller than visual size so shots can squeeze through gaps

    // Playfield boundaries in world coordinates
    public const float LeftWallX = -10f;          // Total width = 20 units (-10 to +10)
    public const float RightWallX = 10f;
    public const float TopWallY = 9f;             // Top ceiling line

    [Header("References")]
    public Bubble bubblePrefab;

    [Header("Animation & Joker Settings")]
    public float popStepDelay = 0.045f;           // Delay between sequential pops in a matched cluster
    public float bombExplosionRadius = 2.2f;      // Blast radius (~2 bubbles wide) for the Bomb Bubble joker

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

    // Uses Breadth-First Search (BFS) to find all connected bubbles sharing the same color
    public List<Bubble> FindConnectedSameColor(int startRow, int startCol)
    {
        List<Bubble> matches = new List<Bubble>();

        if (!IsValidCell(startRow, startCol) || grid[startRow, startCol] == null)
            return matches;

        int targetColor = grid[startRow, startCol].colorIndex;
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        HashSet<Vector2Int> visited = new HashSet<Vector2Int>();

        Vector2Int startCoord = new Vector2Int(startRow, startCol);
        queue.Enqueue(startCoord);
        visited.Add(startCoord);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            matches.Add(grid[current.x, current.y]);

            List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);
            for (int i = 0; i < neighbors.Count; i++)
            {
                Vector2Int next = neighbors[i];
                if (visited.Contains(next))
                    continue;

                Bubble neighborBubble = grid[next.x, next.y];
                if (neighborBubble != null && neighborBubble.colorIndex == targetColor)
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return matches;
    }

    // Uses BFS starting from the top row (row 0) to find all bubbles disconnected from the ceiling
    public List<Bubble> FindFloatingBubbles()
    {
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        HashSet<Vector2Int> anchored = new HashSet<Vector2Int>();

        // Seed BFS with every occupied bubble touching the top ceiling row
        int topColCount = GetColCount(0);
        for (int col = 0; col < topColCount; col++)
        {
            if (grid[0, col] != null)
            {
                Vector2Int coord = new Vector2Int(0, col);
                queue.Enqueue(coord);
                anchored.Add(coord);
            }
        }

        // Traverse through all connected neighbors regardless of color
        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            List<Vector2Int> neighbors = GetNeighbors(current.x, current.y);

            for (int i = 0; i < neighbors.Count; i++)
            {
                Vector2Int next = neighbors[i];
                if (anchored.Contains(next))
                    continue;

                if (grid[next.x, next.y] != null)
                {
                    anchored.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        // Any occupied bubble not reached from row 0 is floating and must fall
        List<Bubble> floating = new List<Bubble>();
        for (int row = 0; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                if (grid[row, col] != null && !anchored.Contains(new Vector2Int(row, col)))
                {
                    floating.Add(grid[row, col]);
                }
            }
        }

        return floating;
    }

    // Removes bubbles from the logical 2D array immediately (visual destruction is handled by animations)
    public void ClearFromGrid(List<Bubble> bubbles)
    {
        for (int i = 0; i < bubbles.Count; i++)
        {
            Bubble bubble = bubbles[i];
            if (bubble == null)
                continue;

            grid[bubble.row, bubble.col] = null;
        }
    }

    // Resolves matches and floating drops sequentially without freezing the game
    public IEnumerator ResolveShotRoutine(Bubble placedBubble, Action<int, int> onComplete)
    {
        if (placedBubble == null)
        {
            onComplete?.Invoke(0, 0);
            yield break;
        }

        List<Bubble> matches = FindConnectedSameColor(placedBubble.row, placedBubble.col);

        if (matches.Count < 3)
        {
            onComplete?.Invoke(0, 0);
            yield break;
        }

        // Update logical grid first so floating detection and future shots see the clean state
        ClearFromGrid(matches);
        List<Bubble> floating = FindFloatingBubbles();
        ClearFromGrid(floating);

        // Pop matched bubbles one by one radiating outward from the impact cell
        for (int i = 0; i < matches.Count; i++)
        {
            matches[i].PlayPopAnimation();
            yield return new WaitForSeconds(popStepDelay);
        }

        // Drop all disconnected floating bubbles together
        if (floating.Count > 0)
        {
            for (int i = 0; i < floating.Count; i++)
            {
                floating[i].PlayFallAnimation();
            }

            // Brief pause so the drop registers visually before loading the next shot
            yield return new WaitForSeconds(0.12f);
        }

        onComplete?.Invoke(matches.Count, floating.Count);
    }

    // Explodes all bubbles within bombExplosionRadius of impactPos regardless of color, then drops floating bubbles
    public IEnumerator ResolveBombRoutine(Vector2 impactPos, Action<int, int> onComplete)
    {
        float radiusSqr = bombExplosionRadius * bombExplosionRadius;
        List<Bubble> blasted = new List<Bubble>();

        for (int row = 0; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                Bubble bubble = grid[row, col];
                if (bubble == null)
                    continue;

                Vector2 cellPos = GridToWorld(row, col);
                if ((cellPos - impactPos).sqrMagnitude <= radiusSqr)
                    blasted.Add(bubble);
            }
        }

        if (blasted.Count == 0)
        {
            onComplete?.Invoke(0, 0);
            yield break;
        }

        // Update logical grid first, then detect disconnected floating bubbles
        ClearFromGrid(blasted);
        List<Bubble> floating = FindFloatingBubbles();
        ClearFromGrid(floating);

        // Rapid burst pop for all blasted bubbles
        for (int i = 0; i < blasted.Count; i++)
        {
            blasted[i].PlayPopAnimation();
            yield return new WaitForSeconds(0.02f);
        }

        if (floating.Count > 0)
        {
            for (int i = 0; i < floating.Count; i++)
            {
                floating[i].PlayFallAnimation();
            }

            yield return new WaitForSeconds(0.12f);
        }

        onComplete?.Invoke(blasted.Count, floating.Count);
    }

    // Pushes every existing bubble down by 2 rows (preserving even/odd hex alignment) and spawns 2 new top rows (39 bubbles)
    public bool PushDownTwoRows()
    {
        bool overflowed = false;

        // Any bubble currently in the bottom 2 rows (15 or 16) will be pushed past the finish line
        for (int row = MaxRows - 2; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                if (grid[row, col] != null)
                {
                    overflowed = true;
                    Destroy(grid[row, col].gameObject);
                    grid[row, col] = null;
                }
            }
        }

        // Shift rows 14 down to 0 into rows 16 down to 2
        for (int row = MaxRows - 3; row >= 0; row--)
        {
            int colCount = GetColCount(row);
            int targetRow = row + 2;

            for (int col = 0; col < colCount; col++)
            {
                Bubble bubble = grid[row, col];
                grid[targetRow, col] = bubble;
                grid[row, col] = null;

                if (bubble != null)
                {
                    bubble.row = targetRow;
                    bubble.name = $"Bubble_{targetRow}_{col}";
                    bubble.transform.position = GridToWorld(targetRow, col);
                }
            }
        }

        // Fill rows 0 (20 bubbles) and 1 (19 bubbles) with fresh random colors
        for (int row = 0; row < 2; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                int randomColor = UnityEngine.Random.Range(0, colorPalette.Length);
                SpawnBubbleAt(row, col, randomColor);
            }
        }

        return overflowed;
    }

    // Returns true if any bubble occupies the 17th row (index 16 = finish line)
    public bool HasBubbleAtFinishLine()
    {
        int finishRow = MaxRows - 1;
        int colCount = GetColCount(finishRow);

        for (int col = 0; col < colCount; col++)
        {
            if (grid[finishRow, col] != null)
                return true;
        }

        return false;
    }

    public int GetRemainingBubbleCount()
    {
        int count = 0;
        for (int row = 0; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                if (grid[row, col] != null)
                    count++;
            }
        }

        return count;
    }

    // Picks a random color from colors currently present on the board so cleared colors stop spawning
    public int GetRandomActiveColorIndex()
    {
        HashSet<int> activeColors = new HashSet<int>();

        for (int row = 0; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                if (grid[row, col] != null)
                    activeColors.Add(grid[row, col].colorIndex);
            }
        }

        if (activeColors.Count == 0)
            return UnityEngine.Random.Range(0, colorPalette.Length);

        List<int> colorList = new List<int>(activeColors);
        return colorList[UnityEngine.Random.Range(0, colorList.Count)];
    }

    public void ClearAllBubbles()
    {
        StopAllCoroutines();

        // Clear references in the logical 2D array
        for (int row = 0; row < MaxRows; row++)
        {
            int colCount = GetColCount(row);
            for (int col = 0; col < colCount; col++)
            {
                grid[row, col] = null;
            }
        }

        // Destroy every child bubble object (including any mid-pop or mid-fall bubbles)
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }
    }

    public void ResetBoard()
    {
        ClearAllBubbles();
        CreateInitialGrid();
    }

    public void CreateInitialGrid()
    {
        for (int row = 0; row < StartRows; row++)
        {
            int colCount = GetColCount(row);

            for (int col = 0; col < colCount; col++)
            {
                int randomColor = UnityEngine.Random.Range(0, colorPalette.Length);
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