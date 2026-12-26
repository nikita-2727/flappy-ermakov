using UnityEngine;

/// <summary>
/// Отдельный экранный оверлей с огненными искрами. Количество, размер и скорость
/// искр управляются энергией/битом музыки и текущей скоростью трека.
/// </summary>
public class SparksOverlayController : MonoBehaviour
{
    [Header("Рендер")]
    [SerializeField] private Material sparkMaterialTemplate;
    [SerializeField] private int sortingOrder = 10;
    [SerializeField] private float emitWidth = 19f;
    [SerializeField] private float emitHeight = 10.4f;

    [Header("Музыкальная реакция")]
    [SerializeField] private float minEmissionRate = 18f;
    [SerializeField] private float maxEmissionRate = 110f;
    [SerializeField] private float beatRateBoost = 100f;
    [SerializeField] private float minStartSize = 0.06f;
    [SerializeField] private float maxStartSize = 0.14f;
    [SerializeField] private float minStartSpeed = 1f;
    [SerializeField] private float maxStartSpeed = 4.5f;
    [SerializeField] private float beatSpeedBoost = 1.8f;
    [SerializeField] private float minLifetime = 1.2f;
    [SerializeField] private float maxLifetime = 2.6f;
    [SerializeField] private float responseTime = 0.12f;

    private ParticleSystem particles;
    private ParticleSystemRenderer particleRenderer;
    private ParticleSystem.MainModule mainModule;
    private ParticleSystem.EmissionModule emissionModule;
    private ParticleSystem.NoiseModule noiseModule;

    private Material runtimeMaterial;
    private Texture2D sparkTexture;
    private float smoothedEnergy;

    private void Awake()
    {
        AttachToCamera();
        CreateSparkTexture();
        CreateRuntimeMaterial();
        CreateParticles();
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
        if (sparkTexture != null) Destroy(sparkTexture);
    }

    private void AttachToCamera()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null) return;

        transform.SetParent(mainCamera.transform, false);
        transform.localPosition = new Vector3(0f, 0f, 10f);
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }

    private void CreateSparkTexture()
    {
        const int size = 32;
        sparkTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "SparkGlowTexture",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        Color[] colors = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float fx = (x + 0.5f) / size * 2f - 1f;
                float fy = (y + 0.5f) / size * 2f - 1f;
                float radius = Mathf.Sqrt(fx * fx + fy * fy);

                float alpha = 0f;
                if (radius < 1f)
                {
                    // Вытянутая искра (узкая по X, длинная по Y) + мягкий круглый ореол.
                    float sparkRadius = Mathf.Sqrt(fx * fx * 5.2f + fy * fy * 0.42f);
                    float core = sparkRadius < 1f ? Mathf.Pow(1f - sparkRadius, 1.8f) : 0f;
                    float halo = Mathf.Pow(1f - radius, 1.6f) * 0.22f;
                    alpha = Mathf.Clamp01(core + halo);
                }

                colors[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        sparkTexture.SetPixels(colors);
        sparkTexture.Apply(false, false);
    }

    private void CreateRuntimeMaterial()
    {
        if (sparkMaterialTemplate != null)
        {
            runtimeMaterial = new Material(sparkMaterialTemplate);
        }
        else
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) runtimeMaterial = new Material(shader);
        }

        if (runtimeMaterial != null) runtimeMaterial.mainTexture = sparkTexture;
    }

    private void CreateParticles()
    {
        particles = gameObject.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        mainModule = particles.main;
        mainModule.loop = true;
        mainModule.prewarm = false;
        mainModule.playOnAwake = false;
        mainModule.duration = 5f;
        mainModule.simulationSpace = ParticleSystemSimulationSpace.Local;
        mainModule.scalingMode = ParticleSystemScalingMode.Local;
        mainModule.maxParticles = 600;
        mainModule.startDelay = 0f;
        mainModule.startLifetime = new ParticleSystem.MinMaxCurve(minLifetime, maxLifetime);
        mainModule.startSpeed = new ParticleSystem.MinMaxCurve(minStartSpeed * 0.55f, minStartSpeed);
        mainModule.startSize = new ParticleSystem.MinMaxCurve(minStartSize, minStartSize * 2f);
        mainModule.startRotation = new ParticleSystem.MinMaxCurve(-0.55f, 0.55f);
        mainModule.startColor = Color.white;
        mainModule.gravityModifier = 0f;

        emissionModule = particles.emission;
        emissionModule.enabled = true;
        emissionModule.rateOverTime = minEmissionRate;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(emitWidth, emitHeight, 0.01f);
        shape.position = Vector3.zero;
        shape.rotation = Vector3.zero;

        noiseModule = particles.noise;
        noiseModule.enabled = true;
        noiseModule.strength = 0.2f;
        noiseModule.frequency = 0.35f;
        noiseModule.scrollSpeed = 0.25f;
        noiseModule.damping = false;
        noiseModule.octaveCount = 1;
        noiseModule.quality = ParticleSystemNoiseQuality.Low;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.98f, 0.78f), 0f),
                new GradientColorKey(new Color(1f, 0.72f, 0.2f), 0.35f),
                new GradientColorKey(new Color(1f, 0.3f, 0.04f), 0.72f),
                new GradientColorKey(new Color(0.6f, 0.06f, 0f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.08f),
                new GradientAlphaKey(0.85f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        particleRenderer = GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.alignment = ParticleSystemRenderSpace.View;
        particleRenderer.sortingLayerID = 0;
        particleRenderer.sortingOrder = sortingOrder;
        particleRenderer.maxParticleSize = 4f;
        if (runtimeMaterial != null) particleRenderer.material = runtimeMaterial;

        particles.Play();
    }

    private void Update()
    {
        if (particles == null) return;

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        float energy = MusicAnalyzer.Instance != null ? Mathf.Clamp01(MusicAnalyzer.Instance.Energy01) : 0f;
        float beat = MusicAnalyzer.Instance != null ? Mathf.Clamp01(MusicAnalyzer.Instance.BeatPulse) : 0f;
        float speed01 = SpeedController.Instance != null ? Mathf.Clamp01(SpeedController.Instance.Speed01) : 0f;

        if (GameManager.Instance != null && GameManager.Instance.State == GameState.Menu)
        {
            energy = Mathf.Max(energy, 0.34f);
        }

        float targetEnergy = Mathf.Clamp01(energy * 0.78f + speed01 * 0.22f);
        float k = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.03f, responseTime));
        smoothedEnergy = Mathf.Lerp(smoothedEnergy, targetEnergy, k);
        float e = smoothedEnergy;

        float rate = Mathf.Lerp(minEmissionRate, maxEmissionRate, Mathf.Pow(e, 0.8f)) + beat * beatRateBoost;
        emissionModule.rateOverTime = rate;

        float sizeMin = Mathf.Lerp(minStartSize, maxStartSize, e);
        mainModule.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMin * 2f);

        float speed = Mathf.Lerp(minStartSpeed, maxStartSpeed, e) + beat * beatSpeedBoost;
        mainModule.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed);

        mainModule.startLifetime = new ParticleSystem.MinMaxCurve(
            Mathf.Lerp(minLifetime, minLifetime + 0.5f, e),
            Mathf.Lerp(maxLifetime, maxLifetime + 1.1f, e));

        noiseModule.strength = Mathf.Lerp(0.15f, 1.15f, e) + beat * 0.4f;

        Color startColor = Color.Lerp(new Color(1f, 0.84f, 0.52f, 1f), Color.white, e);
        startColor.a = 1f;
        mainModule.startColor = startColor;
    }
}
