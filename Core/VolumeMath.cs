namespace VolumeTray.Core;

/// <summary>
/// Pure conversion and clamping logic between the Core Audio scalar (0.0–1.0) and percent (0–100).
/// </summary>
internal static class VolumeMath
{
    public const int MinPercent = 0;
    public const int MaxPercent = 100;

    /// <summary>Converts a Core Audio scalar (0.0–1.0) to a whole percent value (0–100).</summary>
    public static int ScalarToPercent(float scalar)
    {
        if (float.IsNaN(scalar))
        {
            return MinPercent;
        }

        var percent = (int)Math.Round(scalar * 100.0, MidpointRounding.AwayFromZero);
        return ClampPercent(percent);
    }

    /// <summary>Converts a percent value (clamped to 0–100) to a Core Audio scalar (0.0–1.0).</summary>
    public static float PercentToScalar(int percent) => ClampPercent(percent) / 100f;

    /// <summary>Applies a signed step in percentage points and clamps the result to 0–100.</summary>
    public static int ApplyStep(int currentPercent, int deltaPercent)
    {
        var target = (long)ClampPercent(currentPercent) + deltaPercent;
        return (int)Math.Clamp(target, MinPercent, MaxPercent);
    }

    public static int ClampPercent(int percent) => Math.Clamp(percent, MinPercent, MaxPercent);
}
