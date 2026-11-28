using UnityEngine;

/// <summary>
/// Touch has no hover, so the tap that should show an item's details would also buy or learn it.
/// On touch, the first tap on a target only selects it (shows the details) and the second tap on the
/// same target acts. Mouse and gamepad act at once, as before.
/// </summary>
public static class TouchConfirm
{
    private static Object armed;

    /// <summary>True when the action on <paramref name="target"/> should run now.</summary>
    public static bool Ready(Object target)
    {
        if (!IsTouch) { armed = null; return true; }
        if (armed == target) { armed = null; return true; }
        armed = target;
        return false;
    }

    public static void Clear() { armed = null; }

    /// <summary>True while a finger is on the screen (also in the frame the finger is lifted).</summary>
    public static bool IsTouch => Input.touchCount > 0;
}
