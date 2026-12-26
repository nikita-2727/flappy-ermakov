using UnityEngine;
using UnityEngine.InputSystem;

public class MusicDebugUI : MonoBehaviour
{
    [SerializeField] private bool visible = false;

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
        {
            visible = !visible;
        }
    }

    private void OnGUI()
    {
        if (!visible || MusicAnalyzer.Instance == null) return;

        MusicAnalyzer analyzer = MusicAnalyzer.Instance;
        float speed = SpeedController.Instance != null ? SpeedController.Instance.CurrentSpeed : 0f;

        GUI.Box(new Rect(20f, 270f, 280f, 200f), "MUSIC DEBUG (F1)");
        GUI.Label(new Rect(35f, 300f, 250f, 20f), $"Energy: {analyzer.Energy01:0.00}");
        GUI.Label(new Rect(35f, 320f, 250f, 20f), $"Bass: {analyzer.Bass01:0.00}");
        GUI.Label(new Rect(35f, 340f, 250f, 20f), $"Beat pulse: {analyzer.BeatPulse:0.00}");
        GUI.Label(new Rect(35f, 360f, 250f, 20f), $"Beat: {analyzer.BeatThisFrame}");
        GUI.Label(new Rect(35f, 380f, 250f, 20f), $"Speed: {speed:0.00}");
        float slow = CulminationWatcher.Instance != null ? CulminationWatcher.Instance.SlowEnergy : 0f;
        GUI.Label(new Rect(35f, 400f, 250f, 20f), $"Slow energy: {slow:0.00}");

        GUI.DrawTexture(
            new Rect(35f, 425f, 250f * analyzer.Energy01, 8f),
            Texture2D.whiteTexture);
    }
}
