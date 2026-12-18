using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Squadrons;

namespace Heimdall.App.Games.Squadrons
{
    /// <summary>Supplies typed native projections and policy to the common workspace state and lifetime.</summary>
    internal sealed class SquadronsWorkspaceContext(GameWorkspaceServices services, IWorkspaceScheduler? scheduler = null)
        : GameProfileAppWorkspaceContextBase(services, scheduler),
          ISquadronsWorkspaceContext<SquadronsProfileBackend, SquadronsWorkspaceRow>
    {
        #region BEGIN Public
        /// <inheritdoc/>
        public SquadronsProfileBackend Backend { get; } = new();
        internal IReadOnlyList<WorkspaceHardware> Drawings { get; set; } = [];
        /// <inheritdoc/>
        public IReadOnlyList<SquadronsWorkspaceRow> Rows { get; set; } = [];
        internal IReadOnlyList<ControllerObservation> ControllerInputs { get; set; } = [];
        internal const string CommandDragFormat = "heimdall.squadrons.command";
        internal string? SourceDirectory { get; set; }
        internal string? FocusedConcept { get; set; }
        internal HardwareGraphicControl? InspectedControl { get; set; }
        internal string? AssignmentSource { get; set; }
        internal string DrawingSection { get; set; } = "All";
        internal string? SelectedController => State.Selection.ControllerId is { } id &&
            id.StartsWith("squadrons.joystick.", StringComparison.Ordinal) &&
            (_controllers ??= new(() => Session, (document, key) => document.Profile.Devices.Any(device => device.LogicalId == key))).Get(id, false) ? id : null;
        private ProfileContentCache<string, bool>? _controllers;
        internal bool ScanningInputs => Scanning;
        #endregion END Public
        protected override NativeWorkspaceFacts ReadNativeFacts() => ProfileFacts(ProfileCapabilities(EditionAccess.Policy.HasPremium, Session?.CanLinkCapturedDevices == true));
        protected override bool SelectionReadOnly => AssignmentSource?.StartsWith("system.", StringComparison.Ordinal) == true ||
            IsSelectedControllerUnavailable;
    }
}
