using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CannonController : MonoBehaviour
{
    [Header("References")]
    public BubbleGrid bubbleGrid;
    public Transform barrelPivot;
    public SpriteRenderer currentBubbleRenderer;
    public LineRenderer aimLine;
    public BubbleProjectile projectilePrefab;

    [Header("Aim & Shoot Settings")]
    [Range(5f, 30f)]
    public float minAimAngle = 8f;      // Prevents shooting horizontally or downward
    public float aimLineLength = 14f;   // Maximum preview length of the aiming line
    public float shotSpeed = 20f;       // Travel speed of the fired bubble (units/sec)

    private Vector2 aimDirection = Vector2.up;
    private int currentColorIndex;
    private bool isShooting;

    public Vector2 AimDirection => aimDirection;
    public int CurrentColorIndex => currentColorIndex;

    void Start()
    {
        LoadRandomBubble();
    }

    void Update()
    {
        UpdateAim();
        UpdateAimLine();
        HandleShootInput();
    }

    public void LoadRandomBubble()
    {
        currentColorIndex = Random.Range(0, bubbleGrid.colorPalette.Length);
        currentBubbleRenderer.color = bubbleGrid.colorPalette[currentColorIndex];
    }

    private void HandleShootInput()
    {
        if (isShooting || Mouse.current == null)
            return;

        // Fire when the left mouse button is pressed and no bubble is currently in flight
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        isShooting = true;
        currentBubbleRenderer.enabled = false;

        if (aimLine != null)
            aimLine.enabled = false;

        BubbleProjectile projectile = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
        Color bubbleColor = bubbleGrid.colorPalette[currentColorIndex];
        projectile.Launch(currentColorIndex, bubbleColor, aimDirection, shotSpeed, this);
    }

    public void OnProjectileHit(BubbleProjectile projectile)
    {
        // Temporary debug log to verify wall bounce detection before Stage 4
        if (projectile.HasBounced)
            Debug.Log("Shot hit after a wall bounce! (x1.5 bonus ready)");

        Destroy(projectile.gameObject);

        isShooting = false;
        currentBubbleRenderer.enabled = true;

        if (aimLine != null)
            aimLine.enabled = true;

        LoadRandomBubble();
    }

    private void UpdateAim()
    {
        if (Mouse.current == null || Camera.main == null)
            return;

        // Read mouse position using the Unity 6 New Input System
        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);

        Vector2 delta = mouseWorldPos - (Vector2)transform.position;

        // Keep aim above the cannon so moving the mouse below does not flip sides
        if (delta.y < 0f)
            delta.y = 0f;

        // Convert direction vector to degrees (0 = right, 90 = up, 180 = left)
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        angle = Mathf.Clamp(angle, minAimAngle, 180f - minAimAngle);

        // Rebuild the normalized aim vector from the clamped angle
        float rad = angle * Mathf.Deg2Rad;
        aimDirection = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        // Subtract 90 degrees because the barrel sprite points up (+Y) at 0 rotation
        barrelPivot.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
    }

    private void UpdateAimLine()
    {
        if (aimLine == null || !aimLine.enabled)
            return;

        // Use inner wall bounds so the line reflects where the bubble center actually bounces
        float radius = BubbleGrid.BubbleDiameter * 0.5f;
        float minX = BubbleGrid.LeftWallX + radius;
        float maxX = BubbleGrid.RightWallX - radius;
        float maxY = BubbleGrid.TopWallY - radius;

        Vector2 currentPos = transform.position;
        Vector2 dir = aimDirection;
        float remainingLength = aimLineLength;

        List<Vector3> points = new List<Vector3> { currentPos };

        // Draw up to 2 segments: initial path + 1 wall bounce reflection
        for (int segment = 0; segment < 2; segment++)
        {
            float tTop = (maxY - currentPos.y) / dir.y;
            float tWall = float.MaxValue;

            if (dir.x > 0.0001f)
                tWall = (maxX - currentPos.x) / dir.x;
            else if (dir.x < -0.0001f)
                tWall = (minX - currentPos.x) / dir.x;

            float step = Mathf.Min(remainingLength, Mathf.Min(tTop, tWall));
            currentPos += dir * step;
            points.Add(currentPos);
            remainingLength -= step;

            // Reflect horizontally if the segment ended at a side wall
            if (Mathf.Approximately(step, tWall) && remainingLength > 0.01f)
                dir.x = -dir.x;
            else
                break;
        }

        aimLine.positionCount = points.Count;
        aimLine.SetPositions(points.ToArray());
    }
}