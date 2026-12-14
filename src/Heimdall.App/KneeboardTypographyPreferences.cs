using System.Windows;
using Heimdall.Application;
using Heimdall.Infrastructure;
using Heimdall.Application.Interfaces;

namespace Heimdall.App
{

    /// <summary>App boundary for the active profile's single kneeboard typography configuration.</summary>
    internal static class KneeboardTypographyPreferences
    {
        private static event Action? Changed;
        internal static void NotifyApplied() => Changed?.Invoke();
        internal static void Observe(FrameworkElement owner, Action refresh)
        {
            owner.Loaded += (_, _) => { Changed -= refresh; Changed += refresh; refresh(); };
            owner.Unloaded += (_, _) => Changed -= refresh;
        }
        internal static void Show(Window owner, IDcsModuleWorkspaceContext? context, Guid? selected = null)
        {
            var workspace = context?.Working ?? context?.Saved;
            var controllers = workspace?.Diagrams.Select(diagram => (Diagram: diagram,
                Page: DcsKneeboardDraftProjection.CreateCombined(workspace, diagram, workspace.Assignments, workspace.Labels))).ToArray() ?? [];
            var selectedId = selected ?? (Guid.TryParse(context?.State.Selection.ControllerId, out var id) ? id : Guid.Empty);
            new KneeboardTypographyWindow(controllers, selectedId) { Owner = owner }.ShowDialog();
        }
        internal static FileKneeboardTypographyStore? Store { get; set; }
        internal static KneeboardTypography Current => Store?.Current ?? KneeboardTypography.Default;
    }
}
