using System.Windows;
using System.Windows.Controls;
using Heimdall.Application;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Shares diagram presenter, viewport lifetime, clearing, and artwork rendering across multi-sim assignment drawing coordinators.</summary>
    internal abstract class GameAssignmentDrawingBase(
        Window owner,
        Canvas canvas,
        ScrollViewer scroll,
        Slider zoom,
        string viewportLayoutKey,
        WorkspaceDrawingPreview preview)
    {
        #region BEGIN Public
        /// <summary>Gets the shared interactive hardware diagram presenter.</summary>
        internal HardwareDiagramPresenter Presenter { get; } = new(canvas);
        /// <summary>Gets the shared zoom/pan diagram viewport.</summary>
        internal DiagramViewport Viewport { get; } = new(scroll, canvas, zoom, viewportLayoutKey);
        #endregion END Public

        /// <summary>Gets the owning window.</summary>
        protected Window Owner => owner;
        /// <summary>Gets the diagram canvas.</summary>
        protected Canvas Canvas => canvas;
        /// <summary>Gets the paired controller preview surface on the Devices tab.</summary>
        protected WorkspaceDrawingPreview Preview => preview;
        /// <summary>Gets the current preview artwork opacity for the owning window.</summary>
        protected double ArtworkOpacity => AppearanceManager.ArtworkOpacityFor(owner);

        /// <summary>Enables drag-panning on the shared diagram viewport.</summary>
        protected void EnablePanning() => Viewport.EnablePanning();

        /// <summary>Fits the rendered diagram into the visible viewport.</summary>
        protected void FitViewport() => Viewport.Fit();

        /// <summary>Clears canvas visuals, hit-test regions, and optionally the Devices tab preview.</summary>
        protected void ClearDrawingSurface(bool clearPreview = true)
        {
            if (clearPreview) preview.Clear();
            canvas.Children.Clear();
            Presenter.Regions.Clear();
        }

        /// <summary>Renders a projected diagram into the interactive canvas and optionally the Devices tab preview.</summary>
        protected void ShowDiagram(
            UiLayerDiagram diagram,
            KneeboardComposite page,
            HardwareDiagramInteractions interactions,
            Func<HardwareGraphicControl, string>? tooltip = null,
            bool showPreview = true)
        {
            var opacity = ArtworkOpacity;
            if (showPreview) preview.Show(diagram, page, opacity);
            Presenter.Show(diagram, page, interactions, opacity, tooltip);
        }

        /// <summary>Rebinds interactive context-menu and drag/drop actions without redrawing the diagram.</summary>
        protected void RefreshDiagramActions(HardwareDiagramInteractions interactions) => Presenter.RefreshActions(interactions);

        /// <summary>Executes UI updates while temporarily suppressing user-change handlers on the workspace context.</summary>
        protected static void WithRefreshing(GameProfileWorkspaceContextBase context, Action action)
        {
            var previous = context.Refreshing;
            context.Refreshing = true;
            try { action(); }
            finally { context.Refreshing = previous; }
        }
    }
}
