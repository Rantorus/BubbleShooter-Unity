using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class CannonController : MonoBehaviour
{
    [Header("References")]
    public GameManager gameManager;
    public BubbleGrid bubbleGrid;
    public Transform barrelPivot;
    public SpriteRenderer currentBubbleRenderer;
    public SpriteRenderer nextBubbleRenderer;
    public LineRenderer aimLine;
    public BubbleProjectile projectilePrefab;

    [Header("Aim & Shoot Settings")]
    [Range(5f, 30f)]
    public float minAimAngle = 8f;      // Prevents shooting horizontally or downward
    public float aimLineLength = 18f;   // Maximum preview length of the aiming line
    public float shotSpeed = 20f;       // Travel speed of the fired bubble (units/sec)
    public float swapDuration = 0.12f;  // Duration of the visual swap animation

    [Header("Bomb Visual")]
    public Color bombBubbleColor = new Color32(35, 35, 45, 255);

    private Vector2 aimDirection = Vector2.up;
    private int currentColorIndex;
    private int nextColorIndex;
    private bool isShooting;
    private bool isSwapping;

    private Vector3 currentBubbleRestScale = Vector3.one;
    private Vector3 nextBubbleRestScale = new Vector3(0.78f, 0.78f, 1f);

    public Vector2 AimDirection => aimDirection;
    public int CurrentColorIndex => currentColorIndex;
    public int NextColorIndex => nextColorIndex;
    public bool IsBombLoaded { get; private set; }
    public bool IsBusy => isShooting || isSwapping;

    void Awake()
    {
        // Remember the Inspector scales so animations always restore exact resting sizes
        if (currentBubbleRenderer != null)
            currentBubbleRestScale = currentBubbleRenderer.transform.localScale;
        if (nextBubbleRenderer != null)
            nextBubbleRestScale = nextBubbleRenderer.transform.localScale;
    }

    void Update()
    {
        if (gameManager != null && !gameManager.IsPlaying)
            return;

        UpdateAim();
        UpdateAimLine();
        HandleSwapInput();
        HandleShootInput();
    }

    public void ResetCannon()
    {
        StopAllCoroutines();
        isShooting = false;
        isSwapping = false;
        IsBombLoaded = false;

        if (barrelPivot != null)
            barrelPivot.localScale = Vector3.one;

        ResetBubbleTransforms();

        currentBubbleRenderer.enabled = true;
        if (nextBubbleRenderer != null)
            nextBubbleRenderer.enabled = true;

        SetAimingEnabled(true);

        currentColorIndex = bubbleGrid.GetRandomActiveColorIndex();
        nextColorIndex = bubbleGrid.GetRandomActiveColorIndex();
        UpdateBubbleVisuals();
    }

    public void SetAimingEnabled(bool enabled)
    {
        if (aimLine != null)
            aimLine.enabled = enabled;
    }

    public void LoadBombBubble()
    {
        IsBombLoaded = true;
        UpdateBubbleVisuals();

        if (currentBubbleRenderer != null)
            currentBubbleRenderer.transform.localScale = currentBubbleRestScale * 1.15f;
    }

    private void UpdateBubbleVisuals()
    {
        if (currentBubbleRenderer != null)
        {
            currentBubbleRenderer.color = IsBombLoaded
                ? bombBubbleColor
                : bubbleGrid.colorPalette[currentColorIndex];
        }

        if (nextBubbleRenderer != null)
            nextBubbleRenderer.color = bubbleGrid.colorPalette[nextColorIndex];
    }

    private void ResetBubbleTransforms()
    {
        if (currentBubbleRenderer != null)
        {
            currentBubbleRenderer.transform.localPosition = Vector3.zero;
            currentBubbleRenderer.transform.localScale = currentBubbleRestScale;
        }

        if (nextBubbleRenderer != null)
        {
            nextBubbleRenderer.transform.localPosition = Vector3.zero;
            nextBubbleRenderer.transform.localScale = nextBubbleRestScale;
        }
    }

    private void AdvanceBubbleQueue()
    {
        currentColorIndex = nextColorIndex;
        nextColorIndex = bubbleGrid.GetRandomActiveColorIndex();
        UpdateBubbleVisuals();
    }

    private void HandleSwapInput()
    {
        // Disable swapping while firing, swapping, or holding a loaded Bomb Bubble
        if (IsBusy || IsBombLoaded || Keyboard.current == null)
            return;

        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            StartCoroutine(SwapRoutine());
        }
    }

    private IEnumerator SwapRoutine()
    {
        isSwapping = true;

        // Swap the logical color indices immediately
        int temp = currentColorIndex;
        currentColorIndex = nextColorIndex;
        nextColorIndex = temp;
        UpdateBubbleVisuals();

        // Visually slide both bubbles between the cannon and the left holder tray
        if (currentBubbleRenderer != null && nextBubbleRenderer != null)
        {
            Vector3 currentRestWorld = currentBubbleRenderer.transform.parent.position;
            Vector3 nextRestWorld = nextBubbleRenderer.transform.parent.position;

            float elapsed = 0f;
            while (elapsed < swapDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / swapDuration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                currentBubbleRenderer.transform.position = Vector3.Lerp(nextRestWorld, currentRestWorld, smoothT);
                currentBubbleRenderer.transform.localScale = Vector3.Lerp(nextBubbleRestScale, currentBubbleRestScale, smoothT);

                nextBubbleRenderer.transform.position = Vector3.Lerp(currentRestWorld, nextRestWorld, smoothT);
                nextBubbleRenderer.transform.localScale = Vector3.Lerp(currentBubbleRestScale, nextBubbleRestScale, smoothT);

                yield return null;
            }

            ResetBubbleTransforms();
        }

        isSwapping = false;
    }

    private void HandleShootInput()
    {
        if (IsBusy || Mouse.current == null)
            return;

        // Prevent clicking UI buttons (like Freeze or Bomb) from also firing a bubble
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Shoot();
        }
    }

    private void Shoot()
    {
        isShooting = true;
        bool firingBomb = IsBombLoaded;
        IsBombLoaded = false;

        currentBubbleRenderer.enabled = false;
        ResetBubbleTransforms();
        SetAimingEnabled(false);

        if (barrelPivot != null)
            StartCoroutine(BarrelRecoilRoutine());

        BubbleProjectile projectile = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
        Color projectileColor = firingBomb ? bombBubbleColor : bubbleGrid.colorPalette[currentColorIndex];
        projectile.Launch(currentColorIndex, projectileColor, aimDirection, shotSpeed, bubbleGrid, this, firingBomb);
    }

    // Playful squash-and-stretch recoil animation when the cannon fires
    private IEnumerator BarrelRecoilRoutine()
    {
        Vector3 squashed = new Vector3(1.16f, 0.82f, 1f);
        barrelPivot.localScale = squashed;

        float duration = 0.1f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            barrelPivot.localScale = Vector3.Lerp(squashed, Vector3.one, elapsed / duration);
            yield return null;
        }

        barrelPivot.localScale = Vector3.one;
    }

    public void OnProjectileHit(BubbleProjectile projectile)
    {
        bool wasBankShot = projectile.HasBounced;
        bool wasBombShot = projectile.IsBomb;
        Vector2 hitPos = projectile.transform.position;

        if (wasBombShot)
        {
            Destroy(projectile.gameObject);

            // Bomb explodes in an area instead of snapping onto the grid
            StartCoroutine(bubbleGrid.ResolveBombRoutine(hitPos, (poppedCount, droppedCount) =>
            {
                if (gameManager != null)
                    gameManager.OnShotResolved(false, poppedCount, droppedCount, wasBankShot, true);

                // Restore the player's regular bubble without consuming it
                if (gameManager == null || gameManager.IsPlaying)
                    FinishTurn(advanceQueue: false);
            }));

            return;
        }

        // Normal shot: snap into the nearest valid empty hex cell
        Bubble placedBubble = bubbleGrid.SnapBubble(hitPos, projectile.ColorIndex);
        Destroy(projectile.gameObject);

        bool placementFailed = (placedBubble == null);

        StartCoroutine(bubbleGrid.ResolveShotRoutine(placedBubble, (poppedCount, droppedCount) =>
        {
            if (gameManager != null)
                gameManager.OnShotResolved(placementFailed, poppedCount, droppedCount, wasBankShot, false);

            if (gameManager == null || gameManager.IsPlaying)
                FinishTurn(advanceQueue: true);
        }));
    }

    private void FinishTurn(bool advanceQueue)
    {
        isShooting = false;
        currentBubbleRenderer.enabled = true;
        SetAimingEnabled(true);

        if (advanceQueue)
            AdvanceBubbleQueue();
        else
            UpdateBubbleVisuals();
    }

    private void UpdateAim()
    {
        if (Mouse.current == null || Camera.main == null)
            return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);

        Vector2 delta = mouseWorldPos - (Vector2)transform.position;

        if (delta.y < 0f)
            delta.y = 0f;

        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        angle = Mathf.Clamp(angle, minAimAngle, 180f - minAimAngle);

        float rad = angle * Mathf.Deg2Rad;
        aimDirection = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        barrelPivot.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
    }

    private void UpdateAimLine()
    {
        if (aimLine == null || !aimLine.enabled || bubbleGrid == null)
            return;

        float radius = BubbleGrid.BubbleDiameter * 0.5f;
        float minX = BubbleGrid.LeftWallX + radius;
        float maxX = BubbleGrid.RightWallX - radius;
        float maxY = BubbleGrid.TopWallY - radius;

        Vector2 currentPos = transform.position;
        Vector2 dir = aimDirection;
        float stepSize = 0.2f;
        float traveled = 0f;
        int bounces = 0;

        List<Vector3> points = new List<Vector3> { currentPos };

        while (traveled < aimLineLength)
        {
            currentPos += dir * stepSize;
            traveled += stepSize;

            if (currentPos.x <= minX)
            {
                currentPos.x = minX;
                points.Add(currentPos);
                if (bounces >= 1)
                    break;
                dir.x = Mathf.Abs(dir.x);
                bounces++;
            }
            else if (currentPos.x >= maxX)
            {
                currentPos.x = maxX;
                points.Add(currentPos);
                if (bounces >= 1)
                    break;
                dir.x = -Mathf.Abs(dir.x);
                bounces++;
            }

            if (currentPos.y >= maxY || bubbleGrid.HasBubbleCollision(currentPos))
            {
                if (currentPos.y > maxY)
                    currentPos.y = maxY;
                break;
            }
        }

        points.Add(currentPos);

        aimLine.positionCount = points.Count;
        aimLine.SetPositions(points.ToArray());
    }
}