using UnityEngine;

public class CarrotWobble : MonoBehaviour
{
    [SerializeField] private Transform topCarrot;
    [SerializeField] private Transform bottomCarrot;
    [SerializeField] private float angle = 2.5f;
    [SerializeField] private float speed = 1.2f;

    private Quaternion topBaseRotation;
    private Quaternion bottomBaseRotation;
    private float phase;

    private void Start()
    {
        if (topCarrot == null || bottomCarrot == null) return;
        topBaseRotation = topCarrot.localRotation;
        bottomBaseRotation = bottomCarrot.localRotation;
        phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        if (topCarrot == null || bottomCarrot == null) return;

        float wobble = Mathf.Sin(Time.time * speed + phase) * angle;
        topCarrot.localRotation = topBaseRotation * Quaternion.Euler(0f, 0f, wobble);
        bottomCarrot.localRotation = bottomBaseRotation * Quaternion.Euler(0f, 0f, -wobble);
    }
}
