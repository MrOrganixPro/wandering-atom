using UnityEngine;

/// <summary>
/// The game's real-time clock: Unity's unscaled time (it keeps running while the game is paused or
/// frozen, for menus, UI animation and the background). Everything reads real time through here, so
/// the editor's regression replay can drive it in fixed steps (see ReplayHooks); in the game itself
/// it is exactly Time.unscaledDeltaTime / Time.unscaledTime.
/// </summary>
public static class GameTime
{
    /// <summary>Real seconds since the last frame (Time.unscaledDeltaTime).</summary>
    public static float UnscaledDeltaTime
    {
        get
        {
#if UNITY_EDITOR
            if (ReplayHooks.Active) return ReplayHooks.FrameStep;
#endif
            return Time.unscaledDeltaTime;
        }
    }

    /// <summary>Real seconds since the game started (Time.unscaledTime).</summary>
    public static float UnscaledTime
    {
        get
        {
#if UNITY_EDITOR
            if (ReplayHooks.Active) return ReplayHooks.ReplayTime;
#endif
            return Time.unscaledTime;
        }
    }
}
