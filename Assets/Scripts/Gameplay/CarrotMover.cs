using UnityEngine;

public enum CarrotDirection
{
    Left,
    Right,
    Up,
    Down
}

[RequireComponent(typeof(Rigidbody2D))]
public class CarrotMover : MonoBehaviour
{
    [SerializeField] private float fallbackSpeed = 4f;
    [SerializeField] private float destroyX = -12f;
    [SerializeField] private float scoreX = -1.4f;
    [SerializeField] private float destroyY = 12f;
    [SerializeField] private float scoreY = 0f;
    [SerializeField] private float verticalScoreOffset = 0.8f;

    private Rigidbody2D rb;
    private Transform birdTransform;
    private bool scored;
    private CarrotDirection direction = CarrotDirection.Left;
    private float speedScale = 1f;

    public CarrotDirection Direction => direction;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        BirdController bird = FindAnyObjectByType<BirdController>();
        if (bird != null) birdTransform = bird.transform;
    }

    public void Configure(CarrotDirection newDirection, float newSpeedScale = 1f)
    {
        direction = newDirection;
        speedScale = Mathf.Max(0.1f, newSpeedScale);
        scored = false;
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;

        float speed = fallbackSpeed;
        if (SpeedController.Instance != null) speed = SpeedController.Instance.CurrentSpeed;
        speed *= speedScale;

        Vector2 position = rb.position;

        switch (direction)
        {
            case CarrotDirection.Right:
                rb.MovePosition(position + Vector2.right * speed * Time.fixedDeltaTime);
                if (!scored && rb.position.x >= -scoreX)
                {
                    scored = true;
                    GameManager.Instance.AddScore();
                }
                if (rb.position.x > -destroyX) Destroy(gameObject);
                break;

            case CarrotDirection.Up:
                rb.MovePosition(position + Vector2.up * speed * Time.fixedDeltaTime);
                if (!scored && rb.position.y >= GetVerticalScoreLine(true))
                {
                    scored = true;
                    GameManager.Instance.AddScore();
                }
                if (rb.position.y > destroyY) Destroy(gameObject);
                break;

            case CarrotDirection.Down:
                rb.MovePosition(position + Vector2.down * speed * Time.fixedDeltaTime);
                if (!scored && rb.position.y <= GetVerticalScoreLine(false))
                {
                    scored = true;
                    GameManager.Instance.AddScore();
                }
                if (rb.position.y < -destroyY) Destroy(gameObject);
                break;

            default:
                rb.MovePosition(position + Vector2.left * speed * Time.fixedDeltaTime);
                if (!scored && rb.position.x <= scoreX)
                {
                    scored = true;
                    GameManager.Instance.AddScore();
                }
                if (rb.position.x < destroyX) Destroy(gameObject);
                break;
        }
    }

    private float GetVerticalScoreLine(bool movingUp)
    {
        // Считаем очко, когда ворота уже прошли птицу и чуть ушли за неё.
        float birdY = birdTransform != null ? birdTransform.position.y : scoreY;
        return movingUp ? birdY + verticalScoreOffset : birdY - verticalScoreOffset;
    }
}
