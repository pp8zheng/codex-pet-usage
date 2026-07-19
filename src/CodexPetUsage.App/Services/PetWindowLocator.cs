using CodexPetUsage.App.Models;
using CodexPetUsage.App.Native;

namespace CodexPetUsage.App.Services;

public sealed class PetWindowLocator
{
    private PetWindowFingerprint? manualFingerprint;

    public PetWindowLocator(PetWindowFingerprint? manualFingerprint)
    {
        this.manualFingerprint = manualFingerprint;
    }

    public WindowInfo? FindBestCandidate()
    {
        var candidates = NativeMethods.EnumerateTopLevelWindows()
            .Select(WindowInfo.TryRead)
            .Where(window => window is not null)
            .Cast<WindowInfo>()
            .Where(IsEligible)
            .Select(window => new ScoredWindow(window, Score(window)))
            .Where(candidate => candidate.Score >= 85)
            .OrderByDescending(candidate => candidate.Score)
            .ToArray();

        if (candidates.Length == 0 ||
            (candidates.Length > 1 && candidates[0].Score - candidates[1].Score < 15))
        {
            return null;
        }

        return candidates[0].Window;
    }

    public bool IsAllowedManualTarget(WindowInfo window) => IsChatGptWindow(window);

    public void SetManualFingerprint(PetWindowFingerprint fingerprint)
    {
        manualFingerprint = fingerprint;
    }

    public static PetWindowFingerprint CreateFingerprint(WindowInfo window)
    {
        var widthMargin = Math.Max(80, window.Rectangle.Width / 2);
        var heightMargin = Math.Max(80, window.Rectangle.Height / 2);
        return new PetWindowFingerprint(
            window.PackageFamilyName,
            window.ProcessName,
            window.ClassName,
            window.IsToolWindow,
            window.IsLayered,
            window.IsTopmost,
            Math.Max(32, window.Rectangle.Width - widthMargin),
            window.Rectangle.Width + widthMargin,
            Math.Max(32, window.Rectangle.Height - heightMargin),
            window.Rectangle.Height + heightMargin);
    }

    private static bool IsEligible(WindowInfo window)
    {
        return window.IsVisible &&
            !window.IsCloaked &&
            window.Rectangle.Width is >= 32 and <= 1200 &&
            window.Rectangle.Height is >= 32 and <= 1200 &&
            IsChatGptWindow(window);
    }

    private static bool IsChatGptWindow(WindowInfo window)
    {
        return window.PackageFamilyName?.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) == true ||
            window.ProcessName.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase) ||
            window.ProcessName.Equals("Codex", StringComparison.OrdinalIgnoreCase);
    }

    private int Score(WindowInfo window)
    {
        var score = 0;
        score += window.PackageFamilyName?.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) == true ? 40 : 0;
        score += window.ProcessName.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase) ? 15 : 0;
        score += window.IsToolWindow ? 25 : 0;
        score += window.IsLayered ? 20 : 0;
        score += window.IsTopmost ? 15 : 0;
        score += window.AppearsInTaskbar ? -60 : 20;
        score += window.HasCaption ? 0 : 8;
        score += window.Rectangle.Width <= 700 && window.Rectangle.Height <= 700 ? 15 : -40;
        score += window.Title.Equals("Codex", StringComparison.OrdinalIgnoreCase) ? 12 : 0;
        score += window.ClassName.StartsWith("Chrome_WidgetWin_", StringComparison.OrdinalIgnoreCase) ? 4 : 0;
        score += FingerprintMatches(window) ? 80 : 0;
        return score;
    }

    private bool FingerprintMatches(WindowInfo window)
    {
        var fingerprint = manualFingerprint;
        if (fingerprint is null)
        {
            return false;
        }

        var packageMatches = string.IsNullOrWhiteSpace(fingerprint.PackageFamilyName) ||
            string.Equals(fingerprint.PackageFamilyName, window.PackageFamilyName, StringComparison.OrdinalIgnoreCase);
        return packageMatches &&
            string.Equals(fingerprint.ProcessName, window.ProcessName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(fingerprint.ClassName, window.ClassName, StringComparison.Ordinal) &&
            fingerprint.IsToolWindow == window.IsToolWindow &&
            fingerprint.IsLayered == window.IsLayered &&
            fingerprint.IsTopmost == window.IsTopmost &&
            window.Rectangle.Width >= fingerprint.MinimumWidth &&
            window.Rectangle.Width <= fingerprint.MaximumWidth &&
            window.Rectangle.Height >= fingerprint.MinimumHeight &&
            window.Rectangle.Height <= fingerprint.MaximumHeight;
    }

    private sealed record ScoredWindow(WindowInfo Window, int Score);
}
