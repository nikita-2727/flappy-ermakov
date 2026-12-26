using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class BirdController : MonoBehaviour
{
    [Header("Прыжок")]
    [SerializeField] private float jumpForce = 6.6f;

    [Header("Наклон")]
    [SerializeField] private float tiltMultiplier = 8f;
    [SerializeField] private float rotationSmoothTime = 0.075f;

    [Header("Меню")]
    [SerializeField] private float menuBobAmplitude = 0.15f;
    [SerializeField] private float menuBobSpeed = 2f;

    [Header("Боковое управление (перевороты)")]
    [SerializeField] private float horizontalSpeed = 7f;
    [SerializeField] private float horizontalSmoothing = 0.06f;
    [SerializeField] private float horizontalLimit = 8.1f;
    [SerializeField] private float normalMaxY = 3.9f;
    // Ниже центра птицы с учётом масштаба 0.82: нижняя точка должна дойти до groundY = -4.68,
    // иначе в вертикальных режимах пол не срабатывает и отскока нет.
    [SerializeField] private float verticalMinY = -4.05f;
    [SerializeField] private float verticalMaxY = 3.9f;
    [SerializeField] private float riseGravityScale = 2.6f;
    [SerializeField] private float fallGravityScale = -2.6f;
    [SerializeField] private float normalGravityScale = 2.6f;

    [Header("Наклон в вертикали (пружина на прыжке)")]
    [SerializeField] private float verticalTurnAngle = 26f;
    [SerializeField] private float verticalTurnFrequency = 12f;
    [SerializeField] private float verticalTurnDamping = 0.28f;
    [SerializeField] private float verticalTurnImpulse = 1.45f;

    [Header("Визуал")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    private const float MenuBirdX = 5.5f;
    private const float MenuBirdY = -2.3f;

    private Rigidbody2D rb;
    private Vector3 startPosition;
    private Vector3 baseScale;
    private float currentAngle;
    private float angleVelocity;
    private float lastHorizontalDirection;
    private Coroutine squashRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        startPosition = transform.position;
        baseScale = transform.localScale;

        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();

        // В меню птица не должна падать.
        rb.simulated = false;
    }

    private void Reset()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;

        if (GameManager.Instance.State == GameState.Menu)
        {
            float y = MenuBirdY + Mathf.Sin(Time.time * menuBobSpeed) * menuBobAmplitude;
            transform.position = new Vector3(MenuBirdX, y, startPosition.z);
            transform.rotation = Quaternion.identity;
            return;
        }

        if (GameManager.Instance.State != GameState.Playing) return;

        PerspectiveMode mode = PerspectiveDirector.Instance != null
            ? PerspectiveDirector.Instance.CurrentMode
            : PerspectiveMode.Normal;

        switch (mode)
        {
            case PerspectiveMode.Fall:
                UpdateFallMode();
                break;
            case PerspectiveMode.Rise:
                UpdateRiseMode();
                break;
            case PerspectiveMode.Mirror:
                UpdateNormalMode(true);
                break;
            default:
                UpdateNormalMode(false);
                break;
        }
    }

    private void UpdateNormalMode(bool mirrored)
    {
        rb.gravityScale = normalGravityScale;
        SetHorizontalVelocity(false);

        // Мягкий потолок: птица не должна улетать выше кадра.
        ClampVertical(normalMaxY, true);

        if (JumpPressed())
        {
            Jump(1f);
        }

        float targetAngle = Mathf.Clamp(rb.linearVelocity.y * tiltMultiplier, -90f, 30f);
        SmoothRotation(targetAngle);

        if (spriteRenderer != null) spriteRenderer.flipX = mirrored;
    }

    private void UpdateFallMode()
    {
        // Обратный режим: гравитация тянет вверх, Space бросает птицу вниз.
        rb.gravityScale = fallGravityScale;
        TrackHorizontalDirection();
        SetHorizontalVelocity(true);

        if (JumpPressed())
        {
            Jump(-1f);
            TriggerVerticalJumpTurn();
        }

        // В Fall пол находится сверху (по направлению гравитации) и обрабатывается
        // в BirdHealth; снизу — только жёсткий предел, как потолок в Rise.
        ClampVertical(verticalMinY, false);

        UpdateVerticalTurnSpring();

        if (spriteRenderer != null) spriteRenderer.flipX = false;
    }

    private void UpdateRiseMode()
    {
        rb.gravityScale = riseGravityScale;
        TrackHorizontalDirection();
        SetHorizontalVelocity(true);

        if (JumpPressed())
        {
            Jump(1f);
            TriggerVerticalJumpTurn();
        }

        ClampVertical(verticalMaxY, true);
        ClampVertical(verticalMinY, false);

        UpdateVerticalTurnSpring();

        if (spriteRenderer != null) spriteRenderer.flipX = false;
    }

    private void TrackHorizontalDirection()
    {
        float input = ReadHorizontalInput();
        if (Mathf.Abs(input) > 0.01f)
        {
            lastHorizontalDirection = Mathf.Sign(input);
            return;
        }

        if (rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.05f)
        {
            lastHorizontalDirection = Mathf.Sign(rb.linearVelocity.x);
        }
    }

    private void TriggerVerticalJumpTurn()
    {
        float direction = ReadHorizontalInput();
        if (Mathf.Abs(direction) < 0.01f && rb != null && Mathf.Abs(rb.linearVelocity.x) > 0.05f)
        {
            direction = Mathf.Sign(rb.linearVelocity.x);
        }
        if (Mathf.Abs(direction) < 0.01f)
        {
            direction = lastHorizontalDirection;
        }
        if (Mathf.Abs(direction) < 0.01f) return;

        // Вправо — по часовой (минус Z), влево — против часовой.
        angleVelocity = -Mathf.Sign(direction)
                        * verticalTurnAngle
                        * verticalTurnFrequency
                        * verticalTurnImpulse;
    }

    private void UpdateVerticalTurnSpring()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        int steps = Mathf.Clamp(Mathf.CeilToInt(deltaTime / 0.016f), 1, 4);
        float h = deltaTime / steps;
        float omega = Mathf.Max(1f, verticalTurnFrequency);
        float zeta = Mathf.Clamp(verticalTurnDamping, 0.05f, 2f);

        for (int i = 0; i < steps; i++)
        {
            float acceleration = -(omega * omega) * currentAngle
                                 - 2f * zeta * omega * angleVelocity;
            angleVelocity += acceleration * h;
            currentAngle += angleVelocity * h;
        }

        if (Mathf.Abs(currentAngle) < 0.005f && Mathf.Abs(angleVelocity) < 0.05f)
        {
            currentAngle = 0f;
            angleVelocity = 0f;
        }

        currentAngle = Mathf.Clamp(currentAngle, -80f, 80f);
        transform.rotation = Quaternion.Euler(0f, 0f, currentAngle);
    }

    private void ClampVertical(float limitY, bool top)
    {
        Vector2 position = rb.position;
        bool outside = top ? position.y > limitY : position.y < limitY;
        if (!outside) return;

        position.y = limitY;
        rb.position = position;

        if (top && rb.linearVelocity.y > 0f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        if (!top && rb.linearVelocity.y < 0f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
    }

    private void SmoothRotation(float targetAngle)
    {
        currentAngle = Mathf.SmoothDamp(currentAngle, targetAngle, ref angleVelocity, rotationSmoothTime);
        transform.rotation = Quaternion.Euler(0f, 0f, currentAngle);
    }

    private float GetHorizontalLimit()
    {
        Camera camera = Camera.main;
        if (camera == null) return Mathf.Max(1f, horizontalLimit);

        float halfWidth = camera.orthographicSize * camera.aspect;
        float spriteHalfWidth = 0.73f;
        if (spriteRenderer != null && spriteRenderer.sprite != null)
        {
            spriteHalfWidth = spriteRenderer.sprite.bounds.extents.x * Mathf.Abs(baseScale.x);
        }

        // Центр можно вести до самого края экрана: спрайт касается границы.
        return Mathf.Max(1f, halfWidth - spriteHalfWidth);
    }

    private void SetHorizontalVelocity(bool controlHorizontal)
    {
        float targetX = controlHorizontal ? ReadHorizontalInput() * horizontalSpeed : 0f;

        float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, horizontalSmoothing));
        float x = Mathf.Lerp(rb.linearVelocity.x, targetX, k);
        rb.linearVelocity = new Vector2(x, rb.linearVelocity.y);

        float limit = GetHorizontalLimit();
        Vector2 position = rb.position;
        float clampedX = Mathf.Clamp(position.x, -limit, limit);
        if (!Mathf.Approximately(position.x, clampedX))
        {
            position.x = clampedX;
            rb.position = position;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    private float ReadHorizontalInput()
    {
        if (Keyboard.current == null) return 0f;

        float value = 0f;
        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) value -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) value += 1f;
        return value;
    }

    private bool JumpPressed()
    {
        bool space = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        // Клик по UI не должен превращаться в прыжок.
        if (click && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            click = false;
        }

        return space || click;
    }

    private void Jump(float verticalDirection)
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce * verticalDirection);

        if (AudioManager.Instance != null) AudioManager.Instance.PlayJump();

        if (squashRoutine != null) StopCoroutine(squashRoutine);
        squashRoutine = StartCoroutine(SquashRoutine());
    }

    private IEnumerator SquashRoutine()
    {
        const float duration = 0.12f;
        float elapsed = 0f;
        Vector3 squashed = new Vector3(baseScale.x * 1.08f, baseScale.y * 0.92f, baseScale.z);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(elapsed / duration);
            transform.localScale = Vector3.Lerp(squashed, baseScale, k);
            yield return null;
        }

        transform.localScale = baseScale;
    }

    public void ResetForNewGame()
    {
        if (squashRoutine != null) StopCoroutine(squashRoutine);
        squashRoutine = null;

        transform.localScale = baseScale;
        transform.SetPositionAndRotation(startPosition, Quaternion.identity);
        currentAngle = 0f;
        angleVelocity = 0f;
        lastHorizontalDirection = 0f;

        rb.gravityScale = normalGravityScale;
        rb.simulated = true;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;

        if (spriteRenderer != null) spriteRenderer.flipX = false;
    }

    public void ResetForPerspective(PerspectiveMode mode)
    {
        if (squashRoutine != null) StopCoroutine(squashRoutine);
        squashRoutine = null;

        transform.localScale = baseScale;
        transform.SetPositionAndRotation(startPosition, Quaternion.identity);
        currentAngle = 0f;
        angleVelocity = 0f;

        rb.simulated = true;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.gravityScale = mode == PerspectiveMode.Fall ? fallGravityScale : normalGravityScale;

        if (spriteRenderer != null) spriteRenderer.flipX = mode == PerspectiveMode.Mirror;
    }

    public void Launch()
    {
        // Небольшой стартовый толчок, чтобы забег начинался с движения вверх.
        rb.linearVelocity = Vector2.up * jumpForce;
    }

    public void EnterMenu()
    {
        if (squashRoutine != null) StopCoroutine(squashRoutine);
        squashRoutine = null;

        rb.simulated = false;
        rb.gravityScale = normalGravityScale;
        transform.localScale = baseScale;
        transform.SetPositionAndRotation(startPosition, Quaternion.identity);
        currentAngle = 0f;
        angleVelocity = 0f;
        lastHorizontalDirection = 0f;

        if (spriteRenderer != null) spriteRenderer.flipX = false;
    }
}
