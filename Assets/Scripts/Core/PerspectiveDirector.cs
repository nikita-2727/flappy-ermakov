using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum PerspectiveMode
{
    Normal,
    Mirror,
    Fall,
    Rise
}

public class PerspectiveDirector : MonoBehaviour
{
    public static PerspectiveDirector Instance { get; private set; }

    [Header("Ссылки")]
    [SerializeField] private BirdController bird;
    [SerializeField] private BirdHealth birdHealth;
    [SerializeField] private CarrotsGenerator generator;
    [SerializeField] private UIManager ui;
    [SerializeField] private Camera targetCamera;

    [Header("Предупреждение и переход")]
    [SerializeField] private float warningDuration = 1.2f;
    [SerializeField] private float transitionDuration = 0.5f;
    [SerializeField] private float slowMoScale = 0.6f;
    [SerializeField] private float postTransitionInvulnerability = 0.4f;
    [SerializeField] private float cameraRollAngle = 90f;
    [SerializeField] private float flashPeakAlpha = 1f;

    [Header("Длительность режима")]
    [SerializeField] private float minModeDuration = 6f;
    [SerializeField] private float modeCooldown = 5f;

    [Header("С какого счёта доступны режимы")]
    [Tooltip("Минимальный счёт, с которого зеркало (Mirror) может начаться. 0 — с самого начала.")]
    [Min(0)] [SerializeField] private int mirrorFromScore = 0;
    [Tooltip("Минимальный счёт, с которого падение (Fall) может начаться. 0 — с самого начала.")]
    [Min(0)] [SerializeField] private int fallFromScore = 0;
    [Tooltip("Минимальный счёт, с которого подъём (Rise) может начаться. 0 — с самого начала.")]
    [Min(0)] [SerializeField] private int riseFromScore = 0;

    private Coroutine transitionRoutine;
    private float modeStartedAt;
    private float lastModeEndTime = -999f;
    private bool slowMoActive;

    public PerspectiveMode CurrentMode { get; private set; } = PerspectiveMode.Normal;
    public bool IsTransitioning { get; private set; }
    public float ResumeTimeScale => slowMoActive ? slowMoScale : 1f;
    public float ModeElapsed => Time.unscaledTime - modeStartedAt;
    public float MinModeDuration => minModeDuration;
    public bool CanStartFlip =>
        !IsTransitioning &&
        (CurrentMode == PerspectiveMode.Normal || CurrentMode == PerspectiveMode.Mirror) &&
        GameManager.Instance != null &&
        GameManager.Instance.State == GameState.Playing &&
        Time.unscaledTime - lastModeEndTime >= modeCooldown;

    public int GetModeFromScore(PerspectiveMode mode)
    {
        switch (mode)
        {
            case PerspectiveMode.Mirror: return Mathf.Max(0, mirrorFromScore);
            case PerspectiveMode.Fall: return Mathf.Max(0, fallFromScore);
            case PerspectiveMode.Rise: return Mathf.Max(0, riseFromScore);
            default: return 0;
        }
    }

    public bool IsModeAvailable(PerspectiveMode mode)
    {
        if (mode == PerspectiveMode.Normal) return true;

        int score = GameManager.Instance != null ? GameManager.Instance.Score : 0;
        return score >= GetModeFromScore(mode);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (bird == null) bird = FindAnyObjectByType<BirdController>();
        if (birdHealth == null) birdHealth = FindAnyObjectByType<BirdHealth>();
        if (generator == null) generator = FindAnyObjectByType<CarrotsGenerator>();
        if (ui == null) ui = FindAnyObjectByType<UIManager>();
        if (targetCamera == null) targetCamera = Camera.main;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Keyboard.current == null) return;
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;
        if (TrackBrowser.Instance != null && TrackBrowser.Instance.IsOpen) return;

        // Отладочные клавиши для проверки переворотов без ожидания дропа.
        if (Keyboard.current.f3Key.wasPressedThisFrame)
        {
            BeginFlip(GetNextMode(true), null, true);
        }

        if (Keyboard.current.f4Key.wasPressedThisFrame && CurrentMode != PerspectiveMode.Normal)
        {
            EndFlip(true);
        }

