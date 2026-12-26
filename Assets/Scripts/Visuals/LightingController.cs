using UnityEngine;
using UnityEngine.Rendering.Universal;

public class LightingController : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Light2D globalLight;
    [SerializeField] private Light2D playerLight;
    [SerializeField] private Light2D[] pointLights;

    [Header("Глобальный свет")]
    [SerializeField] private float minGlobalIntensity = 0.18f;
    [SerializeField] private float maxGlobalIntensity = 0.82f;
    [SerializeField] private float globalBeatBoost = 0.1f;
    [SerializeField] private float energySmoothTime = 0.3f;

    [Header("Точечные источники")]
    [SerializeField] private float minPointIntensity = 0.22f;
    [SerializeField] private float maxPointIntensity = 1.25f;
    [SerializeField] private float playerBaseIntensity = 0.35f;
    [SerializeField] private float playerMaxIntensity = 1.4f;
    [SerializeField] private float pointBeatBoost = 0.25f;
    [SerializeField] private float flickerAmount = 0.14f;
    [SerializeField] private float flickerSpeed = 4.5f;

    private float smoothedEnergy;

    private void Awake()
    {
        if (globalLight == null)
        {
            GameObject lightObject = GameObject.Find("Global Light 2D");
            if (lightObject != null) globalLight = lightObject.GetComponent<Light2D>();
        }
    }

    private void Update()
    {
        float energy = MusicAnalyzer.Instance != null
            ? Mathf.Clamp01(MusicAnalyzer.Instance.Energy01)
            : 0f;
        float beat = MusicAnalyzer.Instance != null ? MusicAnalyzer.Instance.BeatPulse : 0f;

        // В главном меню музыка не играет, поэтому подсвечиваем фон отдельно,
        // чтобы меню не было чёрным.
        if (GameManager.Instance != null && GameManager.Instance.State == GameState.Menu)
        {
            energy = Mathf.Max(energy, 0.62f);
            beat = 0f;
        }

        float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.05f, energySmoothTime));
        smoothedEnergy = Mathf.Lerp(smoothedEnergy, energy, k);

        if (globalLight != null)
        {
            globalLight.intensity = Mathf.Max(
                0.04f,
                Mathf.Lerp(minGlobalIntensity, maxGlobalIntensity, smoothedEnergy) +
                beat * globalBeatBoost);
        }

        if (pointLights != null)
        {
            for (int i = 0; i < pointLights.Length; i++)
            {
                Light2D light = pointLights[i];
                if (light == null) continue;

                float noise = Mathf.PerlinNoise(
                    Time.time * flickerSpeed + i * 13.7f,
                    i * 4.3f + 1.1f);
                float flicker = 1f + (noise - 0.5f) * 2f * flickerAmount;

                light.intensity = Mathf.Max(
                    0.02f,
                    (Mathf.Lerp(minPointIntensity, maxPointIntensity, smoothedEnergy) +
                     beat * pointBeatBoost) * flicker);
            }
        }

        if (playerLight != null)
        {
            playerLight.intensity = Mathf.Max(
                0.1f,
                Mathf.Lerp(playerBaseIntensity, playerMaxIntensity, smoothedEnergy) +
                beat * pointBeatBoost);
        }
    }
}
