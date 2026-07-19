using CodexPetUsage.App.Utilities;

namespace CodexPetUsage.Tests;

public sealed class OverlayAppearanceTests
{
    [Theory]
    [InlineData(0, 40)]
    [InlineData(40, 40)]
    [InlineData(85, 85)]
    [InlineData(100, 100)]
    [InlineData(120, 100)]
    public void OpacityIsClampedToSupportedRange(int value, int expected)
    {
        Assert.Equal(expected, OverlayAppearance.ClampOpacityPercent(value));
    }

    [Theory]
    [InlineData(40, 102)]
    [InlineData(85, 217)]
    [InlineData(100, 255)]
    public void OpacityConvertsToAlpha(int value, byte expected)
    {
        Assert.Equal(expected, OverlayAppearance.ToAlpha(value));
    }
}
