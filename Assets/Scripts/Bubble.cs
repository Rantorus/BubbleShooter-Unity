using System.Collections;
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

    // Plays a quick scale pop animation and destroys the bubble
    public void PlayPopAnimation()
    {
        StartCoroutine(PopRoutine());
    }

    // Plays a gravity drop animation for detached floating bubbles and destroys them off-screen
    public void PlayFallAnimation()
    {
        // Draw falling bubbles in front of the board and finish line
        spriteRenderer.sortingOrder = 5;
        StartCoroutine(FallRoutine());
    }

    private IEnumerator PopRoutine()
    {
        float duration = 0.12f;
        float elapsed = 0f;
        Vector3 startScale = transform.localScale;
        Vector3 peakScale = startScale * 1.25f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            // Briefly expand, then shrink to zero for a snappy pop feel
            if (t < 0.35f)
                transform.localScale = Vector3.Lerp(startScale, peakScale, t / 0.35f);
            else
                transform.localScale = Vector3.Lerp(peakScale, Vector3.zero, (t - 0.35f) / 0.65f);

            yield return null;
        }

        Destroy(gameObject);
    }

    private IEnumerator FallRoutine()
    {
        // Small upward hop and slight horizontal drift before falling
        float velocityX = Random.Range(-1.5f, 1.5f);
        float velocityY = Random.Range(1.5f, 3.0f);
        float gravity = 28f;

        while (transform.position.y > -10.5f)
        {
            velocityY -= gravity * Time.deltaTime;
            transform.position += new Vector3(velocityX, velocityY, 0f) * Time.deltaTime;
            yield return null;
        }

        Destroy(gameObject);
    }
}