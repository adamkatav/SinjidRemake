using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fight animation speed (1x, 1.5x, 2x, 3x), saved in PlayerPrefs ("AnimSpeed"). CombatController applies it as
/// Time.timeScale during a fight and resets it to 1 when the fight scene ends, so walking and energy use in the
/// world are not affected.
/// </summary>
public class AnimationSpeedButton : MonoBehaviour
{
    static readonly float[] Steps = { 1f, 1.5f, 2f, 3f };
    public Text label;

    public static float Speed
    {
        get => PlayerPrefs.GetFloat("AnimSpeed", 1f);
        set { PlayerPrefs.SetFloat("AnimSpeed", value); PlayerPrefs.Save(); }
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

    public void Cycle()
    {
        int i = System.Array.FindIndex(Steps, s => Mathf.Approximately(s, Speed));
        Speed = Steps[(i + 1) % Steps.Length];
        UpdateLabel();
    }

    void UpdateLabel()
    {
        if (!label) return;
        string name = null;
        try { name = Localization.GetText(4004); }
        catch (System.Exception) { } // texts not loaded yet
        if (string.IsNullOrEmpty(name) || name == "NA") name = "Speed";
        label.text = name + ": " + Speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "x";
    }
}
