using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A small Yes/No question built at runtime over the current screen, so it also works in scenes without the
/// world's dialog (e.g. the skill tree on the level-up screen). It copies the look of a panel and a button
/// from the screen it is shown on.
/// </summary>
public static class ConfirmDialog
{
    static GameObject current;
    static Action onNo;

    public static bool IsOpen => current != null;

    /// <param name="host">Any object on the screen; the dialog covers its root canvas.</param>
    /// <param name="panelStyle">Image whose sprite and colour the dialog box copies (may be null).</param>
    /// <param name="font">Font for the texts.</param>
    public static void Show(Transform host, Image panelStyle, Font font, string title, string message, Action yes, Action no = null)
    {
        Close();
        var canvas = host.GetComponentInParent<Canvas>().rootCanvas;
        onNo = no;

        // full-screen blocker: nothing behind the question can be tapped
        current = new GameObject("ConfirmDialog", typeof(RectTransform), typeof(Image));
        var root = (RectTransform)current.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.sizeDelta = Vector2.zero;
        current.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        var box = NewChild(root, "Box", new Vector2(320f, 150f), Vector2.zero).gameObject.AddComponent<Image>();
        // solid box with a white frame (the panel sprites are partly transparent)
        box.color = new Color(0.17f, 0.15f, 0.12f, 1f);
        var frame = box.gameObject.AddComponent<Outline>();
        frame.effectColor = Color.white; frame.effectDistance = new Vector2(2f, -2f);

        AddText((RectTransform)box.transform, title, font, 20, FontStyle.Bold, new Vector2(300f, 30f), new Vector2(0f, 50f));
        AddText((RectTransform)box.transform, message, font, 15, FontStyle.Normal, new Vector2(290f, 50f), new Vector2(0f, 8f));
        var yesButton = AddButton((RectTransform)box.transform, Localization.GetText(3), font, new Vector2(-70f, -48f), () => { var a = yes; Close(); a?.Invoke(); });
        var noButton = AddButton((RectTransform)box.transform, Localization.GetText(4), font, new Vector2(70f, -48f), Cancel);

        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(noButton.gameObject); // gamepad: No is safe
    }

    /// <summary>Same as tapping No (Back button, B/Circle).</summary>
    public static void Cancel()
    {
        var a = onNo;
        Close();
        a?.Invoke();
    }

    static void Close()
    {
        if (current) UnityEngine.Object.Destroy(current);
        current = null;
        onNo = null;
    }

    static RectTransform NewChild(RectTransform parent, string name, Vector2 size, Vector2 pos)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size; rt.anchoredPosition = pos;
        return rt;
    }

    static Text AddText(RectTransform parent, string s, Font font, int size, FontStyle style, Vector2 box, Vector2 pos)
    {
        var t = NewChild(parent, "Text", box, pos).gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.fontStyle = style; t.color = Color.white; t.text = s;
        t.alignment = TextAnchor.MiddleCenter;
        t.resizeTextForBestFit = true; t.resizeTextMaxSize = size; t.resizeTextMinSize = 10;
        t.raycastTarget = false;
        return t;
    }

    static Button AddButton(RectTransform parent, string label, Font font, Vector2 pos, Action click)
    {
        var rt = NewChild(parent, "Button", new Vector2(110f, 32f), pos);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color(0.16f, 0.24f, 0.36f, 1f);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() => click());
        var outline = rt.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.8f); outline.effectDistance = new Vector2(1.5f, -1.5f);
        AddText(rt, label, font, 18, FontStyle.Bold, new Vector2(104f, 28f), Vector2.zero);
        return b;
    }
}
