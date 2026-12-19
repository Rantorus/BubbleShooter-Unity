using UnityEngine;

public class BubbleProjectile : MonoBehaviour
{
    public int ColorIndex { get; private set; }
    public bool HasBounced { get; private set; }
    public bool IsBomb { get; private set; }

    private SpriteRenderer spriteRenderer;
    private BubbleGrid bubbleGrid;
    private CannonController owner;
    private Vector2 direction;
    private float speed;
    private bool isLaunched;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Launch(int colorIndex, Color visualColor, Vector2 startDirection, float moveSpeed, BubbleGrid grid, CannonController cannon, bool isBomb = false)
    {
        ColorIndex = colorIndex;
        HasBounced = false;
        IsBomb = isBomb;
        spriteRenderer.color = visualColor;
        direction = startDirection.normalized;
        speed = moveSpeed;
        bubbleGrid = grid;
        owner = cannon;
        isLaunched = true;
    }

    void Update()
    {
        if (!isLaunched)
            return;

        float radius = BubbleGrid.BubbleDiameter * 0.5f;
        float minX = BubbleGrid.LeftWallX + radius;
        float maxX = BubbleGrid.RightWallX - radius;
        float maxY = BubbleGrid.TopWallY - radius;

        // Break movement into small sub-steps so fast bubbles never tunnel into the grid
        float totalDistance = speed * Time.deltaTime;
        float maxStep = 0.15f;
        int steps = Mathf.Max(1, Mathf.CeilToInt(totalDistance / maxStep));
        float stepDistance = totalDistance / steps;

        Vector2 pos = transform.position;

        for (int i = 0; i < steps; i++)
        {
            pos += direction * stepDistance;

            // Left wall bounce
            if (pos.x <= minX)
            {
                pos.x = minX + (minX - pos.x);
                direction.x = Mathf.Abs(direction.x);
                HasBounced = true;
            }
            // Right wall bounce
            else if (pos.x >= maxX)
            {
                pos.x = maxX - (pos.x - maxX);
                direction.x = -Mathf.Abs(direction.x);
                HasBounced = true;
            }

            // Stop when hitting the top ceiling or touching any bubble on the grid
            if (pos.y >= maxY || bubbleGrid.HasBubbleCollision(pos))
            {
                if (pos.y > maxY)
                    pos.y = maxY;

                transform.position = pos;
                StopAndNotify();
                return;
            }
        }

        transform.position = pos;
    }

    private void StopAndNotify()
    {
        isLaunched = false;
        owner.OnProjectileHit(this);
    }
}