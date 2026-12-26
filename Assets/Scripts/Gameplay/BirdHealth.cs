using UnityEngine;

public class BirdHealth : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float invulnerabilityDuration = 1f;
    [SerializeField] private float flashInterval = 0.08f;
    [SerializeField] private float groundY = -4.68f;
    [SerializeField] private float floorBounceForce = 7f;

    private bool isInvulnerable;
    private bool externalInvulnerable;
    private Rigidbody2D rb;
    private CircleCollider2D hitCollider;
    private readonly Collider2D[] overlapResults = new Collider2D[16];
    private ContactFilter2D overlapFilter;
    private float spriteHalfHeight;
    private float invulnerableUntil;
    private float nextFlashTime;
    private float floorCooldown;
    private bool wasOverlappingCarrot;

    public bool IsInvulnerable => isInvulnerable || externalInvulnerable;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        hitCollider = GetComponent<CircleCollider2D>();

        overlapFilter = new ContactFilter2D();
        overlapFilter.useTriggers = true;
        overlapFilter.useLayerMask = false;

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) spriteHalfHeight = spriteRenderer.bounds.extents.y;
    }

    private void Reset()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void ResetForNewGame()
    {
        isInvulnerable = false;
        externalInvulnerable = false;
        invulnerableUntil = 0f;
        nextFlashTime = 0f;
        floorCooldown = 0f;
        wasOverlappingCarrot = false;

        if (spriteRenderer != null) spriteRenderer.enabled = true;
    }

    /// <summary>
    /// Полная защита на время переворота. Не путать с обычной неуязвимостью после удара.
    /// </summary>
    public void SetExternalInvulnerable(bool value)
    {
        externalInvulnerable = value;

        if (!value) return;

        isInvulnerable = false;
        invulnerableUntil = 0f;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
    }

    public void EnsureVisible()
    {
        isInvulnerable = false;
        invulnerableUntil = 0f;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
    }

    private void Update()
    {
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;

        // В god-режиме не мигаем: урон не уменьшает жизни.
        if (GameManager.Instance.GodMode && isInvulnerable)
        {
            EndInvulnerability();
        }

        if (isInvulnerable) UpdateInvulnerability();

        if (floorCooldown > 0f) floorCooldown -= Time.deltaTime;

        if (floorCooldown <= 0f)
        {
            // Пол находится со стороны, куда тянет гравитация:
            // обычная гравитация — снизу, инвертированная (Fall) — сверху.
            bool gravityUp = rb != null && rb.gravityScale < 0f;
            if (gravityUp)
            {
                if (transform.position.y + spriteHalfHeight >= -groundY) HandleFloor(true);
            }
            else
            {
                if (transform.position.y - spriteHalfHeight <= groundY) HandleFloor(false);
            }
        }

        UpdateCarrotOverlap();
    }

    private void UpdateInvulnerability()
    {
        if (Time.time >= invulnerableUntil)
        {
            EndInvulnerability();
            return;
        }

        if (Time.time >= nextFlashTime)
        {
            nextFlashTime = Time.time + Mathf.Max(0.03f, flashInterval);
            if (spriteRenderer != null) spriteRenderer.enabled = !spriteRenderer.enabled;
        }
    }

    private void EndInvulnerability()
    {
        isInvulnerable = false;
        invulnerableUntil = 0f;
        if (spriteRenderer != null) spriteRenderer.enabled = true;
    }

    private void HandleFloor(bool topSide)
    {
        bool protectedByInvulnerability = isInvulnerable || externalInvulnerable;

        if (!protectedByInvulnerability)
        {
            GameManager.Instance.LoseLife();
        }

        if (GameManager.Instance.State != GameState.Playing) return;

        // Ставим птицу ровно на пол со стороны гравитации и подбрасываем вверх/вниз.
        if (topSide)
        {
            float safeY = -groundY - spriteHalfHeight - 0.03f;
            rb.position = new Vector2(rb.position.x, safeY);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -floorBounceForce);
        }
        else
        {
            float safeY = groundY + spriteHalfHeight + 0.03f;
            rb.position = new Vector2(rb.position.x, safeY);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, floorBounceForce);
        }

        if (!protectedByInvulnerability) StartInvulnerability();
        floorCooldown = 0.25f;
    }

    private void UpdateCarrotOverlap()
    {
        // Урон считается вручную по форме коллайдера птицы, не полагаясь на OnTriggerEnter2D:
        // так триггерная зона работает стабильно при любых кинематических телах и слоях.
        // Срабатывание — по входу в морковку (а не каждый кадр), чтобы в god-режиме
        // не было бесконечной тряски, пока птица пролетает сквозь препятствие.
        bool overlappingNow = FindOverlappingCarrot();

        if (overlappingNow && !wasOverlappingCarrot && !externalInvulnerable && !isInvulnerable)
        {
            GameManager.Instance.LoseLife();
            if (GameManager.Instance.State == GameState.Playing)
            {
                StartInvulnerability();
            }
        }

        wasOverlappingCarrot = overlappingNow;
    }

    private bool FindOverlappingCarrot()
    {
        float scale = Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
        float radius = (hitCollider != null ? hitCollider.radius : 0.55f) * scale;
        Vector2 center = rb != null ? rb.position : (Vector2)transform.position;
        if (hitCollider != null) center += hitCollider.offset * scale;

        int count = Physics2D.OverlapCircle(center, radius, overlapFilter, overlapResults);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = overlapResults[i];
            if (hit == null || hit.gameObject == gameObject) continue;
            if (hit.GetComponentInParent<CarrotMover>() != null) return true;
            if (hit.GetComponentInParent<FlyingCarrot>() != null) return true;
        }

        return false;
    }

    private void StartInvulnerability()
    {
        if (GameManager.Instance != null && GameManager.Instance.GodMode)
        {
            if (spriteRenderer != null) spriteRenderer.enabled = true;
            isInvulnerable = false;
            return;
        }

        if (isInvulnerable) return;

        isInvulnerable = true;
        invulnerableUntil = Time.time + invulnerabilityDuration;
        nextFlashTime = Time.time + Mathf.Max(0.03f, flashInterval);
    }
}
