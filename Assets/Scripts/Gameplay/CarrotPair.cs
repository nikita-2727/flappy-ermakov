using UnityEngine;

public class CarrotPair : MonoBehaviour
{
    [SerializeField] private Transform topCarrot;
    [SerializeField] private Transform bottomCarrot;
    [SerializeField] private SpriteRenderer topRenderer;
    [SerializeField] private SpriteRenderer bottomRenderer;

    [Header("Границы игрового поля")]
    [SerializeField] private float topWorldY = 5f;
    [SerializeField] private float bottomWorldY = -5f;
    [SerializeField] private float horizontalWorldX = 8.9f;

    [Header("Появление и исчезновение")]
    [SerializeField] private float entryStart = 9.5f;
    [SerializeField] private float entryEnd = 7.5f;
    [SerializeField] private float exitStart = 7.3f;
    [SerializeField] private float exitEnd = 9.3f;
    [SerializeField] private float verticalEntryStart = 5.5f;
    [SerializeField] private float verticalEntryEnd = 3.4f;
    [SerializeField] private float verticalExitStart = 3.3f;
    [SerializeField] private float verticalExitEnd = 5.3f;
    [SerializeField] private float hideShift = 12f;
    [SerializeField] private float verticalThickness = 5.5f;

    [Header("Фантом")]
    [SerializeField] private float phantomBlinkInterval = 0.09f;

    private Vector3 topBaseLocalPosition;
    private Vector3 bottomBaseLocalPosition;
    private CarrotDirection direction = CarrotDirection.Left;
    private bool horizontalAxis = true;
    private bool configured;

    private Rigidbody2D rb;
    private Transform birdTransform;

    private float currentGapSize;
    private float currentCenter;
    private float baseGapSize;
    private float baseCenter;
    private bool dynamicGapEnabled;
    private float dynamicGapAmplitude = 0.3f;
    private float dynamicCenterAmplitude = 0.9f;
    private float dynamicOscillationSpeed = 1.6f;
    private float dynamicPhase;

    private bool isPhantom;
    private bool phantomResolved;
    private float phantomCenterRange;
    private float phantomTriggerDistance = 3.5f;
    private float phantomBlinkTimer;
    private bool phantomVisible;
    private Collider2D[] phantomColliders;

    public int GetDirectionSign()
    {
        switch (direction)
        {
            case CarrotDirection.Right: return 1;
            case CarrotDirection.Left: return -1;
            case CarrotDirection.Up: return 1;
            default: return -1;
        }
    }

    public float CurrentGapSize => currentGapSize;
    public float CurrentCenter => currentCenter;
    public bool IsPhantom => isPhantom;
    public bool IsPhantomPending => isPhantom && !phantomResolved;

    public float PredictCenterAt(float absoluteTime)
    {
        if (!dynamicGapEnabled) return baseCenter;

        float t = absoluteTime * dynamicOscillationSpeed + dynamicPhase;
        return baseCenter + Mathf.Sin(t) * dynamicCenterAmplitude;
    }

    /// <summary>
    /// Безопасная координата Y снаружи гэпа (с учётом динамического смещения и размера),
    /// чтобы летящая морковка не попадала в зону целевого прохода.
    /// </summary>
    public float GetOutsideGapY(float flyerHalfThickness, float clearance, int side)
    {
        float halfGap = baseGapSize * 0.5f;
        float centerExtent = 0f;

        if (dynamicGapEnabled)
        {
            halfGap += dynamicGapAmplitude * 0.5f;
            centerExtent = dynamicCenterAmplitude;
        }

        float distance = centerExtent + halfGap + flyerHalfThickness + clearance;
        return baseCenter + (side >= 0 ? distance : -distance);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        BirdController bird = FindAnyObjectByType<BirdController>();
        if (bird != null) birdTransform = bird.transform;
    }

    /// <summary>
    /// Обычная вертикальная пара, которая едет влево или вправо.
    /// </summary>
    public void Setup(float gapSize, float centerY, CarrotDirection newDirection)
    {
        direction = newDirection;
        horizontalAxis = true;
        baseGapSize = gapSize;
        baseCenter = centerY;
        currentGapSize = gapSize;
        currentCenter = centerY;
        transform.rotation = Quaternion.identity;

        ApplyGeometry(gapSize, centerY);

        configured = true;
        ApplyReveal(0f);
    }

