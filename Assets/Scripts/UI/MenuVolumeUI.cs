using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MenuVolumeUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI volumeText;
    [SerializeField] private Button minusButton;
    [SerializeField] private Button plusButton;
    [SerializeField] private float step = 0.1f;

    private void Start()
    {
        if (minusButton != null) minusButton.onClick.AddListener(OnMinus);
        if (plusButton != null) plusButton.onClick.AddListener(OnPlus);

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.GameVolumeChanged += HandleVolumeChanged;
        }

        Refresh();
    }

    private void OnDestroy()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.GameVolumeChanged -= HandleVolumeChanged;
        }
    }

    private void OnMinus()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.AdjustGameVolume(-step);
    }

    private void OnPlus()
    {
        if (AudioManager.Instance != null) AudioManager.Instance.AdjustGameVolume(step);
    }

    private void HandleVolumeChanged(float value)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (volumeText == null) return;

        float volume = AudioManager.Instance != null ? AudioManager.Instance.GameVolume : 0f;
        volumeText.text = $"VOLUME: {Mathf.RoundToInt(volume * 100f)}%";
    }
}
