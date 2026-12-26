using UnityEngine;

public class CulminationWatcher : MonoBehaviour
{
    public static CulminationWatcher Instance { get; private set; }

    [Header("Ссылки")]
    [SerializeField] private MusicAnalyzer analyzer;
    [SerializeField] private AudioManager audioManager;
    [SerializeField] private PerspectiveDirector director;

    [Header("Энергия")]
    [SerializeField] private float energySmoothTime = 1.2f;
    [SerializeField] private float enterEnergy = 0.35f;
    [SerializeField] private float enterSlowEnergy = 0.4f;
    [SerializeField] private float enterStrongEnergy = 0.62f;
    [SerializeField] private float enterStrongSlowEnergy = 0.28f;
    [SerializeField] private float speedCulmination = 9f;
    [SerializeField] private float speedSlowEnergy = 0.28f;
    [SerializeField] private float slowCulmination = 0.55f;
    [SerializeField] private float enterHold = 0.35f;
    [SerializeField] private float cancelSlowEnergy = 0.3f;
    [SerializeField] private float exitSlowEnergy = 0.35f;
    [SerializeField] private float exitHold = 1f;

    [Header("Ограничения")]
    [SerializeField] private float minTrackTime = 6f;
    [SerializeField] private float maxTrackProgress = 0.97f;

    private float slowEnergy;
    private float enterTimer;
    private float exitTimer;

    public bool CanCommitFlip =>
        slowEnergy >= cancelSlowEnergy &&
        analyzer != null &&
        (analyzer.Energy01 >= 0.3f || slowEnergy >= 0.5f);
    public float SlowEnergy => slowEnergy;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (analyzer == null) analyzer = FindAnyObjectByType<MusicAnalyzer>();
        if (audioManager == null) audioManager = FindAnyObjectByType<AudioManager>();
        if (director == null) director = FindAnyObjectByType<PerspectiveDirector>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (analyzer == null || audioManager == null || director == null) return;

        if (GameManager.Instance == null || GameManager.Instance.State != GameState.Playing)
        {
            ResetValues();
            return;
        }

        float dt = Time.unscaledDeltaTime;
        float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.05f, energySmoothTime));
        slowEnergy = Mathf.Lerp(slowEnergy, analyzer.Energy01, k);
        float speed = SpeedController.Instance != null ? SpeedController.Instance.CurrentSpeed : 0f;

        // Во время предупреждения и перехода ничего не запускаем:
        // режиссёр гарантированно завершит переход после баннера.
        if (director.IsTransitioning) return;

        if (director.CurrentMode == PerspectiveMode.Fall || director.CurrentMode == PerspectiveMode.Rise)
        {
            UpdateExit(dt);
            return;
        }

        // Normal и Mirror — горизонтальные режимы: из них можно уходить
        // вверх, вниз или в противоположную горизонталь.
        exitTimer = 0f;

        if (!director.CanStartFlip || !audioManager.IsMusicPlaying) return;
        if (audioManager.MusicTime < minTrackTime) return;
        if (audioManager.MusicProgress01 > maxTrackProgress) return;

        bool energyCulmination =
            (analyzer.Energy01 >= enterEnergy && slowEnergy >= enterSlowEnergy) ||
            (analyzer.Energy01 >= enterStrongEnergy && slowEnergy >= enterStrongSlowEnergy);

        bool speedIsHigh =
            speed >= speedCulmination && slowEnergy >= speedSlowEnergy;

        bool slowIsHigh = slowEnergy >= slowCulmination;

        if (energyCulmination || speedIsHigh || slowIsHigh)
        {
            enterTimer += dt;
        }
        else
        {
            enterTimer = 0f;
        }

        if (enterTimer >= enterHold)
        {
            enterTimer = 0f;
            PerspectiveMode nextMode = director.GetNextMode();
            director.BeginFlip(nextMode, this);
        }
    }

    private void UpdateExit(float dt)
    {
        if (director.ModeElapsed < director.MinModeDuration)
        {
            exitTimer = 0f;
            return;
        }

        if (slowEnergy < exitSlowEnergy)
        {
            exitTimer += dt;
        }
        else
        {
            exitTimer = 0f;
        }

        if (exitTimer >= exitHold)
        {
            exitTimer = 0f;
            director.EndFlip();
        }
    }

    public void ResetValues()
    {
        slowEnergy = 0f;
        enterTimer = 0f;
        exitTimer = 0f;
    }
}
