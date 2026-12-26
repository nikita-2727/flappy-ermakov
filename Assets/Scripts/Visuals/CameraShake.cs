using UnityEngine;

public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [SerializeField] private float maxOffset = 0.22f;
    [SerializeField] private float maxRoll = 2.4f;

    private float trauma;
    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        baseLocalPosition = transform.localPosition;
        baseLocalRotation = transform.localRotation;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public static void Shake(float amount)
    {
        if (Instance != null) Instance.AddTrauma(amount);
    }

    private void AddTrauma(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    private void LateUpdate()
    {
        if (trauma <= 0f) return;

        float shake = trauma * trauma;
        float time = Time.unscaledTime * 32f;

        float x = (Mathf.PerlinNoise(time, 0.31f) - 0.5f) * 2f * maxOffset * shake;
        float y = (Mathf.PerlinNoise(0.73f, time) - 0.5f) * 2f * maxOffset * shake;
        float roll = (Mathf.PerlinNoise(time, 9.17f) - 0.5f) * 2f * maxRoll * shake;

        transform.localPosition = baseLocalPosition + new Vector3(x, y, 0f);
        transform.localRotation = baseLocalRotation * Quaternion.Euler(0f, 0f, roll);

        trauma = Mathf.MoveTowards(trauma, 0f, Time.unscaledDeltaTime * 1.8f);

        if (trauma <= 0f)
        {
            transform.localPosition = baseLocalPosition;
            transform.localRotation = baseLocalRotation;
        }
    }
}
