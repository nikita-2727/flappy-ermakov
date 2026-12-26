using UnityEngine;

public class UIPulse : MonoBehaviour
{
    [SerializeField] private float amplitude = 0.035f;
    [SerializeField] private float speed = 2.2f;

    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    private void Update()
    {
        float scale = 1f + Mathf.Sin(Time.unscaledTime * speed) * amplitude;
        transform.localScale = baseScale * scale;
    }
}