        // Быстрые тестовые перевороты: F5 — зеркало, F6 — падение, F7 — подъём.
        if (Keyboard.current.f5Key.wasPressedThisFrame) BeginFlip(PerspectiveMode.Mirror, null, true);
        if (Keyboard.current.f6Key.wasPressedThisFrame) BeginFlip(PerspectiveMode.Fall, null, true);
        if (Keyboard.current.f7Key.wasPressedThisFrame) BeginFlip(PerspectiveMode.Rise, null, true);

    }

    public PerspectiveMode GetNextMode(bool ignoreScoreLimits = false)
    {
        // Горизонталь может идти в вертикаль или в противоположную горизонталь.
        // Вертикаль возвращается только в горизонталь (в EndFlip).
        PerspectiveMode[] modes = CurrentMode == PerspectiveMode.Normal
            ? new[] { PerspectiveMode.Mirror, PerspectiveMode.Fall, PerspectiveMode.Rise }
            : new[] { PerspectiveMode.Normal, PerspectiveMode.Fall, PerspectiveMode.Rise };

        int start = Random.Range(0, modes.Length);
        for (int i = 0; i < modes.Length; i++)
        {
            PerspectiveMode candidate = modes[(start + i) % modes.Length];
            bool available = ignoreScoreLimits || IsModeAvailable(candidate);
            if (candidate != CurrentMode && candidate != lastCompletedMode && available) return candidate;
        }

        for (int i = 0; i < modes.Length; i++)
        {
            PerspectiveMode candidate = modes[(start + i) % modes.Length];
            bool available = ignoreScoreLimits || IsModeAvailable(candidate);
            if (candidate != CurrentMode && available) return candidate;
        }

        // Если все остальные режимы ещё закрыты по очкам — остаёмся в текущем.
        return CurrentMode;
    }

    private PerspectiveMode lastCompletedMode = PerspectiveMode.Normal;

    public void BeginFlip(PerspectiveMode mode, CulminationWatcher watcher = null, bool forced = false)
    {
        if (mode == CurrentMode) return;
        if (CurrentMode != PerspectiveMode.Normal && CurrentMode != PerspectiveMode.Mirror) return;
        if (IsTransitioning) return;
        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing) return;
        if (!forced && (!CanStartFlip || !IsModeAvailable(mode))) return;

        IsTransitioning = true;

        if (generator != null) generator.Stop();

        transitionRoutine = StartCoroutine(FlipSequence(mode, false, watcher, forced));
    }

    public void EndFlip(bool forced = false)
    {
        if (IsTransitioning || CurrentMode == PerspectiveMode.Normal) return;
        if (!forced && ModeElapsed < minModeDuration) return;

        // Из вертикали возвращаемся в горизонталь: Fall → Mirror (если Mirror уже
        // открыт по очкам, иначе Normal), Rise → Normal. Вертикаль ↔ вертикаль нельзя.
        PerspectiveMode target = PerspectiveMode.Normal;
        if (CurrentMode == PerspectiveMode.Fall && IsModeAvailable(PerspectiveMode.Mirror))
        {
            target = PerspectiveMode.Mirror;
        }

        IsTransitioning = true;

        if (generator != null) generator.Stop();

        transitionRoutine = StartCoroutine(FlipSequence(target, true, null, true));
    }

    private IEnumerator FlipSequence(
        PerspectiveMode target,
        bool returning,
        CulminationWatcher watcher,
        bool forced)
    {
        if (ui != null)
        {
            ui.ShowPerspectiveBanner(CurrentMode, target);
            ui.SetPerspectiveCountdown(2);
        }

        yield return WaitUnscaledWhilePlaying(warningDuration * 0.5f);

        if (ui != null) ui.SetPerspectiveCountdown(1);

        yield return WaitUnscaledWhilePlaying(warningDuration * 0.5f);

        // Если баннер уже показан — переворот обязательно доводим до конца.
        if (ui != null)
        {
            ui.HidePerspectiveBanner();
            ui.SetFlipFlash(0f);
        }

        // Во время предупреждения урон ещё работает; защита включается
        // только на сам переход и короткий grace-период после него.
        if (birdHealth != null) birdHealth.SetExternalInvulnerable(true);

        slowMoActive = true;
        Time.timeScale = slowMoScale;

        float sign = target == PerspectiveMode.Fall ? -1f : 1f;
        float phase = transitionDuration * 0.4f;
        float hold = transitionDuration * 0.2f;

        // Первая половина поворота: 0 -> +90 (или -90).
        float elapsed = 0f;
        while (elapsed < phase)
        {
            if (IsGamePlaying())
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / phase);
                float smooth = Mathf.SmoothStep(0f, 1f, k);
                SetCameraRoll(cameraRollAngle * sign * smooth);
                if (ui != null) ui.SetFlipFlash(flashPeakAlpha * smooth);
            }
            yield return null;
        }

        // В середине, под вспышкой, меняем режим.
        ApplyMode(target);
        SetCameraRoll(-cameraRollAngle * sign);
        if (ui != null) ui.SetFlipFlash(flashPeakAlpha);

        elapsed = 0f;
        while (elapsed < hold)
        {
            if (IsGamePlaying()) elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // Вторая половина: -90 -> 0.
        elapsed = 0f;
        while (elapsed < phase)
        {
            if (IsGamePlaying())
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / phase);
                float smooth = Mathf.SmoothStep(0f, 1f, k);
                SetCameraRoll(-cameraRollAngle * sign * (1f - smooth));
                if (ui != null) ui.SetFlipFlash(flashPeakAlpha * (1f - smooth));
            }
            yield return null;
        }

        SetCameraRoll(0f);
        if (ui != null) ui.SetFlipFlash(0f);

        slowMoActive = false;
        if (GameManager.Instance != null && GameManager.Instance.State == GameState.Playing)
        {
            Time.timeScale = 1f;
        }

        IsTransitioning = false;
        transitionRoutine = null;
        lastModeEndTime = Time.unscaledTime;

        StartCoroutine(EndGracePeriod());
    }

    private static bool IsGamePlaying()
    {
        return GameManager.Instance != null && GameManager.Instance.State == GameState.Playing;
    }

    private IEnumerator WaitUnscaledWhilePlaying(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (IsGamePlaying()) elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private void ApplyMode(PerspectiveMode mode)
    {
        if (generator != null) generator.ClearAll();

        CurrentMode = mode;
        modeStartedAt = Time.unscaledTime;

        if (mode != PerspectiveMode.Normal)
        {
            lastCompletedMode = mode;
        }

        if (bird != null) bird.ResetForPerspective(mode);

        if (birdHealth != null) birdHealth.SetExternalInvulnerable(true);
        if (generator != null) generator.BeginImmediate();
    }

    private IEnumerator EndGracePeriod()
    {
        yield return WaitUnscaledWhilePlaying(postTransitionInvulnerability);

        if (!IsTransitioning && birdHealth != null)
        {
            birdHealth.SetExternalInvulnerable(false);
        }
    }

    private void SetCameraRoll(float angle)
    {
        if (targetCamera == null) return;
        targetCamera.transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void ResetForNewGame()
    {
        StopAllCoroutines();
        transitionRoutine = null;
        slowMoActive = false;
        IsTransitioning = false;
        CurrentMode = PerspectiveMode.Normal;
        lastCompletedMode = PerspectiveMode.Normal;
        lastModeEndTime = -999f;
        modeStartedAt = Time.unscaledTime;

        if (generator != null)
        {
            generator.Stop();
            generator.ClearAll();
        }

        if (bird != null) bird.ResetForPerspective(PerspectiveMode.Normal);
        if (birdHealth != null) birdHealth.SetExternalInvulnerable(false);

        if (ui != null)
        {
            ui.HidePerspectiveBanner();
            ui.SetFlipFlash(0f);
        }

        SetCameraRoll(0f);
    }

    public void AbortMode()
    {
        StopAllCoroutines();
        transitionRoutine = null;
        slowMoActive = false;
        IsTransitioning = false;
        CurrentMode = PerspectiveMode.Normal;
        lastModeEndTime = Time.unscaledTime;

        if (generator != null)
        {
            generator.Stop();
            generator.ClearAll();
        }

        if (birdHealth != null) birdHealth.SetExternalInvulnerable(false);

        if (ui != null)
        {
            ui.HidePerspectiveBanner();
            ui.SetFlipFlash(0f);
        }

        SetCameraRoll(0f);
    }
}
