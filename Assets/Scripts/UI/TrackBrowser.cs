using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TrackBrowser : MonoBehaviour
{
    public static TrackBrowser Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private Transform listContent;
    [SerializeField] private Button rowTemplate;
    [SerializeField] private TextMeshProUGUI pathText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private Button upButton;
    [SerializeField] private Button closeButton;
    [SerializeField] private ScrollRect scrollRect;

    private readonly List<GameObject> rows = new List<GameObject>();
    private string currentDirectory;
    private bool loading;

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        if (upButton != null) upButton.onClick.AddListener(GoUp);
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        if (panel != null) panel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!IsOpen)
        {
            if (GameManager.Instance != null &&
                GameManager.Instance.State == GameState.Menu &&
                Keyboard.current != null &&
                (Keyboard.current.tKey.wasPressedThisFrame || Keyboard.current.f2Key.wasPressedThisFrame))
            {
                Open();
            }
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    public void Open()
    {
        if (panel == null) return;

        panel.SetActive(true);
        loading = false;
        SetStatus(string.Empty);

        if (string.IsNullOrEmpty(currentDirectory) || !Directory.Exists(currentDirectory))
        {
            currentDirectory = GetInitialDirectory();
        }

        BuildList();
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        ClearRows();
    }

    private string GetInitialDirectory()
    {
        string music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (!string.IsNullOrEmpty(music) && Directory.Exists(music)) return music;

        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(home) && Directory.Exists(home)) return home;

        return Application.persistentDataPath;
    }

    private void GoUp()
    {
        if (string.IsNullOrEmpty(currentDirectory)) return;

        DirectoryInfo parent = Directory.GetParent(currentDirectory);
        if (parent == null)
        {
            SetStatus("Это корневая папка.");
            return;
        }

        currentDirectory = parent.FullName;
        BuildList();
    }

    private void BuildList()
    {
        ClearRows();

        if (pathText != null) pathText.text = currentDirectory;
        if (listContent == null || rowTemplate == null) return;

        AddRow("RANDOM", () =>
        {
            AudioManager.Instance.SelectRandom();
            Close();
        }, new Color(0.25f, 0.22f, 0.08f, 0.85f));

        AudioClip[] builtIn = AudioManager.Instance != null ? AudioManager.Instance.BuiltInTracks : null;
        if (builtIn != null)
        {
            for (int i = 0; i < builtIn.Length; i++)
            {
                if (builtIn[i] == null) continue;

                int index = i;
                AddRow("[TRACK] " + PrettyName(builtIn[i].name), () =>
                {
                    AudioManager.Instance.SelectBuiltInTrack(index);
                    Close();
                }, new Color(0.16f, 0.18f, 0.25f, 0.85f));
            }
        }

        try
        {
            string[] directories = Directory.GetDirectories(currentDirectory);
            Array.Sort(directories, StringComparer.OrdinalIgnoreCase);

            foreach (string directory in directories)
            {
                string path = directory;
                AddRow("[DIR] " + Path.GetFileName(directory), () =>
                {
                    currentDirectory = path;
                    BuildList();
                }, new Color(0.12f, 0.18f, 0.12f, 0.8f));
            }

            string[] files = Directory.GetFiles(currentDirectory);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (string file in files)
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (extension != ".mp3" && extension != ".ogg" && extension != ".wav") continue;

                string path = file;
                AddRow("[AUDIO] " + Path.GetFileName(file), () =>
                {
                    if (!loading) StartCoroutine(LoadFile(path));
                }, new Color(0.22f, 0.13f, 0.09f, 0.85f));
            }
        }
        catch (Exception exception)
        {
            SetStatus("Не удалось открыть папку: " + exception.Message);
        }

        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;

        if (IsOpen && EventSystem.current != null && rows.Count > 0)
        {
            EventSystem.current.SetSelectedGameObject(rows[0]);
        }
    }

    private void AddRow(string label, UnityAction action, Color color)
    {
        Button row = Instantiate(rowTemplate, listContent);
        row.gameObject.SetActive(true);

        TextMeshProUGUI text = row.GetComponentInChildren<TextMeshProUGUI>();
        if (text != null)
        {
            text.text = label;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.Left;
            text.raycastTarget = false;
        }

        Image image = row.GetComponent<Image>();
        if (image != null)
        {
            image.color = color;
            image.raycastTarget = true;
        }

        row.onClick.RemoveAllListeners();
        row.onClick.AddListener(action);
        rows.Add(row.gameObject);
    }

    private IEnumerator LoadFile(string path)
    {
        loading = true;
        SetStatus("Загрузка: " + Path.GetFileName(path));

        bool success = false;
        string error = string.Empty;

        yield return AudioManager.Instance.LoadExternalTrack(path, (ok, message) =>
        {
            success = ok;
            error = message;
        });

        loading = false;

        if (success)
        {
            SetStatus("Загружено: " + Path.GetFileName(path));
            Close();
        }
        else
        {
            SetStatus("Ошибка: " + error);
        }
    }

    private void ClearRows()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] != null) Destroy(rows[i]);
        }

        rows.Clear();
    }

    private void SetStatus(string message)
    {
        if (statusText != null) statusText.text = message;
    }

    private static string PrettyName(string name)
    {
        if (string.IsNullOrEmpty(name)) return string.Empty;
        return name.Replace('_', ' ').ToUpperInvariant();
    }
}
