using UnityEngine;

/// <summary>
/// Процедурная огненная стена на краю экрана, в которую уходят морковки.
/// Стоит на выходе (позади игрока): Normal — слева, Mirror — справа,
/// Fall — сверху, Rise — снизу. Сила и скорость пламени зависят от музыки.
/// </summary>
public class FireWallController : MonoBehaviour
{
    [Header("Рендер")]
    [SerializeField] private Material fireMaterial;
    // Огонь рисуется поверх игрока (Bird sortingOrder = 4) и морковок (1), но под HUD.
    [SerializeField] private int sortingOrder = 6;

    [Header("Геометрия стены (world units)")]
    [SerializeField] private float wallThickness = 2.6f;
    [SerializeField] private float outerOverflow = 0.15f;
    [SerializeField] private float lengthPadding = 2.2f;

    [Header("Реакция на музыку")]
    [SerializeField] private float baseIntensity = 0.35f;
    [SerializeField] private float energyIntensity = 0.45f;
    [SerializeField] private float speedIntensity = 0.25f;
    [SerializeField] private float beatIntensity = 0.15f;
    [SerializeField] private float intensitySmoothTime = 0.18f;
    [SerializeField] private float minUpdateRate = 16f;
    [SerializeField] private float maxUpdateRate = 42f;

    private const int Width = 96;
    private const int Height = 256;
    private const byte MaxHeat = 36;
    private const float PixelsPerUnit = 96f;

    private byte[] heat;
    private Color32[] pixels;
    private Color32[] palette;
    private float[] innerFade;
    private uint rngState = 0x9E3779B9u;
    private int tick;

    private Texture2D texture;
    private Sprite sprite;
    private SpriteRenderer spriteRenderer;
    private Material runtimeMaterial;

    private float smoothedIntensity = 0.35f;
    private float simulationAccumulator;

