using UnityEngine;

public class BubbleProjectile : MonoBehaviour
{
    public int ColorIndex { get; private set; }
    public bool HasBounced { get; private set; }

    private SpriteRenderer spriteRenderer;
    private CannonController owner;
    private Vector2 direction;
    private float speed;
    private bool isLaunched;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Launch(int colorIndex, Color visualColor, Vector2 startDirection, float moveSpeed, CannonController cannon)
    {
        ColorIndex = colorIndex;
        HasBounced = false;
        spriteRenderer.color = visualColor;
        direction = startDirection.normalized;
        speed = moveSpeed;
        owner = cannon;
        isLaunched = true;
    }

    void Update()
    {
        if (!isLaunched)
            return;

        // Move the bubble smoothly independent of frame rate
        Vector2 pos = transform.position;
        pos += direction * speed * Time.deltaTime;

        float radius = BubbleGrid.BubbleDiameter * 0.5f;
        float minX = BubbleGrid.LeftWallX + radius;
        float maxX = BubbleGrid.RightWallX - radius;
        float maxY = BubbleGrid.TopWallY - radius;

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

        transform.position = pos;

        // Top ceiling hit (in Stage 4 this will snap to the grid instead of disappearing)
        if (pos.y >= maxY)
        {
            pos.y = maxY;
            transform.position = pos;
            StopAndNotify();
        }
    }

    private void StopAndNotify()
    {
        isLaunched = false;
        owner.OnProjectileHit(this);
    }
}