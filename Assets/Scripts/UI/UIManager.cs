using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("HUD")]
    [SerializeField] private GameObject hudPanel;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI scoreShadowText;
    [SerializeField] private TextMeshProUGUI bestText;
    [SerializeField] private TextMeshProUGUI livesText;
    [SerializeField] private TextMeshProUGUI trackText;

    [Header("Прогресс музыки")]
    [SerializeField] private Image musicProgressFill;
    [SerializeField] private TextMeshProUGUI musicProgressText;

    [Header("Эффекты")]
    [SerializeField] private Image damageFlash;

    [Header("Панели")]
    [SerializeField] private GameObject startPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject gameOverPanel;

    [Header("Старт")]
    [SerializeField] private TextMeshProUGUI startBestText;
    [SerializeField] private TextMeshProUGUI selectedTrackText;
    [SerializeField] private TextMeshProUGUI godModeText;

    [Header("Конец игры")]
    [SerializeField] private TextMeshProUGUI finalScoreText;
    [SerializeField] private TextMeshProUGUI finalBestText;

    [Header("Переворот")]
    [SerializeField] private GameObject flipBanner;
    [SerializeField] private CanvasGroup flipBannerGroup;
    [SerializeField] private Image flipBannerBackground;
    [SerializeField] private TextMeshProUGUI flipTitleText;
    [SerializeField] private TextMeshProUGUI flipModeText;
    [SerializeField] private TextMeshProUGUI flipHintText;
    [SerializeField] private TextMeshProUGUI flipCountdownText;
    [SerializeField] private Image flipFlash;

    [Header("Русский шрифт")]
    [SerializeField] private Font cyrillicSourceFont;

    private int lastLives = -1;
    private string lastTrackName;
    private int lastProgressPercent = -1;
    private int lastLoopCount = -1;
    private Coroutine scorePunchRoutine;
    private Coroutine damageFlashRoutine;
    private TMP_FontAsset cyrillicFont;
    private bool useCyrillic;

    private const string CyrillicCharacters =
        "КРУГПОВОРОТЗЕРКАЛОПАДЕНИЕПОДЪЁМВОЗВРАТОБЫЧНЫЙРЕЖИМГОТОВЬСЯ" +
        "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ" +
        "абвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
        "0123456789%·↔←↓↑ ";

    private void Awake()
    {
        EnsureOverlayOrdering();

        if (cyrillicSourceFont != null)
        {
            cyrillicFont = TMP_FontAsset.CreateFontAsset(
                cyrillicSourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (cyrillicFont != null)
            {
                useCyrillic = cyrillicFont.TryAddCharacters(CyrillicCharacters);
                if (!useCyrillic) cyrillicFont = null;
            }
        }

        if (cyrillicFont == null) return;

        if (musicProgressText != null) ApplyCyrillicFont(musicProgressText);
        if (flipTitleText != null) ApplyCyrillicFont(flipTitleText);
        if (flipModeText != null) ApplyCyrillicFont(flipModeText);
        if (flipHintText != null) ApplyCyrillicFont(flipHintText);
        if (flipCountdownText != null) ApplyCyrillicFont(flipCountdownText);
    }

    private void EnsureOverlayOrdering()
    {
        // Баннер направления не должен перекрывать панель паузы, если игрок
        // поставил паузу во время предупреждения о перевороте.
        if (flipBanner == null || pausePanel == null) return;

        int bannerIndex = flipBanner.transform.GetSiblingIndex();
        int pauseIndex = pausePanel.transform.GetSiblingIndex();
        if (bannerIndex > pauseIndex)
        {
            flipBanner.transform.SetSiblingIndex(pauseIndex);
        }
    }

    private void ApplyCyrillicFont(TextMeshProUGUI text)
    {
        text.font = cyrillicFont;
        text.fontSharedMaterial = cyrillicFont.material;
    }

    private void Start()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        gm.ScoreChanged += RefreshScore;
        gm.LivesChanged += RefreshLives;
        gm.StateChanged += HandleStateChanged;
        gm.GodModeChanged += RefreshGodMode;

        RefreshAll();
    }

    private void OnDestroy()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        gm.ScoreChanged -= RefreshScore;
        gm.LivesChanged -= RefreshLives;
        gm.StateChanged -= HandleStateChanged;
        gm.GodModeChanged -= RefreshGodMode;
    }

    private void Update()
    {
        if (GameManager.Instance == null) return;

        if (GameManager.Instance.State == GameState.Menu && selectedTrackText != null && AudioManager.Instance != null)
        {
            string selected = AudioManager.Instance.SelectedTrackName;
            selectedTrackText.text = "TRACK: " + selected.Replace('_', ' ').ToUpperInvariant();
        }

        UpdateMusicProgress();

        if (trackText == null || GameManager.Instance.State != GameState.Playing) return;

        string trackName = AudioManager.Instance != null ? AudioManager.Instance.CurrentTrackName : string.Empty;
        if (trackName == lastTrackName) return;

        lastTrackName = trackName;
        trackText.text = string.IsNullOrEmpty(trackName)
            ? string.Empty
            : "MUSIC: " + trackName.Replace('_', ' ').ToUpperInvariant();
    }

    private void UpdateMusicProgress()
    {
        if (AudioManager.Instance == null) return;

        GameState state = GameManager.Instance.State;
        if (state != GameState.Playing && state != GameState.Paused) return;

        float progress = AudioManager.Instance.MusicProgress01;
        int percent = Mathf.RoundToInt(progress * 100f);
        int loop = AudioManager.Instance.LoopCount;

        if (musicProgressFill != null) musicProgressFill.fillAmount = progress;

        if (musicProgressText != null && (percent != lastProgressPercent || loop != lastLoopCount))
        {
            lastProgressPercent = percent;
            lastLoopCount = loop;

            string loopLabel = useCyrillic ? $"КРУГ {loop}" : $"LOOP {loop}";
            musicProgressText.text = $"{percent}% · {loopLabel}";
        }
    }

    private void RefreshAll()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        RefreshScore();
        RefreshLives();
        RefreshGodMode();
        HandleStateChanged(gm.State);
    }

    private void RefreshScore()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        string scoreString = $"SCORE: {gm.Score}";

        if (scoreText != null) scoreText.text = scoreString;
        if (scoreShadowText != null) scoreShadowText.text = scoreString;
        if (bestText != null) bestText.text = $"BEST: {gm.BestScore}";

        if (scoreText != null)
        {
            if (scorePunchRoutine != null) StopCoroutine(scorePunchRoutine);
            scorePunchRoutine = StartCoroutine(ScorePunch(scoreText.rectTransform));
        }
    }

    private void RefreshLives()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        if (livesText != null)
        {
            livesText.text = gm.GodMode ? "LIVES: GOD" : $"LIVES: {gm.Lives}";
        }

        if (lastLives >= 0 && gm.Lives < lastLives && damageFlash != null)
        {
            if (damageFlashRoutine != null) StopCoroutine(damageFlashRoutine);
            damageFlashRoutine = StartCoroutine(DamageFlashRoutine());
        }

        lastLives = gm.Lives;
    }

    private void RefreshGodMode()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || godModeText == null) return;

        godModeText.text = gm.GodMode ? "GOD MODE: ON" : "GOD MODE: OFF";
        godModeText.color = gm.GodMode
            ? new Color(1f, 0.86f, 0.36f, 1f)
            : new Color(1f, 0.92f, 0.82f, 1f);
    }

    private void HandleStateChanged(GameState state)
    {
        GameManager gm = GameManager.Instance;

        ShowPanel(startPanel, state == GameState.Menu);
        ShowPanel(pausePanel, state == GameState.Paused);
        ShowPanel(gameOverPanel, state == GameState.GameOver);

        if (hudPanel != null) hudPanel.SetActive(state == GameState.Playing || state == GameState.Paused);

        lastTrackName = null;
        lastProgressPercent = -1;
        lastLoopCount = -1;

        if (state != GameState.Playing && state != GameState.Paused)
        {
            HidePerspectiveBanner();
            SetFlipFlash(0f);
        }

        if (gm == null) return;

        if (state == GameState.Menu && startBestText != null)
        {
            startBestText.text = $"BEST: {gm.BestScore}";
        }

        if (state == GameState.GameOver)
        {
            if (finalScoreText != null) finalScoreText.text = $"SCORE: {gm.Score}";
            if (finalBestText != null) finalBestText.text = $"BEST: {gm.BestScore}";
        }
    }

    private void ShowPanel(GameObject panel, bool show)
    {
        if (panel == null) return;

        panel.SetActive(show);
        if (!show) return;

        CanvasGroup group = panel.GetComponent<CanvasGroup>();
        if (group == null) return;

        group.alpha = 0f;
        StartCoroutine(FadePanel(group));
    }

    private IEnumerator FadePanel(CanvasGroup group)
    {
        const float duration = 0.18f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(elapsed / duration);
            yield return null;
        }

        group.alpha = 1f;
    }

    private IEnumerator ScorePunch(RectTransform target)
    {
        const float duration = 0.16f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(elapsed / duration);
            float scale = 1f + 0.18f * k;
            target.localScale = new Vector3(scale, scale, 1f);
            yield return null;
        }

        target.localScale = Vector3.one;
    }

    private IEnumerator DamageFlashRoutine()
    {
        const float duration = 0.35f;
        const float maxAlpha = 0.36f;
        Color color = damageFlash.color;
        color.a = maxAlpha;
        damageFlash.color = color;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            color.a = Mathf.Lerp(maxAlpha, 0f, Mathf.Clamp01(elapsed / duration));
            damageFlash.color = color;
            yield return null;
        }

        color.a = 0f;
        damageFlash.color = color;
    }

    public void ShowPerspectiveBanner(PerspectiveMode fromMode, PerspectiveMode toMode)
    {
        if (flipBanner == null) return;

        flipBanner.SetActive(true);
        if (flipBannerGroup != null) flipBannerGroup.alpha = 1f;

        // Только стрелка и отсчёт — без названий режимов.
        if (flipTitleText != null) flipTitleText.gameObject.SetActive(false);
        if (flipHintText != null) flipHintText.gameObject.SetActive(false);

        if (flipModeText != null)
        {
            flipModeText.gameObject.SetActive(true);
            flipModeText.text = GetDirectionArrow(fromMode, toMode);
            Color modeColor = GetModeColor(toMode);
            modeColor.a = 1f;
            flipModeText.color = modeColor;
            flipModeText.fontSize = 170f;
            flipModeText.rectTransform.sizeDelta = new Vector2(420f, 240f);
            flipModeText.rectTransform.anchoredPosition = new Vector2(0f, 70f);
        }

        if (flipBannerBackground != null)
        {
            Color background = GetModeColor(toMode);
            background.a = 0.42f;
            flipBannerBackground.color = background;
        }

        if (flipCountdownText != null)
        {
            flipCountdownText.gameObject.SetActive(true);
            flipCountdownText.text = "2";
            flipCountdownText.rectTransform.anchoredPosition = new Vector2(0f, -150f);
        }
    }

    public void SetPerspectiveCountdown(int value)
    {
        if (flipCountdownText != null) flipCountdownText.text = Mathf.Max(0, value).ToString();
    }

    public void HidePerspectiveBanner()
    {
        if (flipBanner != null) flipBanner.SetActive(false);
    }

    public void SetFlipFlash(float alpha)
    {
        if (flipFlash == null) return;

        bool visible = alpha > 0.001f;
        flipFlash.gameObject.SetActive(visible);
        if (!visible) return;

        // Переход затемняет экран до полной темноты (чёрная вспышка), а не белая.
        flipFlash.color = new Color(0f, 0f, 0f, Mathf.Clamp01(alpha));
    }

    private static string GetDirectionArrow(PerspectiveMode fromMode, PerspectiveMode toMode)
    {
        bool fromHorizontal = fromMode == PerspectiveMode.Normal || fromMode == PerspectiveMode.Mirror;
        bool toHorizontal = toMode == PerspectiveMode.Normal || toMode == PerspectiveMode.Mirror;

        // Горизонталь → противоположная горизонталь: обоюдная стрелка.
        if (fromHorizontal && toHorizontal) return "\u2194";

        switch (toMode)
        {
            case PerspectiveMode.Fall:
                return "\u2193";
            case PerspectiveMode.Rise:
                return "\u2191";
            case PerspectiveMode.Mirror:
                return "\u2190";
            case PerspectiveMode.Normal:
                return "\u2192";
            default:
                return "\u2190";
        }
    }

    private static Color GetModeColor(PerspectiveMode mode)
    {
        switch (mode)
        {
            case PerspectiveMode.Mirror:
                return new Color(0.35f, 0.85f, 1f, 0.42f);
            case PerspectiveMode.Fall:
                return new Color(1f, 0.55f, 0.2f, 0.42f);
            case PerspectiveMode.Rise:
                return new Color(0.9f, 0.4f, 1f, 0.42f);
            default:
                return new Color(0.8f, 0.8f, 0.8f, 0.42f);
        }
    }

    public void OnGodModeButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.ToggleGodMode();
    }

    public void OnPlayButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.StartGame();
    }

    public void OnPauseButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.PauseGame();
    }

    public void OnChangeTrackButton()
    {
        if (TrackBrowser.Instance != null) TrackBrowser.Instance.Open();
    }

    public void OnResumeButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.ResumeGame();
    }

    public void OnRestartButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.RestartGame();
    }

    public void OnMenuButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.GoToMenu();
    }
}
