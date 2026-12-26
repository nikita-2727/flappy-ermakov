using UnityEngine;

public class BackgroundController : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite horizontalSprite;
    [SerializeField] private Sprite verticalSprite;

    [Header("Прокрутка под музыку")]
    [SerializeField] private float scrollSpeedFactor = 0.55f;
    [SerializeField] private float minScrollSpeed = 0.5f;
    [SerializeField] private float maxScrollSpeed = 6f;
    // Небольшой запас по краям, чтобы тряска камеры не открывала фон камеры.
    [SerializeField] private float overscan = 1.06f;

    [Header("Пульс фона под музыку")]
    [SerializeField] private float energyZoom = 0.035f;
    [SerializeField] private float beatZoom = 0.02f;
    [SerializeField] private float zoomSmoothTime = 0.12f;

    private SpriteRenderer secondRenderer;
    private Transform copyTransform;
    private bool initialized;
    private PerspectiveMode lastMode = (PerspectiveMode)(-1);

    private bool horizontal;
    private int directionSign = 1;
    private float tileWidth;
    private float tileHeight;
    private float baseLocalScale = 1f;
    private float currentPulse = 1f;

    private void Reset()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Awake()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) return;

        Transform copy = transform.Find("BackgroundCopy");
        if (copy == null)
        {
            GameObject copyObject = new GameObject("BackgroundCopy");
            copy = copyObject.transform;
            copy.SetParent(transform, false);
        }

        copyTransform = copy;
        secondRenderer = copyTransform.GetComponent<SpriteRenderer>();
        if (secondRenderer == null) secondRenderer = copyTransform.gameObject.AddComponent<SpriteRenderer>();

        initialized = true;
    }

    private void Update()
    {
        if (!initialized) return;

        PerspectiveMode mode = PerspectiveDirector.Instance != null
            ? PerspectiveDirector.Instance.CurrentMode
            : PerspectiveMode.Normal;

        if (mode != lastMode)
        {
            ApplyMode(mode);
        }

        float musicSpeed = SpeedController.Instance != null
            ? SpeedController.Instance.CurrentSpeed
            : 2.8f;

        float scrollSpeed = Mathf.Clamp(
            musicSpeed * scrollSpeedFactor,
            minScrollSpeed,
            maxScrollSpeed);

        float deltaTime = Time.deltaTime;
        if (deltaTime > 0f)
        {
            float energy = MusicAnalyzer.Instance != null ? Mathf.Clamp01(MusicAnalyzer.Instance.Energy01) : 0f;
            float beat = MusicAnalyzer.Instance != null ? Mathf.Clamp01(MusicAnalyzer.Instance.BeatPulse) : 0f;
            float pulseTarget = 1f + energy * energyZoom + beat * beatZoom;

            if (GameManager.Instance != null && GameManager.Instance.State == GameState.Menu)
            {
                pulseTarget = 1.015f + Mathf.Sin(Time.time * 0.8f) * 0.01f;
            }

            float pulseK = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.02f, zoomSmoothTime));
            currentPulse = Mathf.Lerp(currentPulse, Mathf.Max(1f, pulseTarget), pulseK);
            transform.localScale = new Vector3(baseLocalScale * currentPulse, baseLocalScale * currentPulse, 1f);
        }

        float effectiveTileWidth = tileWidth * currentPulse;
        float effectiveTileHeight = tileHeight * currentPulse;

        Vector3 position = transform.position;

        if (horizontal)
        {
            position.x += directionSign * scrollSpeed * deltaTime;

            if (directionSign > 0 && position.x >= effectiveTileWidth) position.x -= effectiveTileWidth;
            else if (directionSign < 0 && position.x <= -effectiveTileWidth) position.x += effectiveTileWidth;
        }
        else
        {
            position.y += directionSign * scrollSpeed * deltaTime;

            if (directionSign > 0 && position.y >= effectiveTileHeight) position.y -= effectiveTileHeight;
            else if (directionSign < 0 && position.y <= -effectiveTileHeight) position.y += effectiveTileHeight;
        }

        transform.position = position;
    }

    private void ApplyMode(PerspectiveMode mode)
    {
        lastMode = mode;

        Sprite sprite;
        switch (mode)
        {
            case PerspectiveMode.Mirror:
                horizontal = true;
                directionSign = 1;
                sprite = horizontalSprite;
                break;

            case PerspectiveMode.Fall:
                horizontal = false;
                directionSign = 1;
                sprite = verticalSprite;
                break;

            case PerspectiveMode.Rise:
                horizontal = false;
                directionSign = -1;
                sprite = verticalSprite;
                break;

            default:
                horizontal = true;
                directionSign = -1;
                sprite = horizontalSprite;
                break;
        }

        if (sprite == null) sprite = spriteRenderer.sprite;
        if (sprite == null) return;

        Camera camera = Camera.main;
        float targetHeight = camera != null ? camera.orthographicSize * 2f : 10f;
        float aspect = camera != null ? camera.aspect : 16f / 9f;
        float targetWidth = targetHeight * aspect;

        float overscanFactor = Mathf.Max(1f, overscan);
        float scale;
        if (horizontal)
        {
            scale = targetHeight * overscanFactor / Mathf.Max(0.0001f, sprite.bounds.size.y);
            tileWidth = sprite.bounds.size.x * scale;
            tileHeight = 0f;
        }
        else
        {
            scale = targetWidth * overscanFactor / Mathf.Max(0.0001f, sprite.bounds.size.x);
            tileHeight = sprite.bounds.size.y * scale;
            tileWidth = 0f;
        }

        baseLocalScale = scale;
        transform.localScale = new Vector3(scale * currentPulse, scale * currentPulse, 1f);
        transform.rotation = Quaternion.identity;
        transform.position = new Vector3(0f, 0f, transform.position.z);

        spriteRenderer.sprite = sprite;
        secondRenderer.sprite = sprite;
        secondRenderer.color = spriteRenderer.color;
        secondRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
        secondRenderer.sortingOrder = spriteRenderer.sortingOrder;
        secondRenderer.sharedMaterial = spriteRenderer.sharedMaterial;

        if (horizontal)
        {
            copyTransform.localPosition = new Vector3(
                directionSign > 0 ? -sprite.bounds.size.x : sprite.bounds.size.x,
                0f,
                0f);
        }
        else
        {
            copyTransform.localPosition = new Vector3(
                0f,
                directionSign > 0 ? -sprite.bounds.size.y : sprite.bounds.size.y,
                0f);
        }

        copyTransform.localRotation = Quaternion.identity;
        copyTransform.localScale = Vector3.one;
    }
}
