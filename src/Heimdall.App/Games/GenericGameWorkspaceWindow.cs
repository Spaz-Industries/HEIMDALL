using System.IO;
using System.Windows;
using System.Windows.Controls;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;
using Microsoft.Win32;

namespace Heimdall.App.Games
{
    /// <summary>Generic WPF workspace host for any <see cref="IGameSimulatorModule"/>, requiring zero per-simulator XAML windows.</summary>
    public sealed class GenericGameWorkspaceWindow : GameWorkspaceWindow, IDisposable
    {
        private readonly IGameSimulatorModule _module;
        private readonly GenericGameWorkspaceContext _context;
        private readonly GenericGameProfileOperations _operations;
        private readonly ComboBox _gamePicker = new() { Width = 180, Margin = new Thickness(0, 0, 8, 0) };
        private readonly ComboBox _profilePicker = new() { Width = 240, DisplayMemberPath = "Name", Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _importButton = new() { Content = "Import…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _saveButton = new() { Content = "Save", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _discardButton = new() { Content = "Discard", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 6, 0) };
        private readonly Button _exportButton = new() { Content = "Export…", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _pendingText = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        private readonly TextBlock _statusText = new() { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        private readonly ListBox _devicesList = new() { DisplayMemberPath = "LogicalId" };
        private readonly TextBox _searchBox = new() { Margin = new Thickness(0, 0, 0, 8) };
        private readonly ListBox _commandsList = new() { DisplayMemberPath = "DisplayName" };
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
            Width = 1200;
            Height = 780;
            MinWidth = 960;
            MinHeight = 600;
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

        private DockPanel BuildLayout()
        {
            var root = new DockPanel { Margin = new Thickness(12) };
            var toolbar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            toolbar.Children.Add(_gamePicker);
            toolbar.Children.Add(_profilePicker);
            toolbar.Children.Add(_importButton);
            toolbar.Children.Add(_saveButton);
            toolbar.Children.Add(_discardButton);
            toolbar.Children.Add(_exportButton);
            toolbar.Children.Add(_pendingText);
            toolbar.Children.Add(_statusText);
            DockPanel.SetDock(toolbar, Dock.Top);
            root.Children.Add(toolbar);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(280) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var devicesPanel = new DockPanel();
            var devicesHeader = new TextBlock { Text = "Controllers", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(devicesHeader, Dock.Top);
            devicesPanel.Children.Add(devicesHeader);
            devicesPanel.Children.Add(_devicesList);
            Grid.SetColumn(devicesPanel, 0);
            grid.Children.Add(devicesPanel);

            var commandsPanel = new DockPanel();
            var commandsHeader = new TextBlock { Text = "Commands", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(commandsHeader, Dock.Top);
            DockPanel.SetDock(_searchBox, Dock.Top);
            commandsPanel.Children.Add(commandsHeader);
            commandsPanel.Children.Add(_searchBox);
            commandsPanel.Children.Add(_commandsList);
            Grid.SetColumn(commandsPanel, 2);
            grid.Children.Add(commandsPanel);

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
            _importButton.Click += (_, _) => ImportClicked();
            _exportButton.Click += (_, _) => ExportClicked();
            _searchBox.TextChanged += (_, _) => RefreshCommands();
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
                _statusText.Text = "Imported " + fileName + ". Review and save this profile.";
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
            _devicesList.ItemsSource = _context.Session?.Snapshot.Profile.Devices ?? [];
            _exportButton.IsEnabled = _context.Session is not null && _context.Revision is not null && !HasWorkspaceChanges;
            RefreshCommands();
        }

        private void RefreshCommands()
        {
            if (_context.Session is null) { _commandsList.ItemsSource = Array.Empty<SimCommand>(); return; }
            var query = _searchBox.Text.Trim();
            var commands = _context.Backend.GetCatalog(_context.Session.Snapshot.Profile).Commands;
            _commandsList.ItemsSource = query.Length == 0
                ? commands
                : commands.Where(command => command.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        private bool ConfirmLeave()
        {
            if (!HasWorkspaceChanges) return true;
            var result = MessageBox.Show(this, "Save pending changes before leaving?", GameName, MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (result == MessageBoxResult.Cancel) return false;
            if (result == MessageBoxResult.Yes)
            {
                _operations.SaveAsync(CancellationToken.None).GetAwaiter().GetResult();
                return !HasWorkspaceChanges;
            }
            _operations.DiscardAsync(CancellationToken.None).GetAwaiter().GetResult();
            return true;
        }
        #endregion END private helpers
    }
}
