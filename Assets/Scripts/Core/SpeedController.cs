using UnityEngine;

[DefaultExecutionOrder(-50)]
public class SpeedController : MonoBehaviour
{
    public static SpeedController Instance { get; private set; }

    [Header("Скорость")]
    [SerializeField] private float minSpeed = 2.8f;
    [SerializeField] private float maxSpeed = 9.5f;
    [SerializeField] private float energyCurve = 0.65f;

    [Header("Сглаживание")]
    [SerializeField] private float responseTime = 0.09f;

    [Header("Импульс на бит")]
    [SerializeField] private float beatBoost = 2.2f;

    public float CurrentSpeed { get; private set; }
    public float Speed01 { get; private set; }

    private float smoothSpeed;
    private float smoothVelocity;

    public void ResetForNewGame()
    {
        smoothSpeed = minSpeed;
        smoothVelocity = 0f;
        CurrentSpeed = minSpeed;
        Speed01 = 0f;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        smoothSpeed = minSpeed;
        CurrentSpeed = minSpeed;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        float energy = 0f;

        if (MusicAnalyzer.Instance != null)
        {
            energy = Mathf.Pow(
                Mathf.Clamp01(MusicAnalyzer.Instance.Energy01),
                Mathf.Max(0.1f, energyCurve));
        }

        float targetSpeed = Mathf.Lerp(minSpeed, maxSpeed, energy);
        smoothSpeed = Mathf.SmoothDamp(smoothSpeed, targetSpeed, ref smoothVelocity, responseTime);

        float boost = 0f;
        if (MusicAnalyzer.Instance != null)
        {
            boost = MusicAnalyzer.Instance.BeatPulse * beatBoost;
        }

        CurrentSpeed = Mathf.Clamp(smoothSpeed + boost, minSpeed, maxSpeed + beatBoost);
        Speed01 = Mathf.InverseLerp(minSpeed, maxSpeed + beatBoost, CurrentSpeed);
    }
}
