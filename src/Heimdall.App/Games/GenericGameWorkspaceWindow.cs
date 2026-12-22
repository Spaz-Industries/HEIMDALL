using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;
using Heimdall.Rendering;
using Microsoft.Win32;

namespace Heimdall.App.Games
{
    /// <summary>Generic WPF workspace host for any <see cref="IGameSimulatorModule"/>, requiring zero per-simulator XAML windows.</summary>
    public sealed class GenericGameWorkspaceWindow : GameWorkspaceWindow, IDisposable
    {
        private readonly IGameSimulatorModule _module;
        private readonly GenericGameWorkspaceContext _context;
        private readonly GenericGameProfileOperations _operations;
        private readonly ComboBox _gamePicker = new() { Width = 170, Margin = new Thickness(0, 0, 8, 0) };
        private readonly ComboBox _profilePicker = new() { Width = 240, DisplayMemberPath = "Name", Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _importButton = new() { Content = "Import…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _importFolderButton = new() { Content = "Import Folder…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Import all controller profiles discovered in a simulator folder." };
        private readonly Button _saveButton = new() { Content = "Save", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _discardButton = new() { Content = "Discard", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _exportButton = new() { Content = "Export…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _deployButton = new() { Content = "Deploy to Game…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false, ToolTip = "Deploy directly into existing simulator profile containers with automatic ZIP backup." };
        private readonly Button _restoreBackupButton = new() { Content = "Restore Backup…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Restore simulator profile containers from a previous HEIMDALL backup archive." };
        private readonly Button _exportPngButton = new() { Content = "Export PNG…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false };
        private readonly Button _exportPackButton = new() { Content = "Export Pack…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Export PNG reference sheets for all saved profiles in this simulator." };
        private readonly Button _axisCurvesButton = new() { Content = "Axis curves…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false, ToolTip = "Edit per-axis sensitivity, deadzone, neutral, and reactivity curves." };
        private readonly Button _renameButton = new() { Content = "Rename…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false, ToolTip = "Rename this configuration." };
        private readonly Button _duplicateButton = new() { Content = "Duplicate…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false, ToolTip = "Save an independent copy of this configuration." };
        private readonly Button _deleteButton = new() { Content = "Delete…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 12, 0), IsEnabled = false, ToolTip = "Delete this saved HEIMDALL configuration. Exported simulator files remain in place." };
        private readonly TextBlock _profileBadge = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _pendingText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _statusText = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        private readonly GameFeatureNavigation _featurePicker = new();
        private readonly FeatureActionBar _featureActions = new() { Margin = new Thickness(0, 4, 0, 6) };
        private readonly ContentControl _featureContent = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };
        private readonly ListBox _devicesList = new() { DisplayMemberPath = "Label" };
        private readonly TextBlock _deviceDetailsText = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        private readonly ComboBox _drawingPicker = new() { DisplayMemberPath = "Label", Margin = new Thickness(0, 4, 0, 10), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _physicalStatusText = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) };
        private readonly ComboBox _physicalPicker = new() { DisplayMemberPath = "Name", Margin = new Thickness(0, 0, 0, 6), MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Connected DirectInput controller to link for live input testing and capture." };
        private readonly Button _linkPhysicalButton = new() { Content = "Link", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false };
        private readonly Button _addControllerButton = new() { Content = "Add controller", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false, ToolTip = "Add the selected connected DirectInput controller to this profile." };
        private readonly Button _removeControllerButton = new() { Content = "Remove controller", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false, ToolTip = "Remove the selected controller from this profile." };
        private readonly Button _rescanPhysicalButton = new() { Content = "Rescan", Padding = new Thickness(12, 4, 12, 4) };
        private readonly Button _startTestButton = new() { Content = "Start input test", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(8, 0, 0, 0), IsEnabled = false, ToolTip = "Highlight pressed buttons and moved axes live on the diagram." };
        private readonly Button _stopTestButton = new() { Content = "Stop test", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0), IsEnabled = false };
        private readonly ComboBox _contextFilter = new() { Margin = new Thickness(0, 0, 6, 0), ToolTip = "Filter commands by simulator context." };
        private readonly ComboBox _typeFilter = new() { Width = 100, Margin = new Thickness(0, 0, 6, 0), ItemsSource = new[] { "All types", "Buttons", "Axes", "Chords" }, SelectedIndex = 0, ToolTip = "Filter commands by input type." };
        private readonly ComboBox _statusFilter = new() { Width = 105, ItemsSource = new[] { "All", "Assigned", "Unassigned" }, SelectedIndex = 0, ToolTip = "Filter by assignment status." };
        private readonly TextBox _searchBox = new() { Margin = new Thickness(0, 0, 6, 0), ToolTip = "Search commands by name, action ID, bound input, or context." };
        private readonly Button _clearFiltersButton = new() { Content = "Clear", Padding = new Thickness(12, 3, 12, 3) };
        private readonly TextBlock _bindingsCountText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        private readonly DataGrid _bindingsGrid = BuildBindingsGrid();
        private readonly TextBlock _editorSelectedLabel = new() { Text = "Select a command above to assign or clear its binding.", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
        private readonly ComboBox _slotPicker = new() { Width = 96, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Target binding slot." };
        private readonly ComboBox _inputPicker = new() { Margin = new Thickness(0, 0, 6, 0), ToolTip = "Primary button, POV direction, or axis." };
        private readonly Button _captureButton = new() { Content = "Capture…", Padding = new Thickness(10, 3, 10, 3), IsEnabled = false, ToolTip = "Press a button or move an axis on the linked controller to fill Input." };
        private readonly ComboBox _modifierPicker = new() { Width = 105, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Optional chord modifier button." };
        private readonly ComboBox _modePicker = new() { Width = 78, Margin = new Thickness(0, 0, 6, 0), ItemsSource = new[] { "Press", "Hold" }, SelectedIndex = 0, ToolTip = "Button trigger mode." };
        private readonly Button _assignButton = new() { Content = "Assign", Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false };
        private readonly Button _clearBindingButton = new() { Content = "Clear", Padding = new Thickness(12, 3, 12, 3), IsEnabled = false, ToolTip = "Clear the selected binding." };
        private readonly RadioButton _assignModeRadio = new() { Content = "Assign", IsChecked = true, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly RadioButton _testModeRadio = new() { Content = "Test inputs", Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly StackPanel _testActionBar = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed };
        private readonly DockPanel _commandsPane = new();
        private readonly InputTestEventsPanel _eventsPanel = new() { Visibility = Visibility.Collapsed };
        private const string GenericCommandDragFormat = "heimdall.generic.command";
        private readonly Button _fitDiagramButton = new() { Content = "Fit", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(8, 0, 0, 0), ToolTip = "Fit the controller drawing to the viewport." };
        private readonly GameDrawingView _drawingView = new();
        private readonly HardwareDiagramPresenter _diagramPresenter;
        private readonly DiagramViewport _diagramViewport;
        private readonly HardwareInputFeedback _inputFeedback;
        private readonly GenericDirectInputCapture _capture;
        private IReadOnlyList<WorkspaceHardware> _drawings = [];
        private DetectedDcsDevice[] _physicalDevices = [];
        private Point? _dragStart;
        private string? _selectedCalloutKey;
        private bool _disposed;
        private bool _allowClose;

        #region BEGIN Public
        /// <summary>Initializes a generic workspace window for <paramref name="module"/> without modifying active simulator files.</summary>
        public GenericGameWorkspaceWindow(IGameSimulatorModule module, GameWorkspaceServices services, Guid? initial = null)
        {
            ArgumentNullException.ThrowIfNull(module);
            ArgumentNullException.ThrowIfNull(services);
            _module = module;
            EditionAccess.Policy.RequireSimulator(module.Descriptor.BackendId);
            _context = new(module, services);
            _typeFilter.ItemsSource = _context.Backend.Capabilities.ModifierChords
                ? new[] { "All types", "Buttons", "Axes", "Chords" }
                : new[] { "All types", "Buttons", "Axes" };
            _typeFilter.SelectedIndex = 0;
            _diagramPresenter = new(_drawingView.Surface);
            _diagramViewport = new(_drawingView.Viewport, _drawingView.Surface, _drawingView.Zoom, module.Descriptor.BackendId + ".diagram.zoom");
            _inputFeedback = new(this, _diagramPresenter, message => _statusText.Text = message, UpdateInputActivity, context: _context);
            _inputFeedback.StateChanged += (_, _) => UpdateInputTestButtons();
            _inputFeedback.EventRecorded += _eventsPanel.AddEntry;
            _capture = new(this, OnInputCaptured, message => _statusText.Text = message, UpdateCaptureButton);
            _operations = new(
                _context,
                () => { if (_context.Session is { } s) RememberSavedWorkspace(s.Snapshot); RefreshView(); _statusText.Text = $"{GameName} profile saved."; },
                () => { RefreshView(); _statusText.Text = "Draft changes discarded."; });
            Title = "HEIMDALL — " + GameName;
            Icon = ApplicationBranding.Icon;
            Width = 1360;
            Height = 840;
            MinWidth = 1040;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            AppearanceManager.SetTarget(this, module.Descriptor.WorkspaceWindowKey);
            AppearanceManager.Attach(this);
            Content = BuildLayout();
            ConfigureWorkspace(_featureContent, _featureActions,
            [
                new("controllers", BuildControllersView),
                new("assignments", BuildAssignmentsView)
            ]);
            BindWorkspaceContext(_context, RefreshView);
            ConfigureWorkspaceCommands(_saveButton, _discardButton, _pendingText);
            RegisterWorkspaceCleanup(Dispose);
            WireControls();
            _context.WithRefreshing(() => _featurePicker.SelectedIndex = 0);
            NavigateToFeature("controllers");
            ReloadProfiles(initial);
            if (initial is { } id && _context.Services.Store.List().Any(x => x.Id == id && x.BackendId == GameBackendId))
                LoadProfile(id);
            Loaded += async (_, _) =>
            {
                try
                {
                    _drawings = await GameWorkspaceServices.HardwareAsync();
                    _context.Session?.SetDrawingCatalog(_drawings.Select(d => d.DeviceId).ToArray());
                    _context.WithRefreshing(() => _drawingPicker.ItemsSource = _drawings);
                    RescanPhysicalDevices();
                    AutoSelectDrawing();
                    RenderSelectedDiagram();
                }
                catch (Exception error) { _statusText.Text = "Unable to load bundled controller drawings: " + error.Message; }
            };
            RefreshView();
            _context.Refreshing = false;
        }

        /// <inheritdoc/>
        public override SimulatorDescriptor Simulator => _module.Descriptor;

        /// <summary>Releases workspace context and managed event subscriptions.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _inputFeedback.Dispose();
            _capture.Dispose();
            ClearWorkspaceFeatures();
            _context.Dispose();
            GC.SuppressFinalize(this);
        }
        #endregion END Public

        #region BEGIN private helpers
        /// <inheritdoc/>
        protected override bool HasWorkspaceChanges => _context.State.Dirty;
        /// <inheritdoc/>
        protected override bool CanSaveWorkspace => _context.Session is not null;
        /// <inheritdoc/>
        protected override IGameProfileOperations ProfileOperations => _operations;
        /// <inheritdoc/>
        protected override void ReportWorkspaceError(Exception exception) => _statusText.Text = exception.Message;
        /// <inheritdoc/>
        protected override bool CanCloseWorkspace() => _allowClose || ConfirmLeave();

        private static DataGrid BuildBindingsGrid()
        {
            var grid = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                SelectionMode = DataGridSelectionMode.Single
            };
            grid.Columns.Add(new DataGridTextColumn { Header = "Context", Binding = new Binding("Context"), Width = new DataGridLength(105), MinWidth = 75 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Command", Binding = new Binding("Command"), Width = new DataGridLength(1.6, DataGridLengthUnitType.Star), MinWidth = 160 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Bound Input", Binding = new Binding("Input"), Width = new DataGridLength(1, DataGridLengthUnitType.Star), MinWidth = 105 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Slot", Binding = new Binding("Slot"), Width = new DataGridLength(64) });
            grid.Columns.Add(new DataGridTextColumn { Header = "Mode", Binding = new Binding("Mode"), Width = new DataGridLength(86) });
            return grid;
        }

        private DockPanel BuildLayout()
        {
            var root = new DockPanel { Margin = new Thickness(12) };
            var header = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            var toolbar = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            toolbar.Children.Add(_gamePicker);
            toolbar.Children.Add(_profilePicker);
            toolbar.Children.Add(_importButton);
            if (_context.Backend is IGenericFolderImporter) toolbar.Children.Add(_importFolderButton);
            toolbar.Children.Add(_saveButton);
            toolbar.Children.Add(_discardButton);
            toolbar.Children.Add(_exportButton);
            if (_context.Backend is IGenericContainerDeployer)
            {
                toolbar.Children.Add(_deployButton);
                toolbar.Children.Add(_restoreBackupButton);
            }
            toolbar.Children.Add(_exportPngButton);
            toolbar.Children.Add(_exportPackButton);
            toolbar.Children.Add(_renameButton);
            toolbar.Children.Add(_duplicateButton);
            toolbar.Children.Add(_deleteButton);
            toolbar.Children.Add(_profileBadge);
            toolbar.Children.Add(_pendingText);
            header.Children.Add(toolbar);
            header.Children.Add(_statusText);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            ApplyThemeStyles();
            _featurePicker.Items.Add(new ListBoxItem { Content = "Controllers" });
            _featurePicker.Items.Add(new ListBoxItem { Content = "Assignments & Testing" });

            var navHost = new DockPanel();
            DockPanel.SetDock(_featurePicker, Dock.Top);
            DockPanel.SetDock(_featureActions, Dock.Top);
            navHost.Children.Add(_featurePicker);
            navHost.Children.Add(_featureActions);

            var workspaceGrid = new Grid();
            workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            workspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var controllersPane = new DockPanel();
            var devicesHeader = new TextBlock { Text = "Controllers in profile", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            ApplyStyle(devicesHeader, "AppLabel");
            DockPanel.SetDock(devicesHeader, Dock.Top);
            controllersPane.Children.Add(devicesHeader);
            controllersPane.Children.Add(_devicesList);
            Grid.SetColumn(controllersPane, 0);
            workspaceGrid.Children.Add(controllersPane);

            Grid.SetColumn(_featureContent, 2);
            workspaceGrid.Children.Add(_featureContent);
            navHost.Children.Add(workspaceGrid);

            root.Children.Add(navHost);
            return root;
        }

        private UserControl BuildControllersView()
        {
            var panel = new StackPanel { Margin = new Thickness(4) };
            var heading = new TextBlock { Text = "Controller setup & hardware link", FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
            ApplyStyle(heading, "AppLabel");
            panel.Children.Add(heading);
            panel.Children.Add(_deviceDetailsText);

            var drawingLabel = new TextBlock { Text = "Controller drawing (for selected controller)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) };
            ApplyStyle(drawingLabel, "AppLabel");
            panel.Children.Add(drawingLabel);
            panel.Children.Add(_drawingPicker);

            var physicalLabel = new TextBlock { Text = "Physical DirectInput controller", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 2) };
            ApplyStyle(physicalLabel, "AppLabel");
            panel.Children.Add(physicalLabel);
            panel.Children.Add(_physicalStatusText);
            panel.Children.Add(_physicalPicker);

            var actionRow = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            actionRow.Children.Add(_linkPhysicalButton);
            if (_context.Backend is INativeControllerCreator) actionRow.Children.Add(_addControllerButton);
            if (_context.Backend is ISimControllerRemoval) actionRow.Children.Add(_removeControllerButton);
            actionRow.Children.Add(_rescanPhysicalButton);
            if (_context.Backend is IGenericAxisTuningEditor)
            {
                _axisCurvesButton.Margin = new Thickness(12, 0, 0, 0);
                actionRow.Children.Add(_axisCurvesButton);
            }
            panel.Children.Add(actionRow);
            return new UserControl { Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel } };
        }

        private UserControl BuildAssignmentsView()
        {
            var outer = new DockPanel();
            var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var modeHint = new TextBlock { Text = "Select a controller, then a command and input.", VerticalAlignment = VerticalAlignment.Center };
            ApplyStyle(modeHint, "Hint");
            modeRow.Children.Add(_assignModeRadio);
            modeRow.Children.Add(_testModeRadio);
            modeRow.Children.Add(modeHint);
            DockPanel.SetDock(modeRow, Dock.Top);

            _startTestButton.Margin = new Thickness(0, 0, 6, 0);
            _stopTestButton.Margin = new Thickness(0);
            _testActionBar.Children.Add(_startTestButton);
            _testActionBar.Children.Add(_stopTestButton);
            DockPanel.SetDock(_testActionBar, Dock.Top);

            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star), MinWidth = 420 });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.05, GridUnitType.Star), MinWidth = 360 });

            var bindingsHeaderRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            bindingsHeaderRow.Children.Add(new TextBlock { Text = "Commands & Bindings", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            bindingsHeaderRow.Children.Add(_bindingsCountText);

            var filterBlock = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
            var filterRow1 = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            filterRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            filterRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            filterRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_contextFilter, 0);
            Grid.SetColumn(_typeFilter, 1);
            Grid.SetColumn(_statusFilter, 2);
            filterRow1.Children.Add(_contextFilter);
            filterRow1.Children.Add(_typeFilter);
            filterRow1.Children.Add(_statusFilter);

            var filterRow2 = new DockPanel();
            DockPanel.SetDock(_clearFiltersButton, Dock.Right);
            filterRow2.Children.Add(_clearFiltersButton);
            filterRow2.Children.Add(_searchBox);
            filterBlock.Children.Add(filterRow1);
            filterBlock.Children.Add(filterRow2);

            DockPanel.SetDock(bindingsHeaderRow, Dock.Top);
            DockPanel.SetDock(filterBlock, Dock.Top);
            _commandsPane.Children.Add(bindingsHeaderRow);
            _commandsPane.Children.Add(filterBlock);
            if (_context.Backend is IGenericBindingEditor editor)
            {
                _slotPicker.ItemsSource = editor.AvailableSlots;
                _slotPicker.SelectedIndex = 0;
                PopulateInputChoices(null);
                var editorPanel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                editorPanel.Children.Add(_editorSelectedLabel);

                var editorRow1 = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                editorRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                editorRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                editorRow1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid.SetColumn(_slotPicker, 0);
                Grid.SetColumn(_inputPicker, 1);
                Grid.SetColumn(_captureButton, 2);
                editorRow1.Children.Add(_slotPicker);
                editorRow1.Children.Add(_inputPicker);
                editorRow1.Children.Add(_captureButton);

                var editorRow2 = new StackPanel { Orientation = Orientation.Horizontal };
                editorRow2.Children.Add(_modifierPicker);
                editorRow2.Children.Add(_modePicker);
                editorRow2.Children.Add(_assignButton);
                editorRow2.Children.Add(_clearBindingButton);

                editorPanel.Children.Add(editorRow1);
                editorPanel.Children.Add(editorRow2);
                DockPanel.SetDock(editorPanel, Dock.Bottom);
                _commandsPane.Children.Add(editorPanel);
            }
            _commandsPane.Children.Add(_bindingsGrid);

            var leftHost = new Grid();
            leftHost.Children.Add(_commandsPane);
            leftHost.Children.Add(_eventsPanel);
            Grid.SetColumn(leftHost, 0);
            split.Children.Add(leftHost);

            var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Stretch, Background = Brushes.Transparent, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
            Grid.SetColumn(splitter, 1);
            split.Children.Add(splitter);

            var rightPanel = new DockPanel();
            var diagramHeaderRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(_fitDiagramButton, Dock.Right);
            diagramHeaderRow.Children.Add(_fitDiagramButton);
            diagramHeaderRow.Children.Add(new TextBlock { Text = "Interactive diagram", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(diagramHeaderRow, Dock.Top);
            _drawingView.Hint.Text = "Select a controller and drawing on the Controllers tab to inspect, drag-and-drop, or test inputs.";
            rightPanel.Children.Add(diagramHeaderRow);
            rightPanel.Children.Add(_drawingView);
            Grid.SetColumn(rightPanel, 2);
            split.Children.Add(rightPanel);

            outer.Children.Add(modeRow);
            outer.Children.Add(_testActionBar);
            outer.Children.Add(split);
            return new UserControl { Content = outer };
        }

        private void WireControls()
        {
            _context.WithRefreshing(() => InitializeSimulatorPicker(_gamePicker));
            _gamePicker.SelectionChanged += (_, _) =>
            {
                if (_context.Refreshing || ReadRequestedGameSwitch(_gamePicker) is not { } target) return;
                if (ConfirmLeave()) { RequestedGame = target; _allowClose = true; Close(); }
                else _context.WithRefreshing(() => ResetSimulatorPicker(_gamePicker));
            };
            _profilePicker.SelectionChanged += (_, _) =>
            {
                if (_context.Refreshing || _profilePicker.SelectedItem is not GameWorkspaceEntry entry || entry.Id == _context.Session?.Id) return;
                if (ConfirmLeave()) LoadProfile(entry.Id);
                else ReloadProfiles(_context.Session?.Id);
            };
            _featurePicker.SelectionChanged += (_, _) =>
            {
                if (_context.Refreshing) return;
                var key = _featurePicker.SelectedIndex == 1 ? "assignments" : "controllers";
                if (CurrentFeatureKey != key) { _inputFeedback.Stop(); _capture.Stop(); }
                NavigateToFeature(key);
                if (key == "assignments") RenderSelectedDiagram();
            };
            _devicesList.SelectionChanged += (_, _) => { if (!_context.Refreshing) { _inputFeedback.Stop(); _capture.Stop(); AutoSelectDrawing(); RefreshPhysicalState(); RefreshBindings(); RenderSelectedDiagram(); } };
            _drawingPicker.SelectionChanged += (_, _) =>
            {
                if (_context.Refreshing) return;
                DrawingSelectionChanged();
            };
            _linkPhysicalButton.Click += (_, _) => LinkPhysicalClicked();
            _addControllerButton.Click += (_, _) => AddControllerClicked();
            _removeControllerButton.Click += (_, _) => RemoveControllerClicked();
            _physicalPicker.SelectionChanged += (_, _) => { if (!_context.Refreshing) UpdatePhysicalButtons(); };
            _rescanPhysicalButton.Click += (_, _) => RescanPhysicalDevices();
            _startTestButton.Click += (_, _) => StartInputTestClicked();
            _stopTestButton.Click += (_, _) => _inputFeedback.Stop();
            _assignModeRadio.Checked += (_, _) => SetTestMode(false);
            _testModeRadio.Checked += (_, _) => SetTestMode(true);
            _contextFilter.SelectionChanged += (_, _) => { if (!_context.Refreshing) { RefreshBindings(); RenderSelectedDiagram(); } };
            _typeFilter.SelectionChanged += (_, _) => { if (!_context.Refreshing) RefreshBindings(); };
            _statusFilter.SelectionChanged += (_, _) => { if (!_context.Refreshing) RefreshBindings(); };
            _clearFiltersButton.Click += (_, _) => ClearFiltersClicked();
            _bindingsGrid.SelectionChanged += (_, _) => { if (!_context.Refreshing) SyncEditorSelection(); };
            _bindingsGrid.PreviewMouseLeftButtonDown += (_, e) => _dragStart = e.GetPosition(_bindingsGrid);
            _bindingsGrid.PreviewMouseMove += BindingsGridMouseMove;
            _fitDiagramButton.Click += (_, _) => _diagramViewport.Fit();
            _captureButton.Click += (_, _) => CaptureInputClicked();
            _assignButton.Click += (_, _) => AssignBindingClicked();
            _clearBindingButton.Click += (_, _) => ClearBindingClicked();
            _importButton.Click += (_, _) => ImportClicked();
            _importFolderButton.Click += (_, _) => ImportFolderClicked();
            _saveButton.Click += SaveClicked;
            _discardButton.Click += DiscardClicked;
            _exportButton.Click += (_, _) => ExportClicked();
            _deployButton.Click += (_, _) => DeployToGameClicked();
            _restoreBackupButton.Click += (_, _) => RestoreBackupClicked();
            _exportPngButton.Click += (_, _) => ExportPngClicked();
            _exportPackButton.Click += (_, _) => ExportPackClicked();
            _axisCurvesButton.Click += (_, _) => AxisCurvesClicked();
            _renameButton.Click += (_, _) => RenameClicked();
            _duplicateButton.Click += (_, _) => DuplicateClicked();
            _deleteButton.Click += (_, _) => DeleteClicked();
            _searchBox.TextChanged += (_, _) => { if (!_context.Refreshing) RefreshBindings(); };
        }

        private void ImportClicked()
        {
            var dialog = new OpenFileDialog { Title = _module.ImportDialogTitle, Filter = _module.ImportFileFilter };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var fileName = Path.GetFileName(dialog.FileName);
                var profile = _context.Backend.Import(_module.DefaultContextId, new Dictionary<string, string> { [fileName] = ReadSharedText(dialog.FileName) });
                var name = GameStoreProfileCatalog.UniqueImportName(_context.Services.Store, profile.Name, GameBackendId);
                var workspace = new GameWorkspace(1, Guid.NewGuid(), name, profile, new());
                InstallSession(workspace, null);
                _statusText.Text = $"Imported \"{workspace.Name}\" ({profile.Devices.Sum(d => d.Buttons.Count + d.Axes.Count)} bindings). Click Save to store it.";
            }
            catch (Exception error) { _statusText.Text = "Import failed: " + error.Message; }
        }

        private void ImportFolderClicked()
        {
            if (_context.Backend is not IGenericFolderImporter importer || !ConfirmLeave()) return;
            var dialog = new OpenFolderDialog { Title = importer.FolderImportDialogTitle };
            if (!string.IsNullOrWhiteSpace(importer.DefaultImportFolder) && Directory.Exists(importer.DefaultImportFolder))
                dialog.InitialDirectory = importer.DefaultImportFolder;
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var files = importer.DiscoverProfileFiles(dialog.FolderName);
                if (files.Count == 0)
                {
                    _statusText.Text = $"No importable {GameName} controller profiles found in {dialog.FolderName}.";
                    return;
                }
                GameWorkspace? firstWorkspace = null;
                string? firstRevision = null;
                var imported = 0;
                var skipped = 0;
                foreach (var file in files)
                {
                    try
                    {
                        var profile = _context.Backend.Import(_module.DefaultContextId, new Dictionary<string, string> { [Path.GetFileName(file)] = ReadSharedText(file) });
                        var name = GameStoreProfileCatalog.UniqueImportName(_context.Services.Store, profile.Name, GameBackendId);
                        var workspace = new GameWorkspace(1, Guid.NewGuid(), name, profile, new());
                        var revision = _context.Services.Store.Save(workspace, null);
                        firstWorkspace ??= workspace;
                        firstRevision ??= revision;
                        imported++;
                    }
                    catch (Exception) { skipped++; }
                }
                if (firstWorkspace is not null)
                {
                    InstallSession(firstWorkspace, firstRevision);
                    RememberSavedWorkspace(firstWorkspace);
                }
                _statusText.Text = skipped == 0
                    ? $"Imported and saved {imported} {GameName} profile(s) from {dialog.FolderName}."
                    : $"Imported and saved {imported} {GameName} profile(s) from {dialog.FolderName} ({skipped} skipped).";
            }
            catch (Exception error) { _statusText.Text = "Folder import failed: " + error.Message; }
        }

        private void AxisCurvesClicked(string? initialAxis = null)
        {
            if (_context.Session is not { } session || _context.Backend is not IGenericAxisTuningEditor editor) return;
            try
            {
                var curves = editor.ReadAxisTuning(session.Snapshot.Profile);
                var dialog = new GenericAxisTuningWindow(this, GameName, curves, initialAxis);
                if (dialog.ShowDialog() != true || dialog.SelectedTuning is not { } updated) return;
                session.ApplyNativeEdit(editor.CreateAxisTuningEdit(updated));
                RefreshView();
                _statusText.Text = $"Updated {updated.AxisName} axis curve (Sens {updated.Sensitivity}/{updated.SensitivityMinus}, DZ {updated.DeadZone}). Click Save to persist.";
            }
            catch (Exception error) { _statusText.Text = "Unable to update axis curve: " + error.Message; }
        }

        private void ExportClicked()
        {
            if (_context.Session is null || _context.Revision is null)
            {
                _statusText.Text = "Save the profile before exporting.";
                return;
            }
            var dialog = new OpenFolderDialog { Title = "Choose export folder for " + GameName };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var plan = _context.Backend.Export(_context.Session.Snapshot.Profile);
                if (plan.Files.Count == 0)
                {
                    _statusText.Text = plan.Diagnostics.Count > 0 ? plan.Diagnostics[0].Message : "Export blocked by validation diagnostics.";
                    return;
                }
                foreach (var (relativePath, content) in plan.Files)
                {
                    var destination = Path.Combine(dialog.FolderName, Path.GetFileName(relativePath));
                    File.WriteAllText(destination, content);
                }
                _statusText.Text = $"Exported {plan.Files.Count} file(s) to {dialog.FolderName}.";
            }
            catch (Exception error) { _statusText.Text = "Export failed: " + error.Message; }
        }

        private void ExportPngClicked()
        {
            if (_context.Session is null || _devicesList.SelectedItem is not GenericGameDeviceItem item || _drawingPicker.SelectedItem is not WorkspaceHardware hardware)
                return;
            var defaultName = (item.Device.Identity?.WindowsName ?? GameName).Replace(' ', '-') + ".png";
            var dialog = new SaveFileDialog { Title = "Save controller reference PNG", Filter = "PNG image (*.png)|*.png", FileName = defaultName };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var commands = _context.Backend.GetCatalog(_context.Session.Snapshot.Profile).Commands.ToDictionary(c => c.Id, StringComparer.Ordinal);
                var selectedContext = _contextFilter.SelectedItem as string ?? "All";
                var title = string.IsNullOrWhiteSpace(item.Device.Identity?.WindowsName) ? hardware.Label : item.Device.Identity.WindowsName;
                var composite = GameDrawingProjection.CreateComposite(
                    title, $"{GameName} · {selectedContext}", hardware.Diagram,
                    control => LabelsForControl(item.Device, commands, control.InputKey, selectedContext));
                var png = CompositeKneeboardRenderer.Render(hardware.Diagram, composite, $"{GameName} — {_context.Session.Name}");
                File.WriteAllBytes(dialog.FileName, png);
                _statusText.Text = "Saved reference PNG to " + dialog.FileName + ".";
            }
            catch (Exception error) { _statusText.Text = "PNG export failed: " + error.Message; }
        }

        private void LoadProfile(Guid id)
        {
            try
            {
                var loaded = _context.Services.Store.Load(id);
                InstallSession(loaded.Workspace, loaded.Revision);
                RememberSavedWorkspace(loaded.Workspace);
                _statusText.Text = "Loaded " + loaded.Workspace.Name + ".";
            }
            catch (Exception error) { _statusText.Text = "Unable to load profile: " + error.Message; }
        }

        private void InstallSession(GameWorkspace workspace, string? revision)
        {
            _context.Session = new GameProfileSession(
                _context.Backend, workspace, EditionAccess.Policy,
                _drawings.Select(d => d.DeviceId).ToArray(),
                () => _physicalDevices.Length > 0 ? _physicalDevices : _context.Services.CurrentDevices);
            _context.Revision = revision;
            ReloadProfiles(workspace.Id);
            RefreshView();
            _context.Refreshing = false;
        }

        private void RememberSavedWorkspace(GameWorkspace workspace)
        {
            _context.Services.Remember(GameStoreProfileCatalog.WithRecentSelection(
                _context.Services.Recent(), GameBackendId, workspace.Id, workspace.Name));
            ReloadProfiles(workspace.Id);
        }

        private void ReloadProfiles(Guid? selectedId) => _context.WithRefreshing(() =>
        {
            var entries = GameStoreProfileCatalog.ListEntries(_context.Services.Store, GameBackendId);
            _profilePicker.ItemsSource = entries;
            _profilePicker.SelectedItem = entries.FirstOrDefault(entry => entry.Id == selectedId);
        });

        private void RefreshView()
        {
            _context.WithRefreshing(() =>
            {
                var session = _context.Session;
                _profileBadge.Text = session is null ? "" : session.Name + (_context.Revision is null ? " (unsaved)" : "");
                var items = (session?.Snapshot.Profile.Devices ?? [])
                    .Select(device =>
                    {
                        var name = string.IsNullOrWhiteSpace(device.Identity?.WindowsName) ? device.LogicalId : device.Identity.WindowsName;
                        var count = device.Buttons.Count + device.Axes.Count;
                        return new GenericGameDeviceItem(device, $"{name} ({count})");
                    }).ToArray();
                var selectedId = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device.LogicalId;
                _devicesList.ItemsSource = items;
                _devicesList.SelectedItem = items.FirstOrDefault(i => i.Device.LogicalId == selectedId) ?? items.FirstOrDefault();

                var contexts = new List<string> { "All" };
                if (session is not null)
                    contexts.AddRange(_context.Backend.GetCatalog(session.Snapshot.Profile).Commands.Select(c => c.Category).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
                var previousContext = _contextFilter.SelectedItem as string ?? "All";
                _contextFilter.ItemsSource = contexts;
                _contextFilter.SelectedItem = contexts.Contains(previousContext) ? previousContext : "All";
            });
            _exportButton.IsEnabled = _context.Session is not null && _context.Revision is not null && !HasWorkspaceChanges;
            _deployButton.IsEnabled = _exportButton.IsEnabled && _context.Backend is IGenericContainerDeployer;
            _exportPackButton.IsEnabled = GameStoreProfileCatalog.ListEntries(_context.Services.Store, GameBackendId).Length > 0;
            _axisCurvesButton.IsEnabled = _context.Session is not null;
            _renameButton.IsEnabled = _context.Session is not null;
            _duplicateButton.IsEnabled = _context.Session is not null;
            _deleteButton.IsEnabled = _context.Session is not null && _context.Revision is not null;
            AutoSelectDrawing();
            RefreshPhysicalState();
            PopulateInputChoices(_drawingPicker.SelectedItem as WorkspaceHardware);
            RefreshBindings();
            RenderSelectedDiagram();
            RefreshWorkspaceState();
        }

        private void AutoSelectDrawing()
        {
            if (_drawings.Count == 0 || _devicesList.SelectedItem is not GenericGameDeviceItem item) return;
            var savedId = _context.Session?.DrawingId(item.Device.LogicalId);
            var matched = !string.IsNullOrWhiteSpace(savedId)
                ? _drawings.FirstOrDefault(hw => string.Equals(hw.DeviceId, savedId, StringComparison.OrdinalIgnoreCase))
                : null;
            matched ??= FindMatchingDrawing(item.Device.Identity?.WindowsName ?? "");
            _context.WithRefreshing(() => _drawingPicker.SelectedItem = matched);
        }

        private void DrawingSelectionChanged()
        {
            var selected = _drawingPicker.SelectedItem as WorkspaceHardware;
            if (_context.Session is { } session && _devicesList.SelectedItem is GenericGameDeviceItem item)
            {
                try
                {
                    ApplyControllerDrawing(session, item.Device.LogicalId, selected?.DeviceId);
                    RefreshWorkspaceState();
                }
                catch (Exception error) { _statusText.Text = "Unable to update controller drawing: " + error.Message; }
            }
            PopulateInputChoices(selected);
            RenderSelectedDiagram();
        }

        private static void ApplyControllerDrawing(GameProfileSession session, string logicalId, string? drawingId)
        {
            var currentId = session.DrawingId(logicalId);
            if (string.Equals(currentId, drawingId, StringComparison.OrdinalIgnoreCase)) return;
            if (!string.IsNullOrWhiteSpace(currentId))
                session.ChangeDrawing(logicalId, null);
            if (!string.IsNullOrWhiteSpace(drawingId))
                session.ChangeDrawing(logicalId, drawingId);
        }

        private WorkspaceHardware? FindMatchingDrawing(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName)) return null;
            var exact = _drawings.FirstOrDefault(hw => string.Equals(hw.Label, deviceName, StringComparison.OrdinalIgnoreCase));
            if (exact is not null) return exact;
            var tokens = deviceName.Split([' ', '-', '_', '/'], StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length >= 3 && !t.Equals("HOTAS", StringComparison.OrdinalIgnoreCase)).ToArray();
            return _drawings
                .Select(hw => (Hardware: hw, Score: tokens.Count(t => hw.Label.Contains(t, StringComparison.OrdinalIgnoreCase) || hw.DeviceId.Contains(t, StringComparison.OrdinalIgnoreCase))))
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .Select(x => x.Hardware)
                .FirstOrDefault();
        }

        private void ClearFiltersClicked()
        {
            _context.WithRefreshing(() =>
            {
                _contextFilter.SelectedItem = "All";
                _typeFilter.SelectedIndex = 0;
                _statusFilter.SelectedIndex = 0;
                _searchBox.Text = "";
            });
            RefreshBindings();
            RenderSelectedDiagram();
            RefreshWorkspaceState();
        }

        private void ApplyThemeStyles()
        {
            foreach (var combo in new[] { _gamePicker, _profilePicker, _drawingPicker, _physicalPicker, _contextFilter, _typeFilter, _statusFilter, _slotPicker, _inputPicker, _modifierPicker, _modePicker })
                ApplyStyle(combo, "AppComboBox");
            ApplyStyle(_searchBox, "AppTextBox");
            foreach (var button in new[] { _clearFiltersButton, _fitDiagramButton, _startTestButton, _stopTestButton, _captureButton, _assignButton, _clearBindingButton, _linkPhysicalButton, _addControllerButton, _removeControllerButton, _rescanPhysicalButton })
                ApplyStyle(button, "ToolbarActionButton");
            ApplyStyle(_bindingsCountText, "AppLabel");
            ApplyStyle(_editorSelectedLabel, "AppLabel");
            ApplyStyle(_physicalStatusText, "AppLabel");
            ApplyStyle(_deviceDetailsText, "AppLabel");
            ApplyStyle(_devicesList, "WorkspaceControllerList");
        }

        private void RescanPhysicalDevices()
        {
            _capture.Stop();
            _physicalDevices = _context.Services.Discover().Where(d => d.Connected).ToArray();
            _context.WithRefreshing(() =>
            {
                var current = (_physicalPicker.SelectedItem as DetectedDcsDevice)?.PhysicalGuid;
                _physicalPicker.ItemsSource = _physicalDevices;
                _physicalPicker.SelectedItem = _physicalDevices.FirstOrDefault(d => d.PhysicalGuid == current) ?? (_physicalDevices.Length > 0 ? _physicalDevices[0] : null);
            });
            RefreshPhysicalState();
        }

        private void RefreshPhysicalState()
        {
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var matched = ResolvePhysicalDevice(device);
            UpdatePhysicalButtons();
            if (device is null)
            {
                _deviceDetailsText.Text = "Import or select a saved configuration to inspect its bound controllers.";
                _physicalStatusText.Text = "No controller selected.";
            }
            else
            {
                var name = string.IsNullOrWhiteSpace(device.Identity?.WindowsName) ? device.LogicalId : device.Identity.WindowsName;
                var guid = device.Identity?.InstanceId ?? "none";
                _deviceDetailsText.Text = $"{name} · {device.Buttons.Count} button(s), {device.Axes.Count} axis binding(s)\nDevice ID: {device.LogicalId}\nCaptured GUID: {guid}";
                if (matched is not null)
                {
                    _physicalStatusText.Text = "Connected: " + matched.Name;
                    _context.WithRefreshing(() => _physicalPicker.SelectedItem = matched);
                }
                else
                {
                    _physicalStatusText.Text = _physicalDevices.Length == 0
                        ? "No connected DirectInput controllers detected."
                        : "Not linked — select a connected controller and click Link.";
                }
            }
            UpdatePhysicalButtons();
            UpdateCaptureButton();
            UpdateInputTestButtons();
        }

        private void UpdatePhysicalButtons()
        {
            var session = _context.Session;
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var physical = _physicalPicker.SelectedItem as DetectedDcsDevice;
            _linkPhysicalButton.IsEnabled = session is not null && device is not null && physical is not null;
            _addControllerButton.IsEnabled = session is { CanAddNativeControllers: true }
                && physical is { Connected: true }
                && physical.ProductGuid != Guid.Empty
                && !session.IsPhysicalPinned(physical.PhysicalGuid);
            _removeControllerButton.IsEnabled = session is not null
                && _context.Backend is ISimControllerRemoval
                && device is not null
                && _devicesList.Items.Count > 1;
        }

        private void AddControllerClicked()
        {
            if (_context.Session is not { CanAddNativeControllers: true } session
                || _physicalPicker.SelectedItem is not DetectedDcsDevice physical)
                return;
            _inputFeedback.Stop();
            _capture.Stop();
            try
            {
                var change = session.PreviewAddNativeController(physical.PhysicalGuid, physical.Name);
                if (new ControllerChangeReviewWindow(this, change).ShowDialog() != true) return;
                session.ApplyControllerChange(change);
                if (!string.IsNullOrWhiteSpace(change.ResultDeviceId))
                {
                    var matchedDrawing = FindMatchingDrawing(physical.Name);
                    if (matchedDrawing is not null)
                        session.ChangeDrawing(change.ResultDeviceId, matchedDrawing.DeviceId);
                }
                RefreshView();
                SelectDeviceById(change.ResultDeviceId);
                _statusText.Text = $"Added controller \"{physical.Name}\". Click Save to keep this change.";
            }
            catch (Exception error) { _statusText.Text = "Unable to add controller: " + error.Message; }
        }

        private void RemoveControllerClicked()
        {
            if (_context.Session is not { } session
                || _devicesList.SelectedItem is not GenericGameDeviceItem item)
                return;
            _inputFeedback.Stop();
            _capture.Stop();
            try
            {
                var change = session.PreviewRemoveController(item.Device.LogicalId);
                if (new ControllerChangeReviewWindow(this, change).ShowDialog() != true) return;
                session.ApplyControllerChange(change);
                RefreshView();
                _statusText.Text = $"Removed controller \"{item.Label}\". Click Save to keep this change.";
            }
            catch (Exception error) { _statusText.Text = "Unable to remove controller: " + error.Message; }
        }

        private void SelectDeviceById(string? logicalId)
        {
            if (string.IsNullOrWhiteSpace(logicalId)) return;
            var match = _devicesList.Items.OfType<GenericGameDeviceItem>()
                .FirstOrDefault(item => string.Equals(item.Device.LogicalId, logicalId, StringComparison.Ordinal));
            if (match is not null) _devicesList.SelectedItem = match;
        }

        private void StartInputTestClicked()
        {
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var physical = ResolvePhysicalDevice(device) ?? _physicalPicker.SelectedItem as DetectedDcsDevice;
            if (physical is null)
            {
                _statusText.Text = "Connect and link a physical controller on the Controllers tab before testing inputs.";
                return;
            }
            _capture.Stop();
            try
            {
                var pin = (device is not null ? _context.Session?.HardwarePin(device.LogicalId) : null)
                    ?? new GameHardwarePin((_drawingPicker.SelectedItem as WorkspaceHardware)?.DeviceId ?? "", physical);
                _inputFeedback.Start(pin, _physicalDevices, device?.LogicalId);
            }
            catch (Exception error) { _statusText.Text = "Unable to start input test: " + error.Message; }
        }

        private void SetTestMode(bool testing)
        {
            _commandsPane.Visibility = testing ? Visibility.Collapsed : Visibility.Visible;
            _eventsPanel.Visibility = testing ? Visibility.Visible : Visibility.Collapsed;
            _testActionBar.Visibility = testing ? Visibility.Visible : Visibility.Collapsed;
            if (!testing) _inputFeedback.Stop();
        }

        private void UpdateInputActivity(string text)
        {
            _drawingView.Activity.Visibility = Visibility.Collapsed;
        }

        private void UpdateInputTestButtons()
        {
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var hasPhysical = ResolvePhysicalDevice(device) is not null || _physicalPicker.SelectedItem is DetectedDcsDevice;
            _startTestButton.IsEnabled = _context.Session is not null && hasPhysical && !_inputFeedback.Running;
            _stopTestButton.IsEnabled = _inputFeedback.Running;
        }

        private DetectedDcsDevice? ResolvePhysicalDevice(LogicalDevice? device)
        {
            if (device is null || _physicalDevices.Length == 0) return null;
            if (_context.Session?.HardwarePin(device.LogicalId) is { } pin)
                return _physicalDevices.FirstOrDefault(d => d.PhysicalGuid == pin.Device.PhysicalGuid);
            var instanceId = device.Identity?.InstanceId?.Trim('{', '}');
            if (!string.IsNullOrWhiteSpace(instanceId) && Guid.TryParse(instanceId, out var parsed))
            {
                var byGuid = _physicalDevices.FirstOrDefault(d => d.PhysicalGuid == parsed);
                if (byGuid is not null) return byGuid;
            }
            var windowsName = device.Identity?.WindowsName;
            return string.IsNullOrWhiteSpace(windowsName)
                ? null
                : _physicalDevices.FirstOrDefault(d => string.Equals(d.Name, windowsName, StringComparison.OrdinalIgnoreCase));
        }

        private void LinkPhysicalClicked()
        {
            if (_context.Session is not { } session || _devicesList.SelectedItem is not GenericGameDeviceItem item
                || _physicalPicker.SelectedItem is not DetectedDcsDevice physical)
                return;
            try
            {
                var drawingId = (_drawingPicker.SelectedItem as WorkspaceHardware)?.DeviceId;
                session.Associate(item.Device.LogicalId, drawingId ?? "", physical.PhysicalGuid);
                if (!string.IsNullOrWhiteSpace(drawingId))
                    ApplyControllerDrawing(session, item.Device.LogicalId, drawingId);
                RefreshPhysicalState();
                RefreshWorkspaceState();
                _statusText.Text = $"Linked \"{physical.Name}\". Click Save to keep this hardware link and drawing.";
            }
            catch (Exception error) { _statusText.Text = "Unable to link controller: " + error.Message; }
        }

        private void CaptureInputClicked()
        {
            if (_capture.Running) { _capture.Stop(); _statusText.Text = "Live capture cancelled."; return; }
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var physical = ResolvePhysicalDevice(device) ?? _physicalPicker.SelectedItem as DetectedDcsDevice;
            if (physical is null)
            {
                _statusText.Text = "Connect and link a physical controller before capturing live input.";
                return;
            }
            _inputFeedback.Stop();
            _capture.Start(physical.PhysicalGuid, physical.Name);
        }

        private void OnInputCaptured(string canonicalKey)
        {
            _context.WithRefreshing(() =>
            {
                if (_inputPicker.ItemsSource is IEnumerable<string> existing && !existing.Contains(canonicalKey, StringComparer.Ordinal))
                    _inputPicker.ItemsSource = existing.Prepend(canonicalKey).ToArray();
                _inputPicker.SelectedItem = canonicalKey;
            });
            _statusText.Text = $"Captured {canonicalKey} — click Assign to bind it.";
        }

        private void UpdateCaptureButton()
        {
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var hasPhysical = ResolvePhysicalDevice(device) is not null || _physicalPicker.SelectedItem is DetectedDcsDevice;
            _captureButton.Content = _capture.Running ? "Stop" : "Capture…";
            _captureButton.IsEnabled = _context.Session is not null && hasPhysical;
        }

        private void ExportPackClicked()
        {
            if (_drawings.Count == 0) { _statusText.Text = "Controller drawings are still loading."; return; }
            var dialog = new OpenFolderDialog { Title = $"Choose output folder for {GameName} reference pack" };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var (exported, skipped) = GenericReferencePackExporter.ExportAll(
                    _context.Services.Store, _context.Backend, GameName, GameBackendId, _drawings, FindMatchingDrawing, dialog.FolderName);
                _statusText.Text = skipped == 0
                    ? $"Exported {exported} {GameName} reference sheet(s) to {dialog.FolderName}."
                    : $"Exported {exported} {GameName} reference sheet(s) to {dialog.FolderName} ({skipped} skipped — no matched drawing).";
            }
            catch (Exception error) { _statusText.Text = "Reference pack export failed: " + error.Message; }
        }

        private void DeployToGameClicked()
        {
            if (_context.Session is not { } session || _context.Backend is not IGenericContainerDeployer deployer) return;
            if (System.Diagnostics.Process.GetProcessesByName(deployer.RunningProcessName).Length > 0)
            {
                ThemeMessageBox.Show(this,
                    $"{GameName} ({deployer.RunningProcessName}.exe) is currently running.\n\nClose {GameName} completely before deploying so cloud storage does not overwrite your changes.",
                    $"Close {GameName} first", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var dialog = new OpenFolderDialog { Title = deployer.DeployDialogTitle };
            if (!string.IsNullOrWhiteSpace(deployer.DefaultDeployFolder) && Directory.Exists(deployer.DefaultDeployFolder))
                dialog.InitialDirectory = deployer.DefaultDeployFolder;
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var plan = deployer.PlanDeployment(session.Snapshot.Profile, dialog.FolderName);
                var backupDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "HEIMDALL", "backups", GameBackendId);
                if (plan.Matched.Count == 0)
                {
                    var missing = string.Join("\n", plan.Unmatched.Select(u => $"• {u.ControllerName}: {u.Reason}"));
                    ThemeMessageBox.Show(this,
                        $"No existing {GameName} custom profile containers matched in:\n{dialog.FolderName}\n\n{missing}",
                        "No matching containers found", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var summary = $"Ready to deploy {plan.Matched.Count} controller(s) into:\n{dialog.FolderName}\n\nMatched containers:\n"
                    + string.Join("\n", plan.Matched.Select(m => $"• {m.ControllerName} → {Path.GetFileName(m.TargetFilePath)} ({m.ExistingFriendlyName})"));
                if (plan.Unmatched.Count > 0)
                {
                    summary += "\n\nSkipped (no existing custom container yet):\n"
                        + string.Join("\n", plan.Unmatched.Select(u => $"• {u.ControllerName}"));
                }
                summary += $"\n\nAn automatic ZIP backup will be saved in:\n{backupDir}\n\nProceed with deployment?";
                if (ThemeMessageBox.Show(this, summary, $"Deploy to {GameName}", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;

                var result = deployer.ExecuteDeployment(plan, backupDir);
                _statusText.Text = $"Deployed {result.WrittenFiles.Count} controller(s) to {GameName}. Backup saved to {Path.GetFileName(result.BackupZipPath)}.";
                ThemeMessageBox.Show(this,
                    $"Deployed {result.WrittenFiles.Count} controller profile(s) cleanly.\n\nBackup archive:\n{result.BackupZipPath}\n\nIf Xbox Cloud Sync prompts when launching {GameName}, choose Local.",
                    "Deployment complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception error) { _statusText.Text = "Deployment failed: " + error.Message; }
        }

        private void RestoreBackupClicked()
        {
            if (_context.Backend is not IGenericContainerDeployer deployer) return;
            if (System.Diagnostics.Process.GetProcessesByName(deployer.RunningProcessName).Length > 0)
            {
                ThemeMessageBox.Show(this,
                    $"{GameName} ({deployer.RunningProcessName}.exe) is currently running. Close {GameName} before restoring a backup.",
                    $"Close {GameName} first", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var backupDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "HEIMDALL", "backups", GameBackendId);
            var zipDialog = new OpenFileDialog
            {
                Title = $"Choose {GameName} backup archive to restore",
                Filter = "HEIMDALL backup archives (*.zip)|*.zip|All files (*.*)|*.*"
            };
            if (Directory.Exists(backupDir)) zipDialog.InitialDirectory = backupDir;
            if (zipDialog.ShowDialog(this) != true) return;

            var folderDialog = new OpenFolderDialog { Title = $"Choose {GameName} wgs or remote folder to restore into" };
            if (!string.IsNullOrWhiteSpace(deployer.DefaultDeployFolder) && Directory.Exists(deployer.DefaultDeployFolder))
                folderDialog.InitialDirectory = deployer.DefaultDeployFolder;
            if (folderDialog.ShowDialog(this) != true) return;

            if (ThemeMessageBox.Show(this,
                $"Restore backup:\n{zipDialog.FileName}\n\nInto:\n{folderDialog.FolderName}\n\nThis will overwrite the matching container files with their backed-up versions. Continue?",
                "Confirm backup restore", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
            try
            {
                deployer.RestoreBackup(zipDialog.FileName, folderDialog.FolderName);
                _statusText.Text = $"Restored {GameName} backup from {Path.GetFileName(zipDialog.FileName)}.";
            }
            catch (Exception error) { _statusText.Text = "Restore failed: " + error.Message; }
        }

        private void PopulateInputChoices(WorkspaceHardware? hardware)
        {
            var inputs = new List<string>();
            if (hardware is not null)
                inputs.AddRange(hardware.Diagram.Controls.Select(c => c.InputKey).Where(k => !string.IsNullOrWhiteSpace(k)));
            for (var i = 1; i <= 64; i++) inputs.Add("JOY_BTN" + i);
            inputs.AddRange(["JOY_BTN_POV1_U", "JOY_BTN_POV1_R", "JOY_BTN_POV1_D", "JOY_BTN_POV1_L", "JOY_X", "JOY_Y", "JOY_Z", "JOY_RX", "JOY_RY", "JOY_RZ", "JOY_SLIDER1", "JOY_SLIDER2"]);
            var distinctInputs = inputs.Distinct(StringComparer.Ordinal).ToArray();
            var modifiers = new List<string> { "No chord" };
            for (var i = 1; i <= 32; i++) modifiers.Add("JOY_BTN" + i);
            _context.WithRefreshing(() =>
            {
                var currentInput = _inputPicker.SelectedItem as string;
                _inputPicker.ItemsSource = distinctInputs;
                _inputPicker.SelectedItem = currentInput is not null && distinctInputs.Contains(currentInput) ? currentInput : distinctInputs.FirstOrDefault();
                var currentMod = _modifierPicker.SelectedItem as string;
                _modifierPicker.ItemsSource = modifiers;
                _modifierPicker.SelectedItem = currentMod is not null && modifiers.Contains(currentMod) ? currentMod : "No chord";
            });
        }

        private void SyncEditorSelection()
        {
            if (_context.Backend is not IGenericBindingEditor) return;
            var row = _bindingsGrid.SelectedItem as GenericGameBindingRow;
            var hasSession = _context.Session is not null && row is not null;
            _assignButton.IsEnabled = hasSession;
            _clearBindingButton.IsEnabled = hasSession && row!.IsAssigned;
            if (row is null)
            {
                _editorSelectedLabel.Text = "Select a command above to assign or clear its binding.";
                return;
            }
            _editorSelectedLabel.Text = $"Selected: {row.Command} ({row.Context})" + (row.IsAssigned ? $" — {row.Input}" : " — Unassigned");
            _context.WithRefreshing(() =>
            {
                if (!string.IsNullOrWhiteSpace(row.Slot)) _slotPicker.SelectedItem = row.Slot;
                if (!string.IsNullOrWhiteSpace(row.PrimaryKey)) _inputPicker.SelectedItem = row.PrimaryKey;
                _modifierPicker.SelectedItem = string.IsNullOrWhiteSpace(row.ModifierKey) ? "No chord" : row.ModifierKey;
                _modePicker.SelectedItem = row.Mode == "Hold" ? "Hold" : "Press";
            });
        }

        private void AssignBindingClicked()
        {
            if (_context.Session is not { } session || _context.Backend is not IGenericBindingEditor editor
                || _bindingsGrid.SelectedItem is not GenericGameBindingRow row
                || _inputPicker.SelectedItem is not string primaryKey)
                return;
            try
            {
                var slot = _slotPicker.SelectedItem as string ?? editor.AvailableSlots[0];
                var modifier = _modifierPicker.SelectedItem as string;
                var keys = !string.IsNullOrWhiteSpace(modifier) && modifier != "No chord"
                    ? new[] { modifier, primaryKey }
                    : new[] { primaryKey };
                var mode = string.Equals(_modePicker.SelectedItem as string, "Hold", StringComparison.Ordinal)
                    ? Heimdall.Domain.MultiSim.BindingMode.Hold : Heimdall.Domain.MultiSim.BindingMode.Press;
                var deviceId = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device.LogicalId;
                session.ApplyNativeEdit(editor.CreateRebindEdit(row.CommandId, slot, keys, mode, deviceId));
                RefreshView();
                SelectCommandRow(row.CommandId);
                _statusText.Text = $"Assigned {row.Command} ({slot}) → {string.Join(" + ", keys)}. Click Save to persist.";
            }
            catch (Exception error) { _statusText.Text = "Unable to assign binding: " + error.Message; }
        }

        private void ClearBindingClicked()
        {
            if (_context.Session is not { } session || _context.Backend is not IGenericBindingEditor editor
                || _bindingsGrid.SelectedItem is not GenericGameBindingRow row)
                return;
            try
            {
                var slot = string.IsNullOrWhiteSpace(row.Slot) ? _slotPicker.SelectedItem as string ?? editor.AvailableSlots[0] : row.Slot;
                var deviceId = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device.LogicalId;
                session.ApplyNativeEdit(editor.CreateClearEdit(row.CommandId, slot, deviceId));
                RefreshView();
                SelectCommandRow(row.CommandId);
                _statusText.Text = $"Cleared {row.Command} ({slot}). Click Save to persist.";
            }
            catch (Exception error) { _statusText.Text = "Unable to clear binding: " + error.Message; }
        }

        private void SelectCommandRow(string commandId)
        {
            if (_bindingsGrid.ItemsSource is IEnumerable<GenericGameBindingRow> rows)
            {
                var match = rows.FirstOrDefault(r => string.Equals(r.CommandId, commandId, StringComparison.Ordinal));
                if (match is not null)
                {
                    _bindingsGrid.SelectedItem = match;
                    _bindingsGrid.ScrollIntoView(match);
                }
            }
        }

        private void RenameClicked()
        {
            if (_context.Session is not { } session) return;
            var dialog = new GameConfigurationNameWindow(this, "Rename", session.Name);
            if (dialog.ShowDialog() != true) return;
            try
            {
                GameStoreProfileCatalog.RequireUniqueName(_context.Services.Store, GameBackendId, dialog.ConfigurationName, $"A {GameName} configuration with that name already exists.", session.Id);
                session.Rename(dialog.ConfigurationName);
                RefreshView();
                _statusText.Text = $"Renamed configuration to \"{dialog.ConfigurationName}\". Click Save to persist.";
            }
            catch (Exception error) { _statusText.Text = "Unable to rename configuration: " + error.Message; }
        }

        private void DuplicateClicked()
        {
            if (_context.Session is not { } session) return;
            var dialog = new GameConfigurationNameWindow(this, "Duplicate", session.Name + " copy");
            if (dialog.ShowDialog() != true) return;
            try
            {
                GameStoreProfileCatalog.RequireUniqueName(_context.Services.Store, GameBackendId, dialog.ConfigurationName, $"A {GameName} configuration with that name already exists.");
                var clone = session.Snapshot with { Id = Guid.NewGuid(), Name = dialog.ConfigurationName };
                var revision = _context.Services.Store.Save(clone, null);
                InstallSession(clone, revision);
                RememberSavedWorkspace(clone);
                _statusText.Text = $"Duplicated configuration as \"{clone.Name}\".";
            }
            catch (Exception error) { _statusText.Text = "Unable to duplicate configuration: " + error.Message; }
        }

        private void ApplyStyle(FrameworkElement element, string resourceKey)
        {
            if (TryFindResource(resourceKey) is Style style)
                element.Style = style;
        }

        private void DeleteClicked()
        {
            var name = _context.Session?.Name ?? "";
            try
            {
                if (GameProfileOperationsUiBase.DeleteSavedProfile(_context, this, GameBackendId, GameName, () => { }, () =>
                {
                    ReloadProfiles(null);
                    RefreshView();
                }))
                    _statusText.Text = $"Deleted configuration \"{name}\".";
            }
            catch (Exception error) { _statusText.Text = "Unable to delete configuration: " + error.Message; }
        }

        private void RefreshBindings()
        {
            if (_context.Session is null)
            {
                _bindingsGrid.ItemsSource = Array.Empty<GenericGameBindingRow>();
                _bindingsCountText.Text = "";
                return;
            }
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var catalog = _context.Backend.GetCatalog(_context.Session.Snapshot.Profile).Commands;
            var allRows = GenericGameCommandFilter.BuildRows(device, catalog);
            var filtered = GenericGameCommandFilter.Apply(
                allRows,
                _contextFilter.SelectedItem as string,
                _typeFilter.SelectedItem as string,
                _statusFilter.SelectedItem as string,
                _searchBox.Text);
            var assignedCount = allRows.Count(r => r.IsAssigned);
            _bindingsGrid.ItemsSource = filtered;
            _bindingsCountText.Text = $"({filtered.Count} of {allRows.Count} commands · {assignedCount} assigned)";
            SyncEditorSelection();
        }

        private void RenderSelectedDiagram()
        {
            _exportPngButton.IsEnabled = false;
            if (_context.Session is null || _devicesList.SelectedItem is not GenericGameDeviceItem item || _drawingPicker.SelectedItem is not WorkspaceHardware hardware)
            {
                _drawingView.Surface.Children.Clear();
                _diagramPresenter.Regions.Clear();
                _drawingView.Hint.Visibility = Visibility.Visible;
                _drawingView.Feedback.Text = "";
                return;
            }
            try
            {
                var commands = _context.Backend.GetCatalog(_context.Session.Snapshot.Profile).Commands.ToDictionary(c => c.Id, StringComparer.Ordinal);
                var selectedContext = _contextFilter.SelectedItem as string ?? "All";
                var title = string.IsNullOrWhiteSpace(item.Device.Identity?.WindowsName) ? hardware.Label : item.Device.Identity.WindowsName;
                var composite = GameDrawingProjection.CreateComposite(
                    title,
                    $"{GameName} · {selectedContext}",
                    hardware.Diagram,
                    control => LabelsForControl(item.Device, commands, control.InputKey, selectedContext));
                var interactions = BuildDiagramInteractions(item.Device, commands);
                _diagramPresenter.Show(hardware.Diagram, composite, interactions);
                HighlightSelectedCallout();
                _diagramViewport.Fit();
                _exportPngButton.IsEnabled = true;
                _drawingView.Hint.Visibility = Visibility.Collapsed;
            }
            catch (Exception error)
            {
                _drawingView.Surface.Children.Clear();
                _diagramPresenter.Regions.Clear();
                _drawingView.Hint.Text = "Diagram preview unavailable: " + error.Message;
                _drawingView.Hint.Visibility = Visibility.Visible;
            }
        }

        private HardwareDiagramInteractions BuildDiagramInteractions(LogicalDevice device, Dictionary<string, SimCommand> commands)
        {
            var canEdit = _context.Backend is IGenericBindingEditor;
            var canTune = _context.Backend is IGenericAxisTuningEditor;
            return new HardwareDiagramInteractions(
                Select: OnCalloutSelected,
                Drop: canEdit ? OnCommandDroppedOnCallout : null,
                CanClear: canEdit ? control => BoundCommandsForControl(device, commands, control.InputKey).Count > 0 : null,
                Clear: canEdit ? control => ClearControlBinding(device, commands, control) : null,
                CanTune: canTune ? control => control.IsAxis : null,
                Tune: canTune ? control => AxisCurvesClicked(GenericAxisKeyMapper.ToCurveAxisName(control.InputKey)) : null,
                DragFormat: GenericCommandDragFormat,
                Inspect: control => { _searchBox.Text = control.InputKey; _drawingView.Feedback.Text = $"Filtered bindings for {control.Label} ({control.InputKey})."; },
                ClearChoices: canEdit ? control => BuildClearChoices(device, commands, control) : null);
        }

        private void OnCalloutSelected(HardwareGraphicControl control)
        {
            _selectedCalloutKey = control.InputKey;
            HighlightSelectedCallout();
            _context.WithRefreshing(() =>
            {
                if (_inputPicker.ItemsSource is IEnumerable<string> existing && !existing.Contains(control.InputKey, StringComparer.Ordinal))
                    _inputPicker.ItemsSource = existing.Prepend(control.InputKey).ToArray();
                _inputPicker.SelectedItem = control.InputKey;
            });
            if (_bindingsGrid.ItemsSource is IEnumerable<GenericGameBindingRow> rows)
            {
                var match = rows.FirstOrDefault(r => string.Equals(r.PrimaryKey, control.InputKey, StringComparison.Ordinal));
                if (match is not null)
                {
                    _bindingsGrid.SelectedItem = match;
                    _bindingsGrid.ScrollIntoView(match);
                }
            }
            _drawingView.Feedback.Text = $"Selected {control.Label} ({control.InputKey}) — drag a command here, click Assign, or right-click to clear/tune.";
        }

        private void HighlightSelectedCallout()
        {
            foreach (var (control, outline) in _diagramPresenter.Regions)
                outline.BorderBrush = string.Equals(control.InputKey, _selectedCalloutKey, StringComparison.Ordinal)
                    ? Brushes.DeepSkyBlue : Brushes.Transparent;
        }

        private void BindingsGridMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragStart is not { } start
                || _context.Backend is not IGenericBindingEditor
                || _bindingsGrid.SelectedItem is not GenericGameBindingRow row)
                return;
            var current = e.GetPosition(_bindingsGrid);
            if (Math.Abs(current.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(current.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            _dragStart = null;
            _drawingView.Feedback.Text = $"Drop \"{row.Command}\" onto any callout box on the diagram.";
            DragDrop.DoDragDrop(_bindingsGrid, new DataObject(GenericCommandDragFormat, row.CommandId), DragDropEffects.Copy);
        }

        private void OnCommandDroppedOnCallout(HardwareGraphicControl control, string commandId)
        {
            if (_context.Session is not { } session || _context.Backend is not IGenericBindingEditor editor) return;
            try
            {
                var slot = _slotPicker.SelectedItem as string ?? editor.AvailableSlots[0];
                var mode = string.Equals(_modePicker.SelectedItem as string, "Hold", StringComparison.Ordinal)
                    ? Heimdall.Domain.MultiSim.BindingMode.Hold : Heimdall.Domain.MultiSim.BindingMode.Press;
                var deviceId = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device.LogicalId;
                session.ApplyNativeEdit(editor.CreateRebindEdit(commandId, slot, [control.InputKey], mode, deviceId));
                _selectedCalloutKey = control.InputKey;
                RefreshView();
                SelectCommandRow(commandId);
                _statusText.Text = $"Bound command to {control.Label} ({control.InputKey}) in {slot} slot. Click Save to persist.";
            }
            catch (Exception error) { _statusText.Text = "Unable to drop binding: " + error.Message; }
        }

        private static List<(string CommandId, string Label, string Slot)> BoundCommandsForControl(
            LogicalDevice device, Dictionary<string, SimCommand> commands, string inputKey)
        {
            var list = new List<(string, string, string)>();
            foreach (var button in device.Buttons.Where(b => string.Equals(b.SourceButton, inputKey, StringComparison.Ordinal)))
                list.Add((button.CommandId, commands.GetValueOrDefault(button.CommandId)?.DisplayName ?? button.CommandId, ReadSlot(button.SimSpecific)));
            foreach (var axis in device.Axes.Where(a => string.Equals(a.SourceAxis, inputKey, StringComparison.Ordinal)))
                list.Add((axis.CommandId, commands.GetValueOrDefault(axis.CommandId)?.DisplayName ?? axis.CommandId, ReadSlot(axis.SimSpecific)));
            return list;
        }

        private HardwareDiagramClearChoice[] BuildClearChoices(
            LogicalDevice device, Dictionary<string, SimCommand> commands, HardwareGraphicControl control) =>
            BoundCommandsForControl(device, commands, control.InputKey)
                .Select(b => new HardwareDiagramClearChoice($"{b.Label} ({b.Slot})", () => ClearSpecificBinding(b.CommandId, b.Label, b.Slot)))
                .ToArray();

        private void ClearControlBinding(LogicalDevice device, Dictionary<string, SimCommand> commands, HardwareGraphicControl control)
        {
            var bound = BoundCommandsForControl(device, commands, control.InputKey);
            if (bound.Count > 0)
                ClearSpecificBinding(bound[0].CommandId, bound[0].Label, bound[0].Slot);
        }

        private void ClearSpecificBinding(string commandId, string label, string slot)
        {
            if (_context.Session is not { } session || _context.Backend is not IGenericBindingEditor editor) return;
            try
            {
                var deviceId = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device.LogicalId;
                session.ApplyNativeEdit(editor.CreateClearEdit(commandId, slot, deviceId));
                RefreshView();
                SelectCommandRow(commandId);
                _statusText.Text = $"Cleared {label} ({slot}). Click Save to persist.";
            }
            catch (Exception error) { _statusText.Text = "Unable to clear binding: " + error.Message; }
        }

        private static string ReadSlot(Dictionary<string, object>? extensions)
        {
            if (extensions is null) return "Primary";
            foreach (var (key, value) in extensions)
                if ((key == "slot" || key.EndsWith(".slot", StringComparison.Ordinal)) && value is not null)
                    return value.ToString() ?? "Primary";
            return "Primary";
        }

        private static IEnumerable<string> LabelsForControl(
            LogicalDevice device,
            Dictionary<string, SimCommand> commands,
            string inputKey,
            string selectedContext)
        {
            foreach (var button in device.Buttons)
            {
                if (!string.Equals(button.SourceButton, inputKey, StringComparison.Ordinal)) continue;
                var command = commands.GetValueOrDefault(button.CommandId);
                if (selectedContext != "All" && command?.Category != selectedContext) continue;
                var label = command?.DisplayName ?? button.CommandId;
                yield return button.Modifiers.Count > 0 ? label + " [Chord]" : label;
            }
            foreach (var axis in device.Axes)
            {
                if (!string.Equals(axis.SourceAxis, inputKey, StringComparison.Ordinal)) continue;
                var command = commands.GetValueOrDefault(axis.CommandId);
                if (selectedContext != "All" && command?.Category != selectedContext) continue;
                yield return command?.DisplayName ?? axis.CommandId;
            }
        }

        private bool ConfirmLeave()
        {
            _inputFeedback.Stop();
            _capture.Stop();
            return ConfirmWorkspaceLeaveAsync(() =>
                ThemeMessageBox.Show(this, $"Save changes to this {GameName} profile?", "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
                {
                    MessageBoxResult.Yes => GameWorkspaceLeaveDecision.Save,
                    MessageBoxResult.No => GameWorkspaceLeaveDecision.Discard,
                    _ => GameWorkspaceLeaveDecision.Cancel
                }).GetAwaiter().GetResult();
        }

        private static string ReadSharedText(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        #endregion END private helpers
    }
}