    private void Awake()
    {
        heat = new byte[Width * Height];
        pixels = new Color32[Width * Height];
        palette = BuildPalette();
        innerFade = new float[Width];
        for (int x = 0; x < Width; x++)
        {
            float t = Mathf.InverseLerp(Width * 0.80f, Width - 1f, x);
            innerFade[x] = 1f - Mathf.SmoothStep(0f, 1f, t);
        }

        texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
        {
            name = "FireWallTexture",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        sprite = Sprite.Create(
            texture,
            new Rect(0f, 0f, Width, Height),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit);
        sprite.name = "FireWallSprite";
        sprite.hideFlags = HideFlags.HideAndDontSave;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null) spriteRenderer = gameObject.AddComponent<SpriteRenderer>();

        if (fireMaterial != null)
        {
            spriteRenderer.sharedMaterial = fireMaterial;
        }
        else
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                runtimeMaterial = new Material(shader);
                spriteRenderer.material = runtimeMaterial;
            }
        }

        spriteRenderer.sprite = sprite;
        spriteRenderer.color = Color.white;
        spriteRenderer.sortingOrder = sortingOrder;

        // Первичный кадр, чтобы стена не была пустой в первом кадре.
        smoothedIntensity = baseIntensity;
        SimulateFire(0f);
        ApplyMode(PerspectiveMode.Normal);
    }

    private void OnDestroy()
    {
        if (sprite != null) Destroy(sprite);
        if (texture != null) Destroy(texture);
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
    }

    private void Update()
    {
        PerspectiveMode mode = PerspectiveDirector.Instance != null
            ? PerspectiveDirector.Instance.CurrentMode
            : PerspectiveMode.Normal;

        // Позиция пересчитывается каждый кадр: при первом запуске камера может
        // ещё не иметь финального aspect/разрешения, а также меняется при ресайзе.
        ApplyMode(mode);

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        float energy = MusicAnalyzer.Instance != null ? Mathf.Clamp01(MusicAnalyzer.Instance.Energy01) : 0f;
        float beat = MusicAnalyzer.Instance != null ? Mathf.Clamp01(MusicAnalyzer.Instance.BeatPulse) : 0f;
        float speed01 = SpeedController.Instance != null ? Mathf.Clamp01(SpeedController.Instance.Speed01) : 0f;
        if (GameManager.Instance != null && GameManager.Instance.State == GameState.Menu)
        {
            energy = Mathf.Max(energy, 0.55f);
        }

        float targetIntensity = Mathf.Clamp01(
            baseIntensity + energyIntensity * energy + speedIntensity * speed01 + beatIntensity * beat);
        float k = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.02f, intensitySmoothTime));
        smoothedIntensity = Mathf.Lerp(smoothedIntensity, targetIntensity, k);

        float speedFactor = Mathf.Clamp01(energy * 0.6f + speed01 * 0.4f + beat * 0.2f);
        float updateRate = Mathf.Lerp(minUpdateRate, maxUpdateRate, speedFactor);
        simulationAccumulator += deltaTime * updateRate;

        int steps = 0;
        while (simulationAccumulator >= 1f && steps < 2)
        {
            SimulateFire(beat);
            simulationAccumulator -= 1f;
            steps++;
        }

        if (simulationAccumulator > 2f) simulationAccumulator = 0f;
    }

    private void ApplyMode(PerspectiveMode mode)
    {
        Camera camera = Camera.main;
        float halfHeight = camera != null ? camera.orthographicSize : 5f;
        float aspect = camera != null ? camera.aspect : 16f / 9f;
        float halfWidth = halfHeight * aspect;

        float thickness = Mathf.Max(0.5f, wallThickness);
        float overflow = outerOverflow;
        float spriteHeightUnits = Height / PixelsPerUnit;

        Vector3 position;
        Quaternion rotation;
        float length;

        switch (mode)
        {
            case PerspectiveMode.Mirror:
                rotation = Quaternion.Euler(0f, 0f, 180f);
                position = new Vector3(halfWidth - thickness * 0.5f + overflow, 0f, 0f);
                length = halfHeight * 2f + lengthPadding;
                break;

            case PerspectiveMode.Fall:
                rotation = Quaternion.Euler(0f, 0f, -90f);
                position = new Vector3(0f, halfHeight - thickness * 0.5f + overflow, 0f);
                length = halfWidth * 2f + lengthPadding;
                break;

            case PerspectiveMode.Rise:
                rotation = Quaternion.Euler(0f, 0f, 90f);
                position = new Vector3(0f, -halfHeight + thickness * 0.5f - overflow, 0f);
                length = halfWidth * 2f + lengthPadding;
                break;

            default:
                rotation = Quaternion.identity;
                position = new Vector3(-halfWidth + thickness * 0.5f - overflow, 0f, 0f);
                length = halfHeight * 2f + lengthPadding;
                break;
        }

        transform.SetPositionAndRotation(position, rotation);
        transform.localScale = new Vector3(thickness, length / spriteHeightUnits, 1f);
    }

    private void SimulateFire(float beat)
    {
        tick++;

        // Чем громче и быстрее музыка, тем меньше затухание — пламя глубже
        // уходит в игровое поле и становится ярче/горячее.
        float decayPercent = Mathf.Lerp(72f, 14f, Mathf.Clamp01(smoothedIntensity));
        int decayChance = Mathf.RoundToInt(decayPercent);
        int doubleDecayChance = Mathf.RoundToInt(decayPercent * 0.22f);
        float sourceScale = Mathf.Lerp(0.68f, 1f, Mathf.Clamp01(smoothedIntensity)) + beat * 0.1f;

        // Внешняя кромка (u = 0) — источник жара.
        for (int y = 0; y < Height; y++)
        {
            float n1 = Mathf.PerlinNoise(y * 0.16f, tick * 0.075f);
            float n2 = Mathf.PerlinNoise(y * 0.44f + 5.3f, tick * 0.11f);
            float flicker = Mathf.Lerp(0.52f, 1f, n1 * 0.65f + n2 * 0.35f);
            int value = Mathf.RoundToInt(MaxHeat * sourceScale * flicker);
            heat[y] = (byte)Mathf.Clamp(value, 0, MaxHeat);
        }

        // Распространение жара внутрь (по толщине стены) с затуханием и дрожанием.
        for (int x = 1; x < Width; x++)
        {
            int prevRow = (x - 1) * Height;
            int curRow = x * Height;

            for (int y = 0; y < Height; y++)
            {
                int sampleY = y;
                int jitter = NextInt(100);
                if (jitter < 18) sampleY = y == 0 ? Height - 1 : y - 1;
                else if (jitter < 36) sampleY = y == Height - 1 ? 0 : y + 1;

                int value = heat[prevRow + sampleY];
                int roll = NextInt(100);
                if (roll < decayChance) value--;
                if (roll < doubleDecayChance) value--;

                heat[curRow + y] = (byte)(value > 0 ? value : 0);
            }
        }

        // Перенос в текстуру: u (толщина) — по X, вдоль стены — по Y.
        // У внутренней кромки альфа плавно гасится, чтобы языки пламени
        // не обрезались прямоугольником спрайта на громких битах.
        for (int y = 0; y < Height; y++)
        {
            int rowStart = y * Width;
            for (int x = 0; x < Width; x++)
            {
                Color32 color = palette[heat[x * Height + y]];
                color.a = (byte)Mathf.RoundToInt(color.a * innerFade[x]);
                pixels[rowStart + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
    }

    private int NextInt(int max)
    {
        rngState ^= rngState << 13;
        rngState ^= rngState >> 17;
        rngState ^= rngState << 5;
        return (int)(rngState % (uint)max);
    }

    private static Color32[] BuildPalette()
    {
        Color32[] result = new Color32[MaxHeat + 1];
        result[0] = new Color32(0, 0, 79, 0);

        for (int i = 3; i <= MaxHeat; i++)
        {
            float t = Mathf.InverseLerp(3f, MaxHeat, i);
            Color color;

            if (t < 0.25f)
            {
                color = Color.Lerp(new Color(0.85f, 0.06f, 0f, 0.75f), new Color(1f, 0.25f, 0f, 1f), t / 0.25f);
            }
            else if (t < 0.65f)
            {
                color = Color.Lerp(new Color(1f, 0.25f, 0f, 1f), new Color(1f, 0.62f, 0.06f, 1f), (t - 0.25f) / 0.4f);
            }
            else
            {
                color = Color.Lerp(new Color(1f, 0.62f, 0.06f, 1f), new Color(1f, 0.9f, 0.38f, 1f), (t - 0.65f) / 0.35f);
            }

            result[i] = color;
        }

        return result;
    }
}
