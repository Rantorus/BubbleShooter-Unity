using UnityEngine;

public class Bubble : MonoBehaviour
{
    public int colorIndex; // 0: Yellow, 1: Blue, 2: Orange, 3: Red, 4: Purple, 5: Green
    public int row;        // Grid row index (0 = top row)
    public int col;        // Grid column index (0 = leftmost column)

    private SpriteRenderer spriteRenderer;

    void Awake()
    {
        // Awake runs immediately upon Instantiate, ensuring spriteRenderer is ready before Setup is called
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Setup(int row, int col, int colorIndex, Color visualColor)
    {
        this.row = row;
        this.col = col;
        this.colorIndex = colorIndex;
        spriteRenderer.color = visualColor;
    }
}