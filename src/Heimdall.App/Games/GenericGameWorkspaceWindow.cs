using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
        private readonly Button _saveButton = new() { Content = "Save", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _discardButton = new() { Content = "Discard", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _exportButton = new() { Content = "Export…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _exportPngButton = new() { Content = "Export PNG…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0), IsEnabled = false };
        private readonly Button _deleteButton = new() { Content = "Delete…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 12, 0), IsEnabled = false, ToolTip = "Delete this saved HEIMDALL configuration. Exported simulator files remain in place." };
        private readonly TextBlock _profileBadge = new() { VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _pendingText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _statusText = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        private readonly ListBox _devicesList = new() { DisplayMemberPath = "Label" };
        private readonly ComboBox _drawingPicker = new() { DisplayMemberPath = "Label", Margin = new Thickness(0, 4, 0, 0) };
        private readonly ComboBox _contextFilter = new() { Width = 150, Margin = new Thickness(0, 0, 6, 0) };
        private readonly ComboBox _typeFilter = new() { Width = 110, Margin = new Thickness(0, 0, 6, 0), ItemsSource = new[] { "All types", "Buttons", "Axes", "Chords" }, SelectedIndex = 0 };
        private readonly TextBox _searchBox = new() { MinWidth = 140, Margin = new Thickness(0, 0, 6, 0), ToolTip = "Filter commands by name, bound input, or context." };
        private readonly Button _clearFiltersButton = new() { Content = "Clear", Padding = new Thickness(10, 2, 10, 2) };
        private readonly TextBlock _bindingsCountText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        private readonly DataGrid _bindingsGrid = BuildBindingsGrid();
        private readonly Image _diagramImage = new() { Stretch = Stretch.Uniform };
        private readonly TextBlock _diagramHint = new() { Text = "Select a controller and drawing to preview bindings.", VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16) };
        private IReadOnlyList<WorkspaceHardware> _drawings = [];
        private byte[]? _lastRenderedPng;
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
            _operations = new(_context, () => { if (_context.Session is { } s) RememberSavedWorkspace(s.Snapshot); RefreshView(); }, RefreshView);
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
            BindWorkspaceContext(_context, RefreshView);
            ConfigureWorkspaceCommands(_saveButton, _discardButton, _pendingText);
            RegisterWorkspaceCleanup(Dispose);
            WireControls();
            ReloadProfiles(initial);
            if (initial is { } id && _context.Services.Store.List().Any(x => x.Id == id && x.BackendId == GameBackendId))
                LoadProfile(id);
            Loaded += async (_, _) =>
            {
                try
                {
                    _drawings = await GameWorkspaceServices.HardwareAsync();
                    _context.WithRefreshing(() => _drawingPicker.ItemsSource = _drawings);
                    AutoSelectDrawing();
                    RenderSelectedDiagram();
                }
                catch (Exception error) { _statusText.Text = "Unable to load bundled controller drawings: " + error.Message; }
            };
            RefreshView();
        }

        /// <inheritdoc/>
        public override SimulatorDescriptor Simulator => _module.Descriptor;

        /// <summary>Releases workspace context and managed event subscriptions.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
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
            grid.Columns.Add(new DataGridTextColumn { Header = "Context", Binding = new Binding("Context"), Width = new DataGridLength(130) });
            grid.Columns.Add(new DataGridTextColumn { Header = "Command", Binding = new Binding("Command"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
            grid.Columns.Add(new DataGridTextColumn { Header = "Bound Input", Binding = new Binding("Input"), Width = new DataGridLength(160) });
            grid.Columns.Add(new DataGridTextColumn { Header = "Mode", Binding = new Binding("Mode"), Width = new DataGridLength(72) });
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
            toolbar.Children.Add(_saveButton);
            toolbar.Children.Add(_discardButton);
            toolbar.Children.Add(_exportButton);
            toolbar.Children.Add(_exportPngButton);
            toolbar.Children.Add(_deleteButton);
            toolbar.Children.Add(_profileBadge);
            toolbar.Children.Add(_pendingText);
            header.Children.Add(toolbar);
            header.Children.Add(_statusText);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });

            var leftPanel = new DockPanel();
            var drawingPanel = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            drawingPanel.Children.Add(new TextBlock { Text = "Controller drawing", FontWeight = FontWeights.SemiBold });
            drawingPanel.Children.Add(_drawingPicker);
            DockPanel.SetDock(drawingPanel, Dock.Bottom);
            var devicesHeader = new TextBlock { Text = "Controllers", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(devicesHeader, Dock.Top);
            leftPanel.Children.Add(devicesHeader);
            leftPanel.Children.Add(drawingPanel);
            leftPanel.Children.Add(_devicesList);
            Grid.SetColumn(leftPanel, 0);
            grid.Children.Add(leftPanel);

            var middlePanel = new DockPanel();
            var filterRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var filterLabel = new TextBlock { Text = "Filter:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            DockPanel.SetDock(filterLabel, Dock.Left);
            DockPanel.SetDock(_contextFilter, Dock.Left);
            DockPanel.SetDock(_typeFilter, Dock.Left);
            DockPanel.SetDock(_clearFiltersButton, Dock.Right);
            filterRow.Children.Add(filterLabel);
            filterRow.Children.Add(_contextFilter);
            filterRow.Children.Add(_typeFilter);
            filterRow.Children.Add(_clearFiltersButton);
            filterRow.Children.Add(_searchBox);
            var bindingsHeaderRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            bindingsHeaderRow.Children.Add(new TextBlock { Text = "Bindings", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            bindingsHeaderRow.Children.Add(_bindingsCountText);
            DockPanel.SetDock(bindingsHeaderRow, Dock.Top);
            DockPanel.SetDock(filterRow, Dock.Top);
            middlePanel.Children.Add(bindingsHeaderRow);
            middlePanel.Children.Add(filterRow);
            middlePanel.Children.Add(_bindingsGrid);
            Grid.SetColumn(middlePanel, 2);
            grid.Children.Add(middlePanel);

            var rightPanel = new DockPanel();
            var diagramHeader = new TextBlock { Text = "Controller diagram preview", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(diagramHeader, Dock.Top);
            var diagramHost = new Grid();
            diagramHost.Children.Add(new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _diagramImage
            });
            diagramHost.Children.Add(_diagramHint);
            rightPanel.Children.Add(diagramHeader);
            rightPanel.Children.Add(diagramHost);
            Grid.SetColumn(rightPanel, 4);
            grid.Children.Add(rightPanel);

            root.Children.Add(grid);
            return root;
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
            _devicesList.SelectionChanged += (_, _) => { if (!_context.Refreshing) { AutoSelectDrawing(); RefreshBindings(); RenderSelectedDiagram(); } };
            _drawingPicker.SelectionChanged += (_, _) => { if (!_context.Refreshing) RenderSelectedDiagram(); };
            _contextFilter.SelectionChanged += (_, _) => { if (!_context.Refreshing) { RefreshBindings(); RenderSelectedDiagram(); } };
            _typeFilter.SelectionChanged += (_, _) => { if (!_context.Refreshing) RefreshBindings(); };
            _clearFiltersButton.Click += (_, _) => ClearFiltersClicked();
            _importButton.Click += (_, _) => ImportClicked();
            _exportButton.Click += (_, _) => ExportClicked();
            _exportPngButton.Click += (_, _) => ExportPngClicked();
            _deleteButton.Click += (_, _) => DeleteClicked();
            _searchBox.TextChanged += (_, _) => RefreshBindings();
        }

        private void ImportClicked()
        {
            var dialog = new OpenFileDialog { Title = _module.ImportDialogTitle, Filter = _module.ImportFileFilter };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                var fileName = Path.GetFileName(dialog.FileName);
                var profile = _context.Backend.Import(_module.DefaultContextId, new Dictionary<string, string> { [fileName] = File.ReadAllText(dialog.FileName) });
                var name = GameStoreProfileCatalog.UniqueImportName(_context.Services.Store, profile.Name, GameBackendId);
                var workspace = new GameWorkspace(1, Guid.NewGuid(), name, profile, new());
                InstallSession(workspace, null);
                _statusText.Text = $"Imported \"{workspace.Name}\" ({profile.Devices.Sum(d => d.Buttons.Count + d.Axes.Count)} bindings). Click Save to store it.";
            }
            catch (Exception error) { _statusText.Text = "Import failed: " + error.Message; }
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
            if (_lastRenderedPng is null) return;
            var device = (_devicesList.SelectedItem as GenericGameDeviceItem)?.Device;
            var defaultName = (device?.Identity?.WindowsName ?? GameName).Replace(' ', '-') + ".png";
            var dialog = new SaveFileDialog { Title = "Save controller reference PNG", Filter = "PNG image (*.png)|*.png", FileName = defaultName };
            if (dialog.ShowDialog(this) != true) return;
            try
            {
                File.WriteAllBytes(dialog.FileName, _lastRenderedPng);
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
                [], () => _context.Services.CurrentDevices);
            _context.Revision = revision;
            ReloadProfiles(workspace.Id);
            RefreshView();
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
            _deleteButton.IsEnabled = _context.Session is not null && _context.Revision is not null;
            AutoSelectDrawing();
            RefreshBindings();
            RenderSelectedDiagram();
        }

        private void AutoSelectDrawing()
        {
            if (_drawings.Count == 0 || _devicesList.SelectedItem is not GenericGameDeviceItem item) return;
            if (_drawingPicker.SelectedItem is WorkspaceHardware) return;
            var deviceName = item.Device.Identity?.WindowsName ?? "";
            var matched = FindMatchingDrawing(deviceName);
            if (matched is not null) _context.WithRefreshing(() => _drawingPicker.SelectedItem = matched);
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
                _searchBox.Text = "";
            });
            RefreshBindings();
            RenderSelectedDiagram();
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
            if (_context.Session is null || _devicesList.SelectedItem is not GenericGameDeviceItem item)
            {
                _bindingsGrid.ItemsSource = Array.Empty<GenericGameBindingRow>();
                _bindingsCountText.Text = "";
                return;
            }
            var commands = _context.Backend.GetCatalog(_context.Session.Snapshot.Profile).Commands.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var selectedContext = _contextFilter.SelectedItem as string ?? "All";
            var selectedType = _typeFilter.SelectedItem as string ?? "All types";
            var query = _searchBox.Text.Trim();
            var rows = new List<GenericGameBindingRow>();
            foreach (var button in item.Device.Buttons)
            {
                var command = commands.GetValueOrDefault(button.CommandId);
                var context = command?.Category ?? "";
                var name = command?.DisplayName ?? button.CommandId;
                var input = button.Modifiers.Count > 0
                    ? string.Join(" + ", button.Modifiers.Select(m => m.Value).Append(button.SourceButton))
                    : button.SourceButton;
                rows.Add(new(context, name, input, button.Modifiers.Count > 0 ? "Chord" : button.Mode.ToString()));
            }
            foreach (var axis in item.Device.Axes)
            {
                var command = commands.GetValueOrDefault(axis.CommandId);
                rows.Add(new(command?.Category ?? "", command?.DisplayName ?? axis.CommandId, axis.SourceAxis, "Axis"));
            }
            var filtered = rows
                .Where(row => (selectedContext == "All" || row.Context == selectedContext)
                    && MatchesTypeFilter(row, selectedType)
                    && (query.Length == 0 || row.Command.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || row.Input.Contains(query, StringComparison.OrdinalIgnoreCase)
                        || row.Context.Contains(query, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(row => row.Context, StringComparer.Ordinal)
                .ThenBy(row => row.Command, StringComparer.Ordinal)
                .ToArray();
            _bindingsGrid.ItemsSource = filtered;
            _bindingsCountText.Text = $"({filtered.Length} of {rows.Count})";
        }

        private static bool MatchesTypeFilter(GenericGameBindingRow row, string selectedType) => selectedType switch
        {
            "Buttons" => row.Mode is "Press" or "Hold",
            "Axes" => row.Mode == "Axis",
            "Chords" => row.Mode == "Chord",
            _ => true
        };

        private void RenderSelectedDiagram()
        {
            _lastRenderedPng = null;
            _exportPngButton.IsEnabled = false;
            if (_context.Session is null || _devicesList.SelectedItem is not GenericGameDeviceItem item || _drawingPicker.SelectedItem is not WorkspaceHardware hardware)
            {
                _diagramImage.Source = null;
                _diagramHint.Visibility = Visibility.Visible;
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
                var png = CompositeKneeboardRenderer.Render(hardware.Diagram, composite, $"{GameName} — {_context.Session.Name}");
                _lastRenderedPng = png;
                _exportPngButton.IsEnabled = true;
                var bitmap = new BitmapImage();
                using var stream = new MemoryStream(png);
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                _diagramImage.Source = bitmap;
                _diagramHint.Visibility = Visibility.Collapsed;
            }
            catch (Exception error)
            {
                _diagramImage.Source = null;
                _diagramHint.Text = "Diagram preview unavailable: " + error.Message;
                _diagramHint.Visibility = Visibility.Visible;
            }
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

        private bool ConfirmLeave() =>
            ConfirmWorkspaceLeaveAsync(() =>
                ThemeMessageBox.Show(this, $"Save changes to this {GameName} profile?", "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
                {
                    MessageBoxResult.Yes => GameWorkspaceLeaveDecision.Save,
                    MessageBoxResult.No => GameWorkspaceLeaveDecision.Discard,
                    _ => GameWorkspaceLeaveDecision.Cancel
                }).GetAwaiter().GetResult();
        #endregion END private helpers
    }
}
