using UnityEngine;

[DefaultExecutionOrder(-100)]
public class MusicAnalyzer : MonoBehaviour
{
    public static MusicAnalyzer Instance { get; private set; }

    [Header("Источник музыки")]
    [SerializeField] private AudioSource musicSource;

    [Header("Настройки спектра")]
    [SerializeField] private int fftSize = 1024;
    [SerializeField] private float bassMinHz = 30f;
    [SerializeField] private float bassMaxHz = 120f;

    [Header("Энергия")]
    [SerializeField] private float energySmoothTime = 0.07f;
    [SerializeField] private float energyAverageTime = 0.9f;
    [SerializeField] private float energyLowRatio = 0.8f;
    [SerializeField] private float energyHighRatio = 1.2f;
    [SerializeField] private float warmupTime = 0.5f;

    [Header("Определение бита")]
    [SerializeField] private float beatSensitivity = 1.12f;
    [SerializeField] private float beatAverageTime = 0.22f;
    [SerializeField] private float beatCooldown = 0.1f;
    [SerializeField] private float beatPulseDecay = 0.12f;
    [SerializeField] private float beatMinLevel = 0.00001f;

    public float Energy01 { get; private set; }
    public float Bass01 { get; private set; }
    public float BeatPulse { get; private set; }
    public bool BeatThisFrame { get; private set; }

    private float[] spectrum;
    private int bassMinBin;
    private int bassMaxBin;

    private float energyAverage;
    private bool hasEnergySample;

    private float bassPeak = 0.0001f;
    private float bassAverage;
    private float beatTimer;
    private float warmup;
    private AudioClip lastClip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (musicSource == null) musicSource = GetComponent<AudioSource>();

        spectrum = new float[fftSize];

        float binWidth = AudioSettings.outputSampleRate * 0.5f / fftSize;
        bassMinBin = Mathf.Clamp(Mathf.RoundToInt(bassMinHz / binWidth), 1, fftSize - 1);
        bassMaxBin = Mathf.Clamp(Mathf.RoundToInt(bassMaxHz / binWidth), bassMinBin + 1, fftSize - 1);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        BeatThisFrame = false;

        if (musicSource == null || !musicSource.isPlaying)
        {
            Energy01 = Mathf.MoveTowards(Energy01, 0f, Time.deltaTime);
            BeatPulse = Mathf.MoveTowards(BeatPulse, 0f, Time.deltaTime);
            return;
        }

        // Начался новый трек — сбрасываем накопленные значения.
        if (musicSource.clip != lastClip)
        {
            lastClip = musicSource.clip;
            ResetAnalysis();
        }

        musicSource.GetSpectrumData(spectrum, 0, FFTWindow.BlackmanHarris);

        // --- Низкие частоты (кик/бас) ---
        float bass = 0f;
        for (int i = bassMinBin; i <= bassMaxBin; i++)
        {
            bass += spectrum[i];
        }
        bass /= (bassMaxBin - bassMinBin + 1);

        // --- Общая энергия трека ---
        float rawEnergy = 0f;
        for (int i = 1; i < spectrum.Length; i++)
        {
            rawEnergy += spectrum[i] * spectrum[i];
        }
        rawEnergy = Mathf.Sqrt(rawEnergy);

        // Средняя энергия за последние ~0.9 секунды.
        float averageK = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, energyAverageTime));

        if (!hasEnergySample)
        {
            energyAverage = rawEnergy;
            hasEnergySample = true;
        }
        else
        {
            energyAverage = Mathf.Lerp(energyAverage, rawEnergy, averageK);
        }

        // Если энергия около средней — получаем ~0.4.
        // Громче средней — ближе к 1, тише — к 0.
        float low = energyAverage * energyLowRatio;
        float high = energyAverage * energyHighRatio;

        float targetEnergy = 0f;
        if (high > low && high > 0.000001f)
        {
            targetEnergy = Mathf.InverseLerp(low, high, rawEnergy);
        }

        float smoothK = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, energySmoothTime));
        Energy01 = Mathf.Lerp(Energy01, targetEnergy, smoothK);

        // --- Отладочный Bass01 ---
        bassPeak = Mathf.Max(bass, bassPeak * Mathf.Exp(-1.5f * Time.deltaTime));
        Bass01 = Mathf.Clamp01(bass / Mathf.Max(bassPeak, 0.000001f));

        // --- Определение удара ---
        float bassAverageK = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, beatAverageTime));
        bassAverage = Mathf.Lerp(bassAverage, bass, bassAverageK);

        // Первые warmupTime секунд не выдаём биты, чтобы не ловить мусор на старте.
        if (warmup > 0f)
        {
            warmup -= Time.deltaTime;
            Energy01 = 0f;
        }

        beatTimer -= Time.deltaTime;

        if (warmup <= 0f &&
            beatTimer <= 0f &&
            bass > beatMinLevel &&
            bass > bassAverage * beatSensitivity)
        {
            beatTimer = beatCooldown;
            BeatThisFrame = true;
            BeatPulse = 1f;
        }

        BeatPulse = Mathf.MoveTowards(BeatPulse, 0f, Time.deltaTime / Mathf.Max(0.01f, beatPulseDecay));
    }

    private void ResetAnalysis()
    {
        Energy01 = 0f;
        Bass01 = 0f;
        BeatPulse = 0f;
        BeatThisFrame = false;

        energyAverage = 0f;
        hasEnergySample = false;

        bassPeak = 0.0001f;
        bassAverage = 0f;
        beatTimer = 0f;
        warmup = warmupTime;
    }
}
