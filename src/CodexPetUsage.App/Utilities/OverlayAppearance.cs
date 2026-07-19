namespace CodexPetUsage.App.Utilities;

public static class OverlayAppearance
{
    public const int MinimumOpacityPercent = 40;
    public const int MaximumOpacityPercent = 100;
    public const int DefaultOpacityPercent = 85;

    public static int ClampOpacityPercent(int opacityPercent) =>
        Math.Clamp(opacityPercent, MinimumOpacityPercent, MaximumOpacityPercent);

    public static byte ToAlpha(int opacityPercent) =>
        (byte)Math.Round(
            byte.MaxValue * ClampOpacityPercent(opacityPercent) / 100d,
            MidpointRounding.AwayFromZero);
}
