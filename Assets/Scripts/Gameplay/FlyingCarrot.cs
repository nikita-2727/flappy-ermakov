using UnityEngine;

/// <summary>
/// Одиночная морковка, появляющаяся после 300 очков и летящая по рассчитанной
/// прямолинейной траектории со скоростью, отличной от скорости пар.
/// </summary>
public class FlyingCarrot : MonoBehaviour
{
    private bool configured;
    private Vector2 velocity;
    private float speed;
    private float destroyDistance = 12f;
    private float traveled;

    /// <summary>
    /// Задаёт стартовую точку, вектор скорости и путь, после которого морковка уничтожается.
    /// </summary>
    public void Configure(Vector2 startPosition, Vector2 velocityVector, float newDestroyDistance)
    {
        velocity = velocityVector;
        speed = velocity.magnitude;
        destroyDistance = Mathf.Max(1f, newDestroyDistance);
        traveled = 0f;

        transform.position = new Vector3(startPosition.x, startPosition.y, transform.position.z);
        configured = true;
    }

    private void Update()
    {
        if (!configured) return;
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;

        float deltaTime = Time.deltaTime;
        Vector3 position = transform.position;
        position += (Vector3)(velocity * deltaTime);
        transform.position = position;

        traveled += speed * deltaTime;
        if (traveled >= destroyDistance)
        {
            Destroy(gameObject);
        }
    }
}
