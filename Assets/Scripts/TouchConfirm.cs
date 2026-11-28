using UnityEngine;

/// <summary>
/// Touch has no hover, so the tap that should show an item's details would also buy or learn it.
/// On touch, the first tap on a target only selects it (shows the details) and the second tap on the
/// same target acts. Mouse and gamepad act at once, as before.
/// </summary>
public static class TouchConfirm
{
    private static object armed;

    /// <summary>True when the action on <paramref name="target"/> should run now.</summary>
    public static bool Ready(object target)
    {
        if (WasDrag) return false; // a drag is never a tap
        if (!IsTouch) { armed = null; return true; }
        if (Equals(armed, target)) { armed = null; return true; }
        armed = target;
        return false;
    }

    public static void Clear() { armed = null; }

    /// <summary>True when the finger moved more than about 3 mm between touching and lifting.</summary>
    public static bool WasDrag
    {
        get
        {
            if (Input.touchCount == 0) return false;
            Touch t = Input.GetTouch(0);
            float limit = Screen.dpi > 0 ? Screen.dpi * 0.12f : 30f;
            return (t.position - t.rawPosition).magnitude > limit;
        }
    }

    /// <summary>True while a finger is on the screen (also in the frame the finger is lifted).</summary>
    public static bool IsTouch => Input.touchCount > 0;
}