    /// <summary>
    /// Пара повёрнута на 90 градусов: морковки горизонтальные, проход тоже.
    /// Пара едет вверх или вниз, а её ворота перекрывают экран слева и справа.
    /// </summary>
    public void SetupVertical(float gapSize, float centerX, CarrotDirection newDirection)
    {
        direction = newDirection;
        horizontalAxis = false;
        baseGapSize = gapSize;
        baseCenter = centerX;
        currentGapSize = gapSize;
        currentCenter = centerX;
        transform.rotation = Quaternion.Euler(0f, 0f, 90f);

        ApplyGeometry(gapSize, centerX);

        configured = true;
        ApplyReveal(0f);
    }

    /// <summary>
    /// Включает постоянное изменение размеров морковок и смещение прохода.
    /// </summary>
    public void EnableDynamicGap(float centerAmplitude, float gapAmplitude, float speed, float phase)
    {
        dynamicGapEnabled = true;
        dynamicCenterAmplitude = Mathf.Max(0f, centerAmplitude);
        dynamicGapAmplitude = Mathf.Max(0f, gapAmplitude);
        dynamicOscillationSpeed = Mathf.Max(0.05f, speed);
        dynamicPhase = phase;
    }

    private void ApplyGeometry(float gapSize, float center)
    {
        currentGapSize = gapSize;
        currentCenter = center;
        float centerShift = center - baseCenter;

        float topBaseHeight = Mathf.Max(0.0001f, topRenderer.sprite.bounds.size.y);
        float bottomBaseHeight = Mathf.Max(0.0001f, bottomRenderer.sprite.bounds.size.y);

        Vector3 topScale = topCarrot.localScale;
        Vector3 bottomScale = bottomCarrot.localScale;

        if (horizontalAxis)
        {
            float topInner = center + gapSize * 0.5f;
            float bottomInner = center - gapSize * 0.5f;

            float topHeight = Mathf.Max(0.5f, topWorldY - topInner);
            float bottomHeight = Mathf.Max(0.5f, bottomInner - bottomWorldY);

            topScale.y = topHeight / topBaseHeight;
            bottomScale.y = bottomHeight / bottomBaseHeight;

            topBaseLocalPosition = new Vector3(0f, centerShift + gapSize * 0.5f + topHeight * 0.5f, 0f);
            bottomBaseLocalPosition = new Vector3(0f, centerShift - gapSize * 0.5f - bottomHeight * 0.5f, 0f);
        }
        else
        {
            float leftInner = center - gapSize * 0.5f;
            float rightInner = center + gapSize * 0.5f;

            float leftLength = Mathf.Max(0.5f, leftInner + horizontalWorldX);
            float rightLength = Mathf.Max(0.5f, horizontalWorldX - rightInner);

            float thickness = Mathf.Max(1f, verticalThickness);
            topScale.x = thickness;
            topScale.y = leftLength / topBaseHeight;
            bottomScale.x = thickness;
            bottomScale.y = rightLength / bottomBaseHeight;

            topBaseLocalPosition = new Vector3(0f, -centerShift + gapSize * 0.5f + leftLength * 0.5f, 0f);
            bottomBaseLocalPosition = new Vector3(0f, -centerShift - gapSize * 0.5f - rightLength * 0.5f, 0f);
        }

        topCarrot.localScale = topScale;
        bottomCarrot.localScale = bottomScale;
    }

    /// <summary>
    /// Включает режим фантома: пара мигает и не наносит урон,
    /// пока не приблизится к птице. Затем проход резко переносится.
    /// </summary>
    public void MakePhantom(float centerRange, float triggerDistance)
    {
        isPhantom = true;
        phantomResolved = false;
        phantomCenterRange = Mathf.Max(0f, centerRange);
        phantomTriggerDistance = Mathf.Max(0.5f, triggerDistance);

        phantomColliders = GetComponentsInChildren<Collider2D>(true);
        foreach (Collider2D collider in phantomColliders)
        {
            if (collider != null) collider.enabled = false;
        }

        phantomVisible = false;
        phantomBlinkTimer = 0f;
        SetRenderersEnabled(false);
    }

