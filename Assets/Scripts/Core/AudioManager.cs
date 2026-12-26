using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Источники звука")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioDistortionFilter musicDistortion;

    [Header("Музыка")]
    [SerializeField] private AudioClip[] musicTracks;
    [Range(0f, 1f)] [SerializeField] private float musicVolume = 0.28f;

    [Header("Звуковые эффекты")]
    [SerializeField] private AudioClip jumpClip;
    [SerializeField] private AudioClip scoreClip;
    [SerializeField] private AudioClip milestoneClip;
    [SerializeField] private AudioClip grandClip;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private AudioClip gameOverClip;
    [Range(0f, 1f)] [SerializeField] private float jumpVolume = 0.10f;
    [Range(0f, 1f)] [SerializeField] private float scoreVolume = 0.14f;
    [Range(0f, 1f)] [SerializeField] private float milestoneVolume = 0.28f;
    [Range(0f, 1f)] [SerializeField] private float grandVolume = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float hitVolume = 0.28f;
    [Range(0f, 1f)] [SerializeField] private float gameOverVolume = 0.34f;

    [Header("Эффекты за круг")]
    [SerializeField] private float pitchPerLoop = 0.03f;
    [SerializeField] private float maxPitch = 1.15f;
    [SerializeField] private float distortionPerLoop = 0.06f;
    [SerializeField] private float maxDistortion = 0.3f;

    private const string GameVolumeKey = "GameVolume";
    private const float DefaultGameVolume = 0f;

    private int lastTrackIndex = -1;
    private float lastMusicTime;
    private int lastAppliedVolumePercent = -1;

    public float MusicProgress01 { get; private set; }
    public int LoopCount { get; private set; } = 1;
    public float MusicTime => musicSource != null ? musicSource.time : 0f;
    public bool IsMusicPlaying => musicSource != null && musicSource.isPlaying;
    public float GameVolume { get; private set; }

    public event Action<int> LoopAdvanced;
    public event Action<float> GameVolumeChanged;

    // Выбор трека переживает перезагрузку сцены (Retry/Menu).
    private static bool selectedRandom = true;
    private static int selectedBuiltInIndex = 0;
    private static string selectedExternalPath = string.Empty;

    private AudioClip selectedExternalClip;
    private string selectedExternalName = string.Empty;
    private bool externalLoadInProgress;

    public AudioClip[] BuiltInTracks => musicTracks;
    public bool IsRandomSelected => selectedRandom;
    public bool IsExternalSelected => !string.IsNullOrEmpty(selectedExternalPath);

    public string SelectedTrackName
    {
        get
        {
            if (selectedRandom) return "RANDOM";
            if (!string.IsNullOrEmpty(selectedExternalPath))
            {
                return string.IsNullOrEmpty(selectedExternalName)
                    ? Path.GetFileNameWithoutExtension(selectedExternalPath)
                    : selectedExternalName;
            }
            if (musicTracks != null && selectedBuiltInIndex >= 0 && selectedBuiltInIndex < musicTracks.Length)
            {
                return musicTracks[selectedBuiltInIndex] != null ? musicTracks[selectedBuiltInIndex].name : "RANDOM";
            }
            return "RANDOM";
        }
    }

    public string CurrentTrackName
    {
        get
        {
            if (musicSource == null || musicSource.clip == null) return string.Empty;
            return musicSource.clip.name;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        // Общая громкость игры (0 по умолчанию — удобно для разработки и тестов).
        GameVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(GameVolumeKey, DefaultGameVolume));
        lastAppliedVolumePercent = Mathf.RoundToInt(GameVolume * 100f);
        AudioListener.volume = GameVolume;

        if (musicSource != null)
        {
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.volume = musicVolume;
            musicSource.pitch = 1f;
        }

        if (sfxSource != null)
        {
            sfxSource.playOnAwake = false;
        }

        if (musicDistortion != null) musicDistortion.distortionLevel = 0f;

        if (!selectedRandom && !string.IsNullOrEmpty(selectedExternalPath) && File.Exists(selectedExternalPath))
        {
            StartCoroutine(LoadExternalSelection());
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        UpdateMusicProgress();
    }

    private void UpdateMusicProgress()
    {
        if (musicSource == null || musicSource.clip == null)
        {
            MusicProgress01 = 0f;
            lastMusicTime = 0f;
            return;
        }

        float length = musicSource.clip.length;
        float time = musicSource.time;
        MusicProgress01 = length > 0.001f ? Mathf.Clamp01(time / length) : 0f;

        // AudioSource.time при loop перескакивает с конца в начало.
        if (musicSource.isPlaying && time + 0.25f < lastMusicTime)
        {
            HandleMusicLoop();
        }

        lastMusicTime = time;
    }

    private void HandleMusicLoop()
    {
        LoopCount++;

        if (musicSource != null)
        {
            musicSource.pitch = Mathf.Min(maxPitch, 1f + pitchPerLoop * (LoopCount - 1));
        }

        if (musicDistortion != null)
        {
            musicDistortion.distortionLevel = Mathf.Min(
                maxDistortion,
                distortionPerLoop * (LoopCount - 1));
        }

        LoopAdvanced?.Invoke(LoopCount);
    }

    public void SelectRandom()
    {
        selectedRandom = true;
        selectedBuiltInIndex = -1;
        selectedExternalPath = string.Empty;
        selectedExternalName = string.Empty;
        selectedExternalClip = null;
    }

    public void SetGameVolume(float value)
    {
        float clamped = Mathf.Clamp01(value);
        int percent = Mathf.RoundToInt(clamped * 100f);
        if (percent == lastAppliedVolumePercent && Mathf.Approximately(GameVolume, clamped))
        {
            AudioListener.volume = clamped;
            return;
        }

        lastAppliedVolumePercent = percent;
        GameVolume = percent / 100f;
        AudioListener.volume = GameVolume;
        PlayerPrefs.SetFloat(GameVolumeKey, GameVolume);
        PlayerPrefs.Save();
        GameVolumeChanged?.Invoke(GameVolume);
    }

    public void AdjustGameVolume(float delta)
    {
        SetGameVolume(GameVolume + delta);
    }

    public void SelectBuiltInTrack(int index)
    {
        if (musicTracks == null || index < 0 || index >= musicTracks.Length || musicTracks[index] == null) return;

        selectedRandom = false;
        selectedBuiltInIndex = index;
        selectedExternalPath = string.Empty;
        selectedExternalName = string.Empty;
        selectedExternalClip = null;
    }

    public void SelectExternalTrack(AudioClip clip, string path)
    {
        if (clip == null) return;

        selectedRandom = false;
        selectedBuiltInIndex = -1;
        selectedExternalPath = path;
        selectedExternalName = clip.name;
        selectedExternalClip = clip;
    }

    public void PlaySelectedMusic()
    {
        if (musicSource == null) return;

        if (selectedRandom)
        {
            PlayRandomBuiltIn();
            return;
        }

        if (!string.IsNullOrEmpty(selectedExternalPath))
        {
            if (selectedExternalClip != null)
            {
                PlayClip(selectedExternalClip);
            }
            else if (!externalLoadInProgress)
            {
                StartCoroutine(LoadExternalSelection());
            }
            return;
        }

        if (musicTracks != null && selectedBuiltInIndex >= 0 && selectedBuiltInIndex < musicTracks.Length)
        {
            PlayClip(musicTracks[selectedBuiltInIndex]);
            return;
        }

        PlayRandomBuiltIn();
    }

    private void PlayRandomBuiltIn()
    {
        if (musicSource == null || musicTracks == null || musicTracks.Length == 0) return;

        int index = UnityEngine.Random.Range(0, musicTracks.Length);
        if (musicTracks.Length > 1 && index == lastTrackIndex)
        {
            index = (index + 1) % musicTracks.Length;
        }

        lastTrackIndex = index;
        PlayClip(musicTracks[index]);
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip == null || musicSource == null) return;

        musicSource.Stop();
        musicSource.clip = clip;
        musicSource.time = 0f;
        musicSource.volume = musicVolume;
        musicSource.loop = true;
        musicSource.pitch = 1f;
        musicSource.Play();

        LoopCount = 1;
        MusicProgress01 = 0f;
        lastMusicTime = 0f;

        if (musicDistortion != null) musicDistortion.distortionLevel = 0f;
    }

    private IEnumerator LoadExternalSelection()
    {
        if (externalLoadInProgress) yield break;

        externalLoadInProgress = true;
        bool success = false;
        yield return LoadExternalTrack(selectedExternalPath, (ok, error) => success = ok);
        externalLoadInProgress = false;

        if (success && GameManager.Instance != null &&
            GameManager.Instance.State == GameState.Playing &&
            musicSource != null && !musicSource.isPlaying)
        {
            PlaySelectedMusic();
        }
    }

    public IEnumerator LoadExternalTrack(string path, Action<bool, string> onDone)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            onDone?.Invoke(false, "Файл не найден");
            yield break;
        }

        AudioType type = GetAudioType(path);
        if (type == AudioType.UNKNOWN)
        {
            onDone?.Invoke(false, "Поддерживаются .mp3, .ogg и .wav");
            yield break;
        }

        string uri;
        try
        {
            uri = new Uri(path).AbsoluteUri;
        }
        catch (Exception exception)
        {
            onDone?.Invoke(false, exception.Message);
            yield break;
        }

        using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(uri, type))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                onDone?.Invoke(false, request.error);
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
            if (clip == null)
            {
                onDone?.Invoke(false, "Не удалось декодировать аудио");
                yield break;
            }

            clip.name = Path.GetFileNameWithoutExtension(path);
            SelectExternalTrack(clip, path);
            onDone?.Invoke(true, string.Empty);
        }
    }

    private static AudioType GetAudioType(string path)
    {
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".mp3": return AudioType.MPEG;
            case ".ogg": return AudioType.OGGVORBIS;
            case ".wav": return AudioType.WAV;
            default: return AudioType.UNKNOWN;
        }
    }

    public void PauseMusic()
    {
        if (musicSource != null && musicSource.isPlaying) musicSource.Pause();
    }

    public void ResumeMusic()
    {
        if (musicSource != null) musicSource.UnPause();
    }

    public void StopMusic()
    {
        if (musicSource != null) musicSource.Stop();

        MusicProgress01 = 0f;
        LoopCount = 1;
        lastMusicTime = 0f;

        if (musicSource != null) musicSource.pitch = 1f;
        if (musicDistortion != null) musicDistortion.distortionLevel = 0f;
    }

    public void PlayJump() => PlaySfx(jumpClip, jumpVolume);
    public void PlayScore() => PlaySfx(scoreClip, scoreVolume);
    public void PlayMilestone() => PlaySfx(milestoneClip != null ? milestoneClip : scoreClip, milestoneVolume);
    public void PlayGrand() => PlaySfx(grandClip != null ? grandClip : milestoneClip, grandVolume);
    public void PlayHit() => PlaySfx(hitClip, hitVolume);
    public void PlayGameOver() => PlaySfx(gameOverClip, gameOverVolume);

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (clip != null && sfxSource != null)
        {
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }
}
