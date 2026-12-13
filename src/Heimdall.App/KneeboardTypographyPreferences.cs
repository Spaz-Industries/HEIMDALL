using System.Windows;
using Heimdall.Application;
using Heimdall.Infrastructure;

namespace Heimdall.App
{

    /// <summary>App boundary for the active profile's single kneeboard typography configuration.</summary>
    internal static class KneeboardTypographyPreferences
    {
        private static event Action? Changed;
        internal static void NotifyApplied() => Changed?.Invoke();
        internal static void Observe(FrameworkElement owner, Action refresh)
        {
            owner.Loaded += (_, _) => { Changed -= refresh; Changed += refresh; };
            owner.Unloaded += (_, _) => Changed -= refresh;
        }
        internal static FileKneeboardTypographyStore? Store { get; set; }
        internal static KneeboardTypography Current => Store?.Current ?? KneeboardTypography.Default;
    }
}