    private void Update()
    {
        if (!configured) return;

        if (dynamicGapEnabled)
        {
            float t = Time.time * dynamicOscillationSpeed + dynamicPhase;
            float dynamicGap = Mathf.Max(1.9f, baseGapSize + Mathf.Sin(t * 1.35f + 0.7f) * dynamicGapAmplitude);
            float dynamicCenter = baseCenter + Mathf.Sin(t) * dynamicCenterAmplitude;
            ApplyGeometry(dynamicGap, dynamicCenter);
        }

        Vector3 position = transform.position;
        float axisPosition = horizontalAxis ? position.x : position.y;

        float useEntryStart = horizontalAxis ? entryStart : verticalEntryStart;
        float useEntryEnd = horizontalAxis ? entryEnd : verticalEntryEnd;
        float useExitStart = horizontalAxis ? exitStart : verticalExitStart;
        float useExitEnd = horizontalAxis ? exitEnd : verticalExitEnd;

        float entryFrom;
        float entryTo;
        float exitFrom;
        float exitTo;

        switch (direction)
        {
            case CarrotDirection.Right:
                entryFrom = -useEntryStart;
                entryTo = -useEntryEnd;
                exitFrom = useExitStart;
                exitTo = useExitEnd;
                break;

            case CarrotDirection.Up:
                entryFrom = -useEntryStart;
                entryTo = -useEntryEnd;
                exitFrom = useExitStart;
                exitTo = useExitEnd;
                break;

            case CarrotDirection.Down:
                entryFrom = useEntryStart;
                entryTo = useEntryEnd;
                exitFrom = -useExitStart;
                exitTo = -useExitEnd;
                break;

            default:
                entryFrom = useEntryStart;
                entryTo = useEntryEnd;
                exitFrom = -useExitStart;
                exitTo = -useExitEnd;
                break;
        }

        float entry = Mathf.Clamp01(Mathf.InverseLerp(entryFrom, entryTo, axisPosition));
        float exit = Mathf.Clamp01(Mathf.InverseLerp(exitFrom, exitTo, axisPosition));

        float reveal = Mathf.SmoothStep(0f, 1f, entry) * (1f - Mathf.SmoothStep(0f, 1f, exit));
        ApplyReveal(reveal);

        if (isPhantom && !phantomResolved) UpdatePhantom();
    }

    private void UpdatePhantom()
    {
        if (birdTransform == null)
        {
            BirdController bird = FindAnyObjectByType<BirdController>();
            if (bird != null) birdTransform = bird.transform;
        }

        phantomBlinkTimer -= Time.deltaTime;
        if (phantomBlinkTimer <= 0f)
        {
            phantomBlinkTimer = Mathf.Max(0.03f, phantomBlinkInterval);
            phantomVisible = !phantomVisible;
            SetRenderersEnabled(phantomVisible);
        }

        if (birdTransform != null && IsApproachingBird())
        {
            ResolvePhantom();
        }
    }

    private bool IsApproachingBird()
    {
        Vector3 birdPosition = birdTransform.position;
        Vector3 position = transform.position;

        switch (direction)
        {
            case CarrotDirection.Left:
                return position.x >= birdPosition.x &&
                       position.x - birdPosition.x <= phantomTriggerDistance;

            case CarrotDirection.Right:
                return position.x <= birdPosition.x &&
                       birdPosition.x - position.x <= phantomTriggerDistance;

            case CarrotDirection.Up:
            {
                float triggerY = Mathf.Max(birdPosition.y - phantomTriggerDistance, -4.4f);
                return position.y <= birdPosition.y && position.y >= triggerY;
            }

            default: // Down
            {
                float triggerY = Mathf.Min(birdPosition.y + phantomTriggerDistance, 4.4f);
                return position.y >= birdPosition.y && position.y <= triggerY;
            }
        }
    }

    private void ResolvePhantom()
    {
        phantomResolved = true;

        SetRenderersEnabled(true);

        if (phantomColliders != null)
        {
            foreach (Collider2D collider in phantomColliders)
            {
                if (collider != null) collider.enabled = true;
            }
        }

        float newCenter = PickNewCenter();
        Relocate(currentGapSize, newCenter);
    }

    private float PickNewCenter()
    {
        if (phantomCenterRange <= 0.01f) return currentCenter;

        float newCenter = Random.Range(-phantomCenterRange, phantomCenterRange);
        for (int i = 0; i < 6; i++)
        {
            if (Mathf.Abs(newCenter - currentCenter) >= 0.45f) break;
            newCenter = Random.Range(-phantomCenterRange, phantomCenterRange);
        }

        return newCenter;
    }

    private void Relocate(float gapSize, float center)
    {
        Vector3 position = transform.position;
        if (horizontalAxis) position.y = center;
        else position.x = center;

        transform.position = position;
        if (rb != null) rb.position = new Vector2(position.x, position.y);

        baseGapSize = gapSize;
        baseCenter = center;
        ApplyGeometry(gapSize, center);

        ApplyReveal(1f);
    }

    private void SetRenderersEnabled(bool enabled)
    {
        if (topRenderer != null) topRenderer.enabled = enabled;
        if (bottomRenderer != null) bottomRenderer.enabled = enabled;
    }

    private void ApplyReveal(float reveal)
    {
        float offset = hideShift * (1f - Mathf.Clamp01(reveal));

        topCarrot.localPosition = topBaseLocalPosition + Vector3.up * offset;
        bottomCarrot.localPosition = bottomBaseLocalPosition - Vector3.up * offset;
    }
}
