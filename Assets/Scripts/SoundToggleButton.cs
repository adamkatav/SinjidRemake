using UnityEngine;
using UnityEngine.UI;

/// <summary>Mute switch for all game audio. Saved in PlayerPrefs ("Muted") and applied when the game starts.</summary>
public class SoundToggleButton : MonoBehaviour
{
    public Text label;

    public static bool Muted
    {
        get => PlayerPrefs.GetInt("Muted", 0) == 1;
        set
        {
            PlayerPrefs.SetInt("Muted", value ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        AudioListener.volume = Muted ? 0f : 1f; // global, stays across scene loads
    }

    void OnEnable()
    {
        Localization.OnLanguageChanged += UpdateLabel;
        UpdateLabel();
    }

    void OnDisable()
    {
        Localization.OnLanguageChanged -= UpdateLabel;
    }

    public void Toggle()
    {
        Muted = !Muted;
        UpdateLabel();
    }

    void UpdateLabel()
    {
        if (!label) return;
        string text = null;
        try { text = Localization.GetText(Muted ? 4003 : 4002); }
        catch (System.Exception) { } // texts not loaded yet
        label.text = string.IsNullOrEmpty(text) || text == "NA" ? (Muted ? "Sound: Off" : "Sound: On") : text;
    }
}
