using Heimdall.Application.Games;
using Heimdall.Application;
using Heimdall.Application.Interfaces;
using Heimdall.Dcs;
using Heimdall.App;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace Heimdall.App.Features.Devices
{
    /// <summary>Manages physical device profiles and their saved hardware drawings.</summary>
    public partial class DcsDevicesView : UserControl
    {
        private IDcsModuleWorkspaceContext? _context;
        private bool _showingSavedLink;
        private bool _refreshingDeviceList;
        private bool _refreshingDeviceDetails;
        private bool _refreshingDrawingPicker;
        private readonly HashSet<TextBox> _editedPageFields = [];
        private AssignmentLayer _layer = AssignmentLayer.Module;
        private IReadOnlyDictionary<string, string> _inventorySources = new Dictionary<string, string>();
        private WorkspaceHardware[] _inventoryHardware = [];
        private UserMappingRevision[] _customRevisions = [];

        #region BEGIN Public
        public DcsDevicesView()
        {
            InitializeComponent();
            ManagedDevices.SelectionChanged += ManagedDeviceSelected;
            foreach (var field in new[] { ManagedKneeboardTitle, ManagedKneeboardSubtitle, MfdLeft, MfdRight, MfdTop, MfdBottom })
            {
                field.TextChanged += PageFieldChanged;
                field.LostKeyboardFocus += PageFieldLostFocus;
            }
            AppearanceManager.ObserveArtwork(this, Refresh);
        }

        /// <summary>Connects this view to the shared workspace and refreshes its displayed state.</summary>
        public void Initialize(IDcsModuleWorkspaceContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
            if (context.DeviceDiscovery is InventoryDeviceDiscovery)
            {
                AddSharedHardwareButton.Visibility = Visibility.Collapsed;
                if (ActionBar.FindButton(this, "New") is { } create) create.Visibility = Visibility.Collapsed;
                if (ActionBar.FindButton(this, "Load built-in hardware") is { } load) load.Visibility = Visibility.Collapsed;
            }
            _context.StateChanged += WorkspaceChangeObserver.ReloadUnlessSelectionOnly(_context, Refresh);
            _context.StatusChanged += (_, msg) => StatusMessage.Text = msg;
            DevicesScope.SelectedIndex = 0;
            Refresh();
            _ = Dispatcher.InvokeAsync(async () =>
            {
                await RefreshDetectedDevicesAsync();
                await LoadInventoryChoicesAsync();
                await LoadUserMappingsAsync();
            });
        }
        /// <summary>Refreshes shared connected choices without discarding game-owned edits.</summary>
        public async Task RefreshSharedDevicesAsync()
        {
            await RefreshDetectedDevicesAsync();
            await LoadInventoryChoicesAsync();
            Refresh();
        }
        #endregion END Public

        #region BEGIN private helpers
        private bool StageEdit(Func<DcsEditorWorkspaceSnapshot, DcsEditorWorkspaceSnapshot> edit)
        {
            var result = _context!.RunStructureEdit(edit);
            if (result.Outcome == WorkspaceOperationOutcome.Applied) return true;
            StatusMessage.Text = result.Message;
            return false;
        }

        private void SelectDevice(string fileName)
        {
            ManagedDevices.SelectedItem = ManagedDevices.Items.Cast<DcsWorkspaceDevice>()
                .FirstOrDefault(x => string.Equals(x.FileName, fileName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private void ScopeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_context is null || DevicesScope.SelectedIndex < 0) return;
            _layer = DevicesScope.SelectedIndex == 1 ? AssignmentLayer.UiLayer : AssignmentLayer.Module;
            KneeboardTitleFields.Visibility = _layer == AssignmentLayer.Module ? Visibility.Visible : Visibility.Collapsed;
            UpdateMfdVisibility(ManagedDevices.SelectedItem as DcsWorkspaceDevice);
            Refresh();
        }

        private void Refresh()
        {
            if (_context?.Working is null)
            {
                StatusText.Text = "No working snapshot";
                ManagedDevices.ItemsSource = null;
                return;
            }

            var selectedId = (ManagedDevices.SelectedItem as DcsWorkspaceDevice)?.ProfileId;
            var state = DcsWorkspaceStructureEditor.Describe(_context.Working);
            var devices = state.Devices.Where(x => x.Layer == _layer).ToArray();
            _refreshingDeviceList = true;
            try
            {
                ManagedHardware.ItemsSource = EditionAccess.Hardware(DcsWorkspaceStructureEditor.Hardware(_context.Working), EditionAccess.Training(_context)).ToArray();
                ManagedDevices.ItemsSource = devices;
                ManagedDevices.SelectedItem = devices.FirstOrDefault(x => x.ProfileId == selectedId);
            }
            finally { _refreshingDeviceList = false; }
            // Diagram/link state can change while the selected membership remains equal.
            // Refresh details explicitly rather than depending on SelectionChanged.
            RefreshSelectedDevice();
            StatusText.Text = $"{devices.Length} devices in {_layer}";
            RefreshInventoryMembership();
        }

        private void ManagedDeviceSelected(object sender, SelectionChangedEventArgs e)
        {
            if (!_refreshingDeviceList) RefreshSelectedDevice();
        }

        private void RefreshSelectedDevice()
        {
            _refreshingDeviceDetails = true;
            try { PopulateSelectedDevice(); }
            finally { _refreshingDeviceDetails = false; }
        }

        private void PopulateSelectedDevice()
        {
            _editedPageFields.Clear();
            if (_context?.Working is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device)
            {
                AdvancedProperties.IsExpanded = false;
                AdvancedProperties.IsEnabled = false;
                SelectedDeviceTitle.Text = "";
                ControllerPreview.Clear();
                ManagedFileName.Text = "";
                ManagedInstance.Text = "";
                ManagedRole.Text = "";
                ManagedHardware.SelectedItem = null;
                DetectedDevice.SelectedItem = null;
                ApplyLinkState(null);
                return;
            }

            AdvancedProperties.IsEnabled = true;
            SelectedDeviceTitle.Text = device.Title;
            var inventoryGuid = device.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(device.FileName);
            InventoryUnits.SelectedItem = InventoryUnits.Items.Cast<InventoryHardwareChoice>()
                .FirstOrDefault(x => x.Instance.PhysicalGuid == inventoryGuid);
            var profile = _context.Working.Configuration.Profiles.Single(x => x.Id == device.ProfileId);
            ManagedHardware.SelectedItem = (ManagedHardware.ItemsSource as IEnumerable<WorkspaceHardware>)?
                .FirstOrDefault(x => x.DeviceId == profile.DeviceId);

            ManagedFileName.Text = device.FileName;
            ManagedInstance.Text = device.Instance ?? "";
            ManagedRole.Text = device.Role ?? "";

            var diagram = _context.Working.Diagrams.Single(x => x.ProfileId == device.ProfileId);
            var page = DcsKneeboardDraftProjection.CreateCombined(
                _context.Working, diagram, _context.Draft?.Snapshot ?? _context.Working.Assignments, new Dictionary<string, string>());
            ControllerPreview.Show(diagram, page, AppearanceManager.ArtworkOpacityFor(this));
            var labels = page.CategoryLabels;
            MfdLeft.Text = labels.GetValueOrDefault("mfd-category-left") ?? "";
            MfdRight.Text = labels.GetValueOrDefault("mfd-category-right") ?? "";
            MfdTop.Text = labels.GetValueOrDefault("mfd-category-top") ?? "";
            MfdBottom.Text = labels.GetValueOrDefault("mfd-category-bottom") ?? "";
            KneeboardTitleFields.Visibility = _layer == AssignmentLayer.Module ? Visibility.Visible : Visibility.Collapsed;
            ManagedKneeboardTitle.Text = page.Title;
            ManagedKneeboardSubtitle.Text = page.Kicker;

            RefreshControllerDrawingPicker(device);
            var guid = device.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(device.FileName);
            _showingSavedLink = true;
            try
            {
                var observed = (DetectedDevice.ItemsSource as IEnumerable<DetectedDcsDevice> ?? []).ToList();
                if (guid is { } saved && !observed.Any(x => x.PhysicalGuid == saved))
                    observed.Add(new(saved, DcsPhysicalIdentity.NameFromFileName(device.FileName), false, device.FileName));
                DetectedDevice.ItemsSource = observed;
                DetectedDevice.SelectedItem = observed.FirstOrDefault(x => x.PhysicalGuid == guid);
            }
            finally { _showingSavedLink = false; }
            ApplyLinkState(device);
            UpdateMfdVisibility(ManagedDevices.SelectedItem as DcsWorkspaceDevice);
        }

        private void ApplyLinkState(DcsWorkspaceDevice? device)
        {
            var diagram = device is null ? null : _context?.Working?.Diagrams.FirstOrDefault(x => x.ProfileId == device.ProfileId);
            var linked = device is not null && (device.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(device.FileName)) is not null;
            var state = ControllerLinkState.For(linked, diagram is { DrawingUnlinked: false }, _context?.Working is not null, false);
            DetectedDevice.IsEnabled = state.SelectPhysical;
            ManagedFileName.IsReadOnly = linked;
            ManagedHardware.IsEnabled = device is null;
            UnlinkPhysicalButton.IsEnabled = state.UnlinkPhysical;
            if (device is null) RefreshControllerDrawingPicker(null);
        }
        private void UnlinkPhysicalClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || !UnlinkPhysicalButton.IsEnabled || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device) return;
            if (!StageEdit(workspace => DcsWorkspaceStructureEditor.UnlinkPhysicalDevice(workspace, device))) return;
            StatusMessage.Text = "Physical controller unlinked in both scopes. Assignments and drawing retained. Link a unit before exporting to DCS.";
        }
        private void PageFieldChanged(object sender, TextChangedEventArgs e)
        {
            if (!_refreshingDeviceDetails && sender is TextBox field && ManagedDevices.SelectedItem is DcsWorkspaceDevice)
                _editedPageFields.Add(field);
        }

        private void PageFieldLostFocus(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
        {
            StagePageFields();
        }

        private bool StagePageFields()
        {
            if (_editedPageFields.Count == 0) return true;
            if (_context is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device || _layer != AssignmentLayer.Module) return false;
            var title = _editedPageFields.Contains(ManagedKneeboardTitle) ? ManagedKneeboardTitle.Text : null;
            var subtitle = _editedPageFields.Contains(ManagedKneeboardSubtitle) ? ManagedKneeboardSubtitle.Text : null;
            var labels = new Dictionary<string, string>
            {
                ["left"] = MfdLeft.Text, ["right"] = MfdRight.Text,
                ["top"] = MfdTop.Text, ["bottom"] = MfdBottom.Text
            };
            if (!StageEdit(workspace => DcsWorkspaceStructureEditor.UpdateDevice(workspace, device,
                device.FileName, device.Instance, device.Role, labels, null, title, subtitle))) return false;
            _editedPageFields.Clear();
            StatusMessage.Text = "Kneeboard changes staged. Save to database to keep them, or Discard draft.";
            return true;
        }

        private void UpdateDeviceClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device)
            {
                StatusMessage.Text = "Select a device to update.";
                return;
            }

            if (!StageEdit(workspace =>
                DcsWorkspaceStructureEditor.UpdateDevice(
                    workspace,
                    device,
                    ManagedFileName.Text,
                    ManagedInstance.Text,
                    ManagedRole.Text,
                    new Dictionary<string, string>
                    {
                        ["left"] = MfdLeft.Text,
                        ["right"] = MfdRight.Text,
                        ["top"] = MfdTop.Text,
                        ["bottom"] = MfdBottom.Text
                    },
                    null,
                    _layer == AssignmentLayer.Module ? ManagedKneeboardTitle.Text : null,
                    _layer == AssignmentLayer.Module ? ManagedKneeboardSubtitle.Text : null))) return;

            StatusMessage.Text = "Change staged. Save to database to keep it, or Discard draft.";
        }

        private void RemoveDeviceClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device)
            {
                StatusMessage.Text = "Select a device to remove.";
                return;
            }

            var before = ManagedDevices.Items.Count;
            if (!StageEdit(workspace =>
                DcsWorkspaceStructureEditor.RemoveDevice(workspace, device))) return;

            if (ManagedDevices.Items.Count < before)
                StatusMessage.Text = "Device removal staged. Save to database to keep it, or Discard draft.";
            // otherwise the StatusChanged handler already wrote the error message
        }

        private void ClearDeviceAssignmentsClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device)
            {
                StatusMessage.Text = "Select a device to clear.";
                return;
            }

            if (!StageEdit(workspace =>
                DcsWorkspaceStructureEditor.ClearDeviceAssignments(workspace, device))) return;

            StatusMessage.Text = "Assignments cleared and staged. Save to database to keep it, or Discard draft.";
        }

        private void DiscardClicked(object sender, RoutedEventArgs e)
        {
            _context?.Discard();
            Refresh();
            StatusMessage.Text = "Pending edits discarded.";
        }

        private async void SaveClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null) return;
            try
            {
                if (!StagePageFields()) return;
                await _context.SaveAsync();
                Refresh();
                StatusMessage.Text = "Saved to database.";
            }
            catch (Exception ex) { StatusMessage.Text = "Database save failed: " + ex.Message; }
        }

        private void NewDeviceClicked(object sender, RoutedEventArgs e)
        {
            ManagedDevices.SelectedItem = null;
            AdvancedProperties.IsEnabled = true;
            AdvancedProperties.IsExpanded = true;
            DeviceSettings.IsExpanded = true;
            ManagedFileName.Text = "";
            ManagedInstance.Text = "";
            ManagedRole.Text = "";
            ManagedHardware.SelectedIndex = -1;
            StatusMessage.Text = "Select shared hardware and enter its native DCS filename below, then Add shared hardware. To use an adopted unit, use Add selected inventory unit above.";
        }

        private void AddDeviceClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || ManagedHardware.SelectedItem is not WorkspaceHardware hardware)
            {
                StatusMessage.Text = "Select shared hardware and enter a native DCS filename, or use Add selected inventory unit above.";
                return;
            }

            var fileName = ManagedFileName.Text;
            if (!StageEdit(workspace =>
                DcsWorkspaceStructureEditor.AddDevice(
                    workspace,
                    hardware,
                    _layer,
                    fileName,
                    ManagedInstance.Text,
                    ManagedRole.Text,
                    _layer == AssignmentLayer.Module ? ManagedKneeboardTitle.Text : null,
                    _layer == AssignmentLayer.Module ? ManagedKneeboardSubtitle.Text : null)))
            {
                AdvancedProperties.IsEnabled = true;
                AdvancedProperties.IsExpanded = true;
                DeviceSettings.IsExpanded = true;
                return;
            }

            SelectDevice(fileName);
            StatusMessage.Text = "Device added and staged. Save to database to keep it, or Discard draft.";
        }

        private async void LoadHardwareClicked(object sender, RoutedEventArgs e)
        {
            if (_context?.Working is null) return;
            try
            {
                StatusMessage.Text = "Loading committed shared hardware…";
                var hardware = await DcsModuleWorkspaceLoader.LoadHardwareAsync(BundledSharedCatalog.Root);
                if (!StageEdit(workspace =>
                {
                    var sources = new Dictionary<string, string>(workspace.Sources ?? new Dictionary<string, string>(), StringComparer.Ordinal);
                    foreach (var pair in hardware)
                        if (pair.Key is "config/ipia-hardware.json" or "config/ipia-device-map.json" or "config/ipia-hardware-diagnostics.json" || !sources.ContainsKey(pair.Key))
                            sources[pair.Key] = pair.Value;
                    var generic = DcsWorkspaceStructureEditor.Hardware(workspace).Where(x => x.Diagram.GenericCapabilities is not null);
                    var bundled = JsonSerializer.Deserialize<WorkspaceHardware[]>(sources["config/ipia-hardware.json"]) ?? [];
                    sources["config/ipia-hardware.json"] = JsonSerializer.Serialize(bundled.Concat(generic).DistinctBy(x => x.DeviceId).ToArray());
                    return workspace with { Sources = sources };
                })) return;
                StatusMessage.Text = "Shared hardware loaded. Save to database to keep it.";
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Shared hardware could not be loaded: " + ex.Message;
            }
        }

        private async void RefreshDetectedDevicesClicked(object sender, RoutedEventArgs e) => await RefreshDetectedDevicesAsync();

        private async Task RefreshDetectedDevicesAsync()
        {
            if (_context is null) return;
            var admitted = _context.TryStartActivity(WorkspaceActivityKind.Scan, out var lease);
            if (!admitted.Enabled) { StatusMessage.Text = admitted.Reason; return; }
            using var scan = lease!;
            try
            {
                StatusMessage.Text = "Reading connected controllers…";
                var connected = await Task.Run(() => _context.DeviceDiscovery.Discover());
                if (scan.Cancellation.IsCancellationRequested || scan.Identity != _context.State.Identity) return;
                DetectedDevice.ItemsSource = connected.Where(device => EditionAccess.Policy.AllowsDevice(device)).ToArray();
                RefreshSelectedDevice();
                StatusMessage.Text = $"{connected.Count} connected device(s).";
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Device discovery failed: " + ex.Message;
            }
        }

        private void DetectedDeviceChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_showingSavedLink && DetectedDevice.IsEnabled && DetectedDevice.SelectedItem is DetectedDcsDevice device)
                ManagedFileName.Text = device.FileName;
        }

        private void RebindDeviceClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device)
            {
                StatusMessage.Text = "Select a device to rebind.";
                return;
            }

            if (!DetectedDevice.IsEnabled && ManagedFileName.Text != device.FileName)
            {
                StatusMessage.Text = "Unlink the physical controller before choosing another unit.";
                return;
            }
            var result = ThemeMessageBox.Show(
                Window.GetWindow(this),
                "Rebind this profile in both aircraft and UI Layer scopes?\n\n" + device.FileName +
                "\n→ " + ManagedFileName.Text + "\n\nAssignments, labels, filters and modifier references will be retained. Save to keep the staged change.",
                "Rebind physical unit",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            if (!StageEdit(workspace =>
                DcsWorkspaceStructureEditor.RebindDevice(
                    workspace,
                    device,
                    ManagedFileName.Text,
                    ManagedInstance.Text,
                    ManagedRole.Text))) return;

            StatusMessage.Text = "Rebind staged. Save to database to keep it, or Discard draft.";
        }

        private void UpdateMfdVisibility(DcsWorkspaceDevice? device)
        {
            var isMfd = device is not null &&
                        _context?.Working?.Configuration.Profiles.FirstOrDefault(x => x.Id == device.ProfileId)?.DeviceId == "tm-mfd";
            MfdLabelFields.Visibility = _layer == AssignmentLayer.Module && isMfd
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void ImportAxisDefaultsClicked(object sender, RoutedEventArgs e)
        {
            if (_context?.Working is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device)
            {
                StatusMessage.Text = "Select a device before importing its DCS axis defaults.";
                return;
            }

            var picker = new ThemeBrowseDialog
            {
                Title = "Select the DCS profile saved after clearing all axes",
                Filter = "DCS diff profile|*.diff.lua"
            };
            var path = _context.AxisDefaultsFilePicker is null
                ? (picker.ShowDialog(Window.GetWindow(this)) == true ? picker.FileName : null)
                : _context.AxisDefaultsFilePicker();
            if (path is null) return;

            try
            {
                var source = File.ReadAllText(path);
                var workspace = _context.Working;
                var removals = DcsModuleAxisDefaults.Review(workspace, device.ProfileId, device.Layer, source);
                var review = new DcsAxisDefaultsReviewWindow(workspace, device, removals) { Owner = Window.GetWindow(this) };
                if (review.ShowDialog() != true) return;
                if (!StageEdit(current => DcsModuleAxisDefaults.Import(current, device.ProfileId, device.Layer, source))) return;
                StatusMessage.Text = "Axis defaults imported and staged. Save to database to keep them.";
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Axis default import failed: " + ex.Message;
            }
        }

        private async Task LoadInventoryChoicesAsync()
        {
            if (_context?.Inventory is null) return;
            try
            {
                var choices = DcsInventoryHardwareAuthoring.Choices(await _context.Inventory.ReadSnapshotAsync());
                if (_context.DeviceDiscovery is InventoryDeviceDiscovery)
                {
                    var connected = ((InventoryDeviceDiscovery)_context.DeviceDiscovery).Current.Select(x => x.PhysicalGuid).ToHashSet();
                    choices = choices.Where(x => connected.Contains(x.Instance.PhysicalGuid)).ToArray();
                }
                _inventorySources = await DcsModuleWorkspaceLoader.LoadHardwareAsync(BundledSharedCatalog.Root);
                _inventoryHardware = EditionAccess.Hardware(JsonSerializer.Deserialize<WorkspaceHardware[]>(
                    _inventorySources["config/ipia-hardware.json"]) ?? [], EditionAccess.Training(_context)).ToArray();
                var selectedGuid = (InventoryUnits.SelectedItem as InventoryHardwareChoice)?.Instance.PhysicalGuid
                    ?? (ManagedDevices.SelectedItem is DcsWorkspaceDevice managed
                        ? managed.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(managed.FileName) : null);
                var eligible = choices.Where(choice => EditionAccess.Policy.HasPremium ||
                    _context.DeviceDiscovery is InventoryDeviceDiscovery && choice.Instance.PreferredHardwareId is { } preferred &&
                    EditionAccess.Policy.AllowsHardware(preferred)).ToArray();
                InventoryUnits.ItemsSource = eligible;
                InventoryUnits.SelectedItem = eligible.FirstOrDefault(x => x.Instance.PhysicalGuid == selectedGuid);
                RefreshControllerDrawingPicker(ManagedDevices.SelectedItem as DcsWorkspaceDevice);
                RefreshInventoryMembership();
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Unable to read hardware inventory: " + ex.Message;
            }
        }

        private async void AddInventoryClicked(object sender, RoutedEventArgs e)
        {
            if (_context is null || InventoryUnits.SelectedItem is not InventoryHardwareChoice choice)
            {
                StatusMessage.Text = "Select an adopted inventory unit. Discover and save it from the Hardware menu first.";
                return;
            }

            var hardware = DefaultInventoryDrawing(choice);
            if (_context.DeviceDiscovery is InventoryDeviceDiscovery discovery &&
                !discovery.Current.Any(x => x.PhysicalGuid == choice.Instance.PhysicalGuid))
            {
                StatusMessage.Text = "This controller is offline. Reconnect it before adding it to this game.";
                return;
            }
            if (IsAssignedToScope(choice))
            {
                StatusMessage.Text = "This physical device already belongs to the selected scope.";
                return;
            }
            if (!await StageInventoryAdditionAsync(choice, hardware)) return;

            SelectDevice(choice.FileName);
            AdvancedProperties.IsExpanded = false;
            StatusMessage.Text = "Inventory unit added and staged. Save to database to keep it, or Discard draft.";
        }

        private async Task<bool> StageInventoryAdditionAsync(InventoryHardwareChoice choice, WorkspaceHardware hardware)
        {
            if (DcsInputKey.SamePhysicalInputs(hardware.Diagram.Controls.Select(c => c.InputKey), choice.Definition.Capabilities.DcsKeys) &&
                (hardware.Diagram.GenericCapabilities is not null || !HasUncustomizedGenericProfile(_context!.Working!, choice)))
                return StageEdit(workspace => AddInventoryMembership(workspace, choice, hardware));
            var version = _context!.ContentVersion;
            var layer = _layer;
            try
            {
                var path = Path.ChangeExtension(hardware.Diagram.Path.Replace("/svg/", "/drawio/", StringComparison.Ordinal), ".drawio").Replace('\\', '/');
                var source = await BundledSharedCatalog.ReadTextAsync(path);
                return await Dispatcher.InvokeAsync(() =>
                {
                    if (_context.ContentVersion != version || _layer != layer)
                        throw new InvalidOperationException("Workspace changed while artwork was loading. Add the device again.");
                    return StageEdit(workspace => AddInventoryWithArtwork(workspace, choice, hardware, source));
                });
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Device was not added: " + ex.Message;
                return false;
            }
        }

        private DcsEditorWorkspaceSnapshot AddInventoryWithArtwork(DcsEditorWorkspaceSnapshot workspace,
            InventoryHardwareChoice choice, WorkspaceHardware hardware, string source)
        {
            var existing = DcsWorkspaceStructureEditor.Describe(workspace).Devices.FirstOrDefault(x =>
                (x.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(x.FileName)) == choice.Instance.PhysicalGuid);
            var added = AddInventoryMembership(workspace, choice, GenericHardwareLayout.Create(choice.Definition));
            if (existing is not null && !HasUncustomizedGenericProfile(workspace, choice)) return added;
            var profile = DcsWorkspaceStructureEditor.Describe(added).Devices.Single(x => x.PhysicalGuid == choice.Instance.PhysicalGuid && x.Layer == _layer);
            return DcsInventoryHardwareAuthoring.ApplyDrawing(DcsWorkspaceStructureEditor.SetDrawingLinked(added, profile.ProfileId, false), profile.ProfileId, choice with { Instance = choice.Instance with { PreferredHardwareId = hardware.DeviceId } }, hardware, source);
        }

        private static bool HasUncustomizedGenericProfile(DcsEditorWorkspaceSnapshot workspace, InventoryHardwareChoice choice)
        {
            var device = DcsWorkspaceStructureEditor.Describe(workspace).Devices.FirstOrDefault(x =>
                (x.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(x.FileName)) == choice.Instance.PhysicalGuid);
            var diagram = device is null ? null : workspace.Diagrams.Single(x => x.ProfileId == device.ProfileId);
            return diagram?.GenericCapabilities is not null && diagram.CustomMapping is null;
        }

        private DcsEditorWorkspaceSnapshot AddInventoryMembership(DcsEditorWorkspaceSnapshot workspace,
            InventoryHardwareChoice choice, WorkspaceHardware hardware)
        {
            var existing = DcsWorkspaceStructureEditor.Describe(workspace).Devices.FirstOrDefault(x =>
                (x.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(x.FileName)) == choice.Instance.PhysicalGuid);
            // Adding a second scope must not replace the imported profile's pinned hardware or artwork.
            return DcsInventoryHardwareAuthoring.Add(existing is null ? PinInventoryHardware(workspace, hardware) : workspace,
                choice, _layer, hardware);
        }

        private void InventoryUnitSelected(object sender, SelectionChangedEventArgs e) => RefreshInventoryMembership();

        private WorkspaceHardware DefaultInventoryDrawing(InventoryHardwareChoice choice) =>
            DcsInventoryHardwareAuthoring.SharedDrawing(choice, _inventoryHardware, _inventorySources)
            ?? GenericHardwareLayout.Create(choice.Definition) with { Label = "Generic controls (no artwork)" };

        private bool IsAssignedToScope(InventoryHardwareChoice choice) =>
            _context?.Working is { } workspace && DcsWorkspaceStructureEditor.Describe(workspace).Devices.Any(x =>
                x.Layer == _layer && (x.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(x.FileName)) == choice.Instance.PhysicalGuid);

        private void RefreshInventoryMembership()
        {
            if (InventoryMembership is null || AddInventoryUnitButton is null) return;
            var scope = _layer == AssignmentLayer.Module ? "aircraft" : "UI Layer";
            AddInventoryUnitButton.Content = "Add to " + scope;
            var choice = InventoryUnits.SelectedItem as InventoryHardwareChoice;
            var assigned = choice is not null && IsAssignedToScope(choice);
            AddInventoryUnitButton.IsEnabled = _context?.Working is not null && choice is not null && !assigned;
            InventoryMembership.Text = choice is null ? "Choose a global device to add." :
                assigned ? "Already assigned to this " + scope + "." : "Available to add to this " + scope + ".";
            if (AvailableDeviceRows is null || AvailableEmpty is null) return;
            var available = InventoryUnits.Items.Cast<InventoryHardwareChoice>()
                .Where(x => !IsAssignedToScope(x)).ToArray();
            AvailableDeviceRows.ItemsSource = available;
            AvailableEmpty.Visibility = available.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void AddAvailableClicked(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: InventoryHardwareChoice choice }) return;
            InventoryUnits.SelectedItem = choice;
            AddInventoryClicked(sender, e);
        }

        private void DevicePropertiesClicked(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: DcsWorkspaceDevice device }) return;
            ManagedDevices.SelectedItem = device;
            AdvancedProperties.IsExpanded = true;
            AdvancedProperties.BringIntoView();
        }

        private void DeviceKneeboardReadabilityClicked(object sender, RoutedEventArgs e)
        {
            if (_context?.Working is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device) return;
            var profile = _context.Working.Configuration.Profiles.FirstOrDefault(x => x.Id == device.ProfileId);
            if (profile is null) return;
            new KneeboardReadabilityOverridesWindow("ModuleDevice",
                moduleId: _context.Working.Configuration.Module.DcsId,
                deviceId: profile.DeviceId)
            { Owner = Window.GetWindow(this) }.ShowDialog();
            StatusMessage.Text = "Device kneeboard readability overrides updated for this module.";
        }

        private void RemoveAssignedClicked(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { Tag: DcsWorkspaceDevice device }) return;
            ManagedDevices.SelectedItem = device;
            RemoveDeviceClicked(sender, e);
        }

        private DcsEditorWorkspaceSnapshot PinInventoryHardware(DcsEditorWorkspaceSnapshot workspace, WorkspaceHardware hardware)
        {
            var sources = new Dictionary<string, string>(workspace.Sources ?? new Dictionary<string, string>(), StringComparer.Ordinal);
            foreach (var pair in _inventorySources)
                if (!sources.ContainsKey(pair.Key)) sources[pair.Key] = pair.Value;
            var catalog = DcsWorkspaceStructureEditor.Hardware(workspace).Where(x => x.DeviceId != hardware.DeviceId).Append(hardware);
            sources["config/ipia-hardware.json"] = JsonSerializer.Serialize(catalog.ToArray());
            return workspace with { Sources = sources };
        }

        private InventoryHardwareChoice? MatchInventoryChoice(DcsWorkspaceDevice device)
        {
            var deviceGuid = device.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(device.FileName);
            return InventoryUnits.SelectedItem as InventoryHardwareChoice is { } selected && selected.Instance.PhysicalGuid == deviceGuid
                ? selected
                : InventoryUnits.Items.Cast<InventoryHardwareChoice>().FirstOrDefault(x => x.Instance.PhysicalGuid == deviceGuid);
        }

        private void RefreshControllerDrawingPicker(DcsWorkspaceDevice? device)
        {
            if (ControllerDrawingPicker is null) return;
            _refreshingDrawingPicker = true;
            try
            {
                if (_context?.Working is null || device is null)
                {
                    ControllerDrawingPicker.ItemsSource = null;
                    ControllerDrawingPicker.IsEnabled = false;
                    ApplyDrawingButton.IsEnabled = false;
                    SetAsGlobalDefaultCheck.IsEnabled = false;
                    SetAsGlobalDefaultCheck.IsChecked = false;
                    ControllerDrawingPreviewStatus.Text = "";
                    return;
                }
                var profile = _context.Working.Configuration.Profiles.Single(x => x.Id == device.ProfileId);
                var diagram = _context.Working.Diagrams.Single(x => x.ProfileId == device.ProfileId);
                var choice = MatchInventoryChoice(device);
                var revisions = _customRevisions.ToList();
                if (diagram.CustomMapping is { } saved && !revisions.Any(x => x.Id == saved.Id))
                    revisions.Add(saved);
                var bundled = _inventoryHardware.Length > 0
                    ? _inventoryHardware
                    : DcsWorkspaceStructureEditor.Hardware(_context.Working).ToArray();
                var options = ControllerDrawingCatalog.Build(choice, bundled, _inventorySources, revisions);
                ControllerDrawingPicker.ItemsSource = options;
                ControllerDrawingPicker.IsEnabled = options.Count > 0;
                ControllerDrawingPicker.SelectedItem = ControllerDrawingCatalog.FindActive(options, diagram, profile.DeviceId);
                SetAsGlobalDefaultCheck.IsChecked = false;
                UpdateDrawingActionState(device, diagram, profile.DeviceId, choice);
            }
            finally { _refreshingDrawingPicker = false; }
        }

        private void UpdateDrawingActionState(DcsWorkspaceDevice device, UiLayerDiagram diagram, string currentDeviceId, InventoryHardwareChoice? choice)
        {
            var selected = ControllerDrawingPicker.SelectedItem as ControllerDrawingOption;
            var alreadyActive = selected is not null && ControllerDrawingCatalog.IsAlreadyActive(selected, diagram, currentDeviceId);
            ApplyDrawingButton.IsEnabled = selected is not null && !alreadyActive;
            var canSetGlobal = _context?.Inventory is not null && choice is not null &&
                selected is { Kind: ControllerDrawingOptionKind.Bundled or ControllerDrawingOptionKind.Generic };
            SetAsGlobalDefaultCheck.IsEnabled = canSetGlobal;
            if (!canSetGlobal) SetAsGlobalDefaultCheck.IsChecked = false;
            ControllerDrawingPreviewStatus.Text = selected is null
                ? "Choose a drawing to preview it."
                : alreadyActive
                    ? "Currently active drawing."
                    : "Previewing — click Apply drawing to stage this change.";
        }

        private void ControllerDrawingSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_refreshingDrawingPicker || _context?.Working is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device) return;
            var profile = _context.Working.Configuration.Profiles.Single(x => x.Id == device.ProfileId);
            var diagram = _context.Working.Diagrams.Single(x => x.ProfileId == device.ProfileId);
            var choice = MatchInventoryChoice(device);
            UpdateDrawingActionState(device, diagram, profile.DeviceId, choice);
            if (ControllerDrawingPicker.SelectedItem is not ControllerDrawingOption option) return;
            ShowDrawingPreview(device, diagram, option);
        }

        private void ShowDrawingPreview(DcsWorkspaceDevice device, UiLayerDiagram currentDiagram, ControllerDrawingOption option)
        {
            if (_context?.Working is null) return;
            var workspace = _context.Working;
            var assignments = _context.Draft?.Snapshot ?? workspace.Assignments;
            UiLayerDiagram previewDiagram = currentDiagram;
            if (option.Kind is ControllerDrawingOptionKind.Bundled or ControllerDrawingOptionKind.Generic or ControllerDrawingOptionKind.GlobalDefault
                && option.BundledHardware is { } bundled)
            {
                previewDiagram = bundled.Diagram with { ProfileId = device.ProfileId };
            }
            else if (option.Kind == ControllerDrawingOptionKind.Custom && option.CustomRevision is { } revision)
            {
                try
                {
                    var choice = MatchInventoryChoice(device);
                    var previewWorkspace = choice is not null
                        ? ControllerDrawingCatalog.ReplaceDrawingWithRevision(workspace, device.ProfileId, choice, revision)
                        : DcsUserMappingAdoption.Apply(
                            currentDiagram.DrawingUnlinked ? workspace : DcsWorkspaceStructureEditor.SetDrawingLinked(workspace, device.ProfileId, false),
                            device.ProfileId, revision);
                    previewDiagram = previewWorkspace.Diagrams.Single(x => x.ProfileId == device.ProfileId);
                }
                catch (Exception ex)
                {
                    ControllerDrawingPreviewStatus.Text = "Preview unavailable: " + ex.Message;
                    return;
                }
            }
            var page = DcsKneeboardDraftProjection.CreateCombined(workspace, previewDiagram, assignments, new Dictionary<string, string>());
            ControllerPreview.Show(previewDiagram, page, AppearanceManager.ArtworkOpacityFor(this));
        }

        private async void ApplyDrawingClicked(object sender, RoutedEventArgs e)
        {
            if (_context?.Working is null || ManagedDevices.SelectedItem is not DcsWorkspaceDevice device ||
                ControllerDrawingPicker.SelectedItem is not ControllerDrawingOption option)
            {
                StatusMessage.Text = "Select a controller and drawing option first.";
                return;
            }
            var choice = MatchInventoryChoice(device);
            var saveGlobal = SetAsGlobalDefaultCheck.IsChecked == true;
            if (option.Kind == ControllerDrawingOptionKind.Custom && option.CustomRevision is { } revision)
            {
                ApplyCustomDrawing(device, revision);
                return;
            }
            if (option.Kind == ControllerDrawingOptionKind.Generic ||
                (option.Kind == ControllerDrawingOptionKind.GlobalDefault && option.BundledHardware is null))
            {
                if (choice is null) { StatusMessage.Text = "No inventory unit matched this controller."; return; }
                if (!StageEdit(workspace => ControllerDrawingCatalog.ApplyGeneric(workspace, device.ProfileId, choice))) return;
                if (saveGlobal) await PersistGlobalDefaultDrawingAsync(choice, null);
                StatusMessage.Text = "Generic controls applied and staged. Save to database to keep it.";
                return;
            }
            if (option.BundledHardware is not { } hardware || choice is null)
            {
                StatusMessage.Text = "Select an inventory unit with compatible bundled artwork.";
                return;
            }
            try
            {
                var version = _context.ContentVersion;
                var path = hardware.Diagram.Path.Replace("/svg/", "/drawio/", StringComparison.Ordinal);
                path = Path.ChangeExtension(path, ".drawio").Replace('\\', '/');
                var source = await BundledSharedCatalog.ReadTextAsync(path);
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (_context.ContentVersion != version)
                        throw new InvalidOperationException("The workspace changed while artwork was loading. Select it again.");
                    if (!StageEdit(workspace => ApplySelectedInventoryDrawing(workspace, device, choice, hardware, source))) return;
                    if (saveGlobal) await PersistGlobalDefaultDrawingAsync(choice, hardware.DeviceId);
                    StatusMessage.Text = "Artwork applied. Save to database to keep it. Assignments and physical identity retained.";
                });
            }
            catch (Exception ex)
            {
                await Dispatcher.InvokeAsync(() => StatusMessage.Text = "Artwork was not applied: " + ex.Message);
            }
        }

        private async Task PersistGlobalDefaultDrawingAsync(InventoryHardwareChoice choice, string? preferredHardwareId)
        {
            if (_context?.Inventory is null) return;
            var candidates = await _context.Inventory.LoadAsync();
            var edits = candidates.Select(candidate =>
            {
                var isTarget = candidate.PhysicalGuid == choice.Instance.PhysicalGuid;
                var existing = candidate.Saved;
                var templates = isTarget
                    ? (preferredHardwareId is null ? Array.Empty<string>() : [preferredHardwareId])
                    : (existing?.TemplateCandidates ?? []);
                return new HardwareInventoryEdit(
                    candidate,
                    existing?.Selected ?? false,
                    existing?.Label ?? candidate.Observed?.Device.Name ?? "",
                    existing?.Role ?? "",
                    false,
                    templates,
                    ReviewMapping: isTarget);
            }).ToArray();
            await _context.Inventory.SaveAsync(edits);
            await LoadInventoryChoicesAsync();
        }

        private static DcsEditorWorkspaceSnapshot ApplySelectedInventoryDrawing(DcsEditorWorkspaceSnapshot workspace,
            DcsWorkspaceDevice device, InventoryHardwareChoice choice, WorkspaceHardware hardware, string source)
        {
            var diagram = workspace.Diagrams.Single(x => x.ProfileId == device.ProfileId);
            if (!diagram.DrawingUnlinked)
                workspace = DcsWorkspaceStructureEditor.SetDrawingLinked(workspace, device.ProfileId, false);
            return DcsInventoryHardwareAuthoring.ApplyDrawing(workspace, device.ProfileId, choice with { Instance = choice.Instance with { PreferredHardwareId = hardware.DeviceId } }, hardware, source);
        }

        private async Task LoadUserMappingsAsync()
        {
            if (_context?.UserMappings is null || _context.Working is null) return;
            try
            {
                var pins = _context.Working.Diagrams.SelectMany(x =>
                    (x.MappingHistory ?? []).Concat(x.CustomMapping is { } pin ? [pin] : []));
                _customRevisions = (await _context.UserMappings.ListAsync())
                    .Concat(pins)
                    .DistinctBy(x => x.Id)
                    .OrderBy(x => x.Title, StringComparer.Ordinal)
                    .ToArray();
                RefreshSelectedDevice();
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Unable to read user mappings: " + ex.Message;
            }
        }

        private async void RefreshUserMappingsClicked(object sender, RoutedEventArgs e) => await LoadUserMappingsAsync();

        private void ApplyCustomDrawing(DcsWorkspaceDevice device, UserMappingRevision revision)
        {
            if (_context?.Working is null) return;
            try
            {
                var current = _context.Working.Diagrams.Single(x => x.ProfileId == device.ProfileId);
                var choice = MatchInventoryChoice(device);
                var review = DcsMappingRevisionReview.Create(current, revision);
                var capabilityConflicts = review.Conflicts.Where(x => x.StartsWith("Native controls differ", StringComparison.Ordinal)).ToArray();
                var markerOnlySwitch = choice is not null && review.Conflicts.Count > 0 && capabilityConflicts.Length == 0;
                if (review.Conflicts.Count > 0 && !markerOnlySwitch)
                {
                    StatusMessage.Text = string.Join("\n", review.Conflicts);
                    return;
                }

                var confirmed = _context.MappingReviewConfirmation?.Invoke(review) ??
                    ThemeMessageBox.Show(Window.GetWindow(this),
                        string.Join("\n", review.Changes) + "\n\nStage this drawing on the selected device? Save/Discard controls the final change.",
                        "Review drawing change",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question,
                        MessageBoxResult.No) == MessageBoxResult.Yes;

                if (!confirmed) return;

                if (!StageEdit(workspace =>
                {
                    if (markerOnlySwitch && choice is not null)
                        return ControllerDrawingCatalog.ReplaceDrawingWithRevision(workspace, device.ProfileId, choice, revision);
                    var diagram = workspace.Diagrams.Single(x => x.ProfileId == device.ProfileId);
                    if (!diagram.DrawingUnlinked)
                        workspace = DcsWorkspaceStructureEditor.SetDrawingLinked(workspace, device.ProfileId, false);
                    return DcsUserMappingAdoption.Apply(workspace, device.ProfileId, revision);
                })) return;
                StatusMessage.Text = "Drawing applied and staged. Save to database to keep it, or Discard draft.";
            }
            catch (Exception ex)
            {
                StatusMessage.Text = "Unable to review drawing: " + ex.Message;
            }
        }
        #endregion END private helpers
    }

}

