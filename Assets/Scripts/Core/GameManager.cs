using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameState
{
    Menu,
    Playing,
    Paused,
    GameOver
}

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Ссылки на объекты сцены")]
    [SerializeField] private BirdController bird;
    [SerializeField] private BirdHealth birdHealth;
    [SerializeField] private CarrotsGenerator generator;
    [SerializeField] private PerspectiveDirector perspectiveDirector;

    [Header("Правила игры")]
    [SerializeField] private int startingLives = 3;

    private const string BestScoreKey = "BestScore";
    private const string GodModeKey = "GodMode";

    // true — после перезагрузки сцены сразу начать игру (кнопка Retry).
    // false — показать главное меню.
    private static bool autoStartNextScene;

    // Защита от двойного вызова загрузки сцены (кнопка + клавиша в одном кадре).
    private bool changingScene;

    public GameState State { get; private set; }
    public int Score { get; private set; }
    public int Lives { get; private set; }
    public int BestScore { get; private set; }
    public bool GodMode { get; private set; }

    public event Action ScoreChanged;
    public event Action LivesChanged;
    public event Action<GameState> StateChanged;
    public event Action GodModeChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        GodMode = PlayerPrefs.GetInt(GodModeKey, 0) == 1;
        State = GameState.Menu;
    }

    private void Start()
    {
        if (autoStartNextScene)
        {
            autoStartNextScene = false;
            StartGame();
        }
        else
        {
            EnterMenu();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        // Тестовый переключатель; в меню есть кнопка GOD MODE.
        if (Keyboard.current.f10Key.wasPressedThisFrame)
        {
            ToggleGodMode();
        }

        if (State == GameState.Menu && StartPressed())
        {
            StartGame();
        }
        else if (State == GameState.Playing && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            PauseGame();
        }
        else if (State == GameState.Paused && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            ResumeGame();
        }
        else if (State == GameState.GameOver &&
                 (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
        {
            RestartGame();
        }
    }

    private bool StartPressed()
    {
        if (TrackBrowser.Instance != null && TrackBrowser.Instance.IsOpen) return false;

        bool space = Keyboard.current.spaceKey.wasPressedThisFrame;
        bool enter = Keyboard.current.enterKey.wasPressedThisFrame;
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        // Клик по UI не должен запускать игру «сквозь» кнопку.
        if (click && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            click = false;
        }

        return space || enter || click;
    }

    public void StartGame()
    {
        if (State == GameState.Playing) return;

        ClearUiSelection();
        Time.timeScale = 1f;

        Score = 0;
        Lives = startingLives;
        ScoreChanged?.Invoke();
        LivesChanged?.Invoke();

        SetState(GameState.Playing);

        if (perspectiveDirector == null) perspectiveDirector = FindAnyObjectByType<PerspectiveDirector>();
        if (perspectiveDirector != null) perspectiveDirector.ResetForNewGame();

        if (SpeedController.Instance != null) SpeedController.Instance.ResetForNewGame();

        if (bird != null)
        {
            bird.ResetForNewGame();
            bird.Launch();
        }

        if (birdHealth != null) birdHealth.ResetForNewGame();
        if (generator != null) generator.Begin();

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySelectedMusic();
    }

    public void AddScore()
    {
        if (State != GameState.Playing) return;

        Score++;

        // Обновляем рекорд до события, чтобы UI сразу увидел новый Best.
        if (Score > BestScore)
        {
            BestScore = Score;
            PlayerPrefs.SetInt(BestScoreKey, BestScore);
        }

        ScoreChanged?.Invoke();

        if (AudioManager.Instance != null)
        {
            if (Score % 100 == 0)
            {
                AudioManager.Instance.PlayGrand();
            }
            else if (Score % 10 == 0)
            {
                AudioManager.Instance.PlayMilestone();
            }
            else
            {
                AudioManager.Instance.PlayScore();
            }
        }
    }

    public void ToggleGodMode()
    {
        GodMode = !GodMode;
        PlayerPrefs.SetInt(GodModeKey, GodMode ? 1 : 0);
        PlayerPrefs.Save();
        GodModeChanged?.Invoke();
        LivesChanged?.Invoke();
    }

    public void LoseLife()
    {
        if (State != GameState.Playing) return;

        if (AudioManager.Instance != null) AudioManager.Instance.PlayHit();
        CameraShake.Shake(0.85f);

        if (GodMode)
        {
            LivesChanged?.Invoke();
            return;
        }

        Lives--;
        LivesChanged?.Invoke();

        if (Lives <= 0) GameOver();
    }

    public void GameOver()
    {
        if (State != GameState.Playing) return;

        if (perspectiveDirector != null) perspectiveDirector.AbortMode();
        if (birdHealth != null) birdHealth.EnsureVisible();

        SetState(GameState.GameOver);
        Time.timeScale = 0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopMusic();
            AudioManager.Instance.PlayGameOver();
        }

        CameraShake.Shake(0.9f);

        PlayerPrefs.SetInt(BestScoreKey, BestScore);
        PlayerPrefs.Save();
    }

    public void PauseGame()
    {
        if (State != GameState.Playing) return;

        // Пауза доступна в любой момент, включая баннер направления и переход.
        SetState(GameState.Paused);
        Time.timeScale = 0f;

        if (AudioManager.Instance != null) AudioManager.Instance.PauseMusic();
    }

    public void ResumeGame()
    {
        if (State != GameState.Paused) return;

        if (perspectiveDirector == null) perspectiveDirector = FindAnyObjectByType<PerspectiveDirector>();
        Time.timeScale = perspectiveDirector != null ? perspectiveDirector.ResumeTimeScale : 1f;
        if (AudioManager.Instance != null) AudioManager.Instance.ResumeMusic();
        SetState(GameState.Playing);
    }

    public void RestartGame()
    {
        if (changingScene) return;
        changingScene = true;

        ClearUiSelection();
        Time.timeScale = 1f;
        autoStartNextScene = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void GoToMenu()
    {
        if (changingScene) return;
        changingScene = true;

        ClearUiSelection();
        Time.timeScale = 1f;
        autoStartNextScene = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void EnterMenu()
    {
        SetState(GameState.Menu);
        Time.timeScale = 1f;

        if (perspectiveDirector == null) perspectiveDirector = FindAnyObjectByType<PerspectiveDirector>();
        if (perspectiveDirector != null) perspectiveDirector.ResetForNewGame();

        if (bird != null) bird.EnterMenu();
        if (generator != null) generator.Stop();
        if (AudioManager.Instance != null) AudioManager.Instance.StopMusic();
    }

    private void SetState(GameState newState)
    {
        State = newState;
        StateChanged?.Invoke(newState);
    }

    private void ClearUiSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
