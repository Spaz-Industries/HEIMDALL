using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Heimdall.Dcs;

namespace Heimdall.App
{
    /// <summary>Builds themed WPF card and controller-pill visuals for the DCS landing dashboard.</summary>
    internal static class DcsLandingCardFactory
    {
        #region BEGIN Public
        /// <summary>Updates the singular Global DCS UI Layer hero card visuals from its projected state.</summary>
        public static void PopulateUiLayerCard(
            Border accentBar,
            Border statusBadge,
            TextBlock statusBadgeText,
            WrapPanel controllersPanel,
            TextBlock summaryText,
            DcsLandingUiLayerCard card)
        {
            var (accentKey, surfaceKey) = card.Status switch
            {
                DcsLandingUiLayerStatus.Synced => ("SuccessAccentBrush", "SuccessSurfaceBrush"),
                DcsLandingUiLayerStatus.NeedsSync => ("WarningAccentBrush", "WarningSurfaceBrush"),
                DcsLandingUiLayerStatus.Conflict => ("ErrorAccentBrush", "ErrorSurfaceBrush"),
                DcsLandingUiLayerStatus.Clearing => ("WarningAccentBrush", "WarningSurfaceBrush"),
                _ => ("BorderBrush", "BadgeBackgroundBrush")
            };

            accentBar.SetResourceReference(Border.BackgroundProperty, accentKey);
            statusBadge.SetResourceReference(Border.BackgroundProperty, surfaceKey);
            statusBadge.SetResourceReference(Border.BorderBrushProperty, accentKey);
            statusBadgeText.Text = card.StatusBadgeText;
            statusBadgeText.SetResourceReference(
                TextBlock.ForegroundProperty,
                card.Status == DcsLandingUiLayerStatus.NotSynced ? "SecondaryTextBrush" : accentKey);

            controllersPanel.Children.Clear();
            if (card.Controllers.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = "No deployed modules contributing UI Layer controllers.",
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                };
                empty.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                controllersPanel.Children.Add(empty);
            }
            else
            {
                foreach (var pill in card.Controllers)
                    controllersPanel.Children.Add(CreateControllerPill(pill));
            }

            summaryText.Text = card.SummaryText;
            var summaryBrush = card.Status switch
            {
                DcsLandingUiLayerStatus.Conflict => "ErrorAccentBrush",
                DcsLandingUiLayerStatus.NeedsSync or DcsLandingUiLayerStatus.Clearing => "WarningAccentBrush",
                _ => "SecondaryTextBrush"
            };
            summaryText.SetResourceReference(TextBlock.ForegroundProperty, summaryBrush);
        }

        /// <summary>Creates a single themed aircraft module card for the DCS landing grid.</summary>
        public static Border CreateModuleCard(
            DcsLandingModuleCard card,
            bool canDeploy,
            bool canClear,
            bool canDelete,
            bool isSelected,
            Action<Guid> onSelect,
            Action<Guid> onOpen,
            Action<Guid> onDeploy,
            Action<Guid> onClear,
            Action<Guid> onDelete)
        {
            var root = new Border
            {
                Width = 294,
                Margin = new Thickness(0, 0, 12, 12),
                Padding = new Thickness(16),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                Cursor = Cursors.Hand,
                ContextMenu = BuildModuleContextMenu(card, canDeploy, canClear, canDelete, onOpen, onDeploy, onClear, onDelete)
            };
            root.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            root.SetResourceReference(
                Border.BorderBrushProperty,
                card.IsClearing ? "WarningAccentBrush"
                : card.IsDeployed ? "SuccessAccentBrush"
                : isSelected ? "AccentTextBrush"
                : "BorderBrush");
            root.MouseLeftButtonUp += (_, _) => onSelect(card.ModuleId);

            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var header = BuildModuleHeader(card);
            Grid.SetRow(header, 0);
            layout.Children.Add(header);

            var pills = BuildModulePills(card);
            Grid.SetRow(pills, 1);
            layout.Children.Add(pills);

            var footer = BuildModuleFooter(card, canDeploy, canClear, onOpen, onDeploy, onClear);
            Grid.SetRow(footer, 2);
            layout.Children.Add(footer);

            root.Child = layout;
            return root;
        }
        #endregion END Public

        #region BEGIN private helpers
        private static ContextMenu BuildModuleContextMenu(
            DcsLandingModuleCard card,
            bool canDeploy,
            bool canClear,
            bool canDelete,
            Action<Guid> onOpen,
            Action<Guid> onDeploy,
            Action<Guid> onClear,
            Action<Guid> onDelete)
        {
            var menu = new ContextMenu();

            var openItem = new MenuItem { Header = "Open workspace…" };
            openItem.Click += (_, _) => onOpen(card.ModuleId);
            menu.Items.Add(openItem);

            var deployItem = new MenuItem
            {
                Header = card.IsDeployed ? "Clear Module" : "Deploy Module",
                IsEnabled = card.IsDeployed ? canClear : canDeploy
            };
            deployItem.Click += (_, _) =>
            {
                if (card.IsDeployed) onClear(card.ModuleId);
                else onDeploy(card.ModuleId);
            };
            menu.Items.Add(deployItem);

            menu.Items.Add(new Separator());

            var deleteItem = new MenuItem
            {
                Header = "Delete module…",
                IsEnabled = canDelete
            };
            deleteItem.Click += (_, _) => onDelete(card.ModuleId);
            menu.Items.Add(deleteItem);

            return menu;
        }

        private static DockPanel BuildModuleHeader(DcsLandingModuleCard card)
        {
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };

            var badge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 2, 8, 2),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(8, 0, 0, 0)
            };
            var badgePanel = new StackPanel { Orientation = Orientation.Horizontal };
            if (card.IsDeployed || card.IsClearing)
            {
                var dot = new Ellipse
                {
                    Width = 6,
                    Height = 6,
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                dot.SetResourceReference(Shape.FillProperty, card.IsClearing ? "WarningAccentBrush" : "SuccessAccentBrush");
                badgePanel.Children.Add(dot);
            }

            var badgeText = new TextBlock
            {
                Text = card.StatusBadgeText,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            var (surfaceKey, textKey, borderKey) = card.IsClearing
                ? ("WarningSurfaceBrush", "WarningAccentBrush", "WarningAccentBrush")
                : card.IsDeployed
                    ? ("SuccessSurfaceBrush", "SuccessAccentBrush", "SuccessAccentBrush")
                    : ("BadgeBackgroundBrush", "SecondaryTextBrush", "BorderBrush");
            badge.SetResourceReference(Border.BackgroundProperty, surfaceKey);
            badge.SetResourceReference(Border.BorderBrushProperty, borderKey);
            badgeText.SetResourceReference(TextBlock.ForegroundProperty, textKey);
            badgePanel.Children.Add(badgeText);
            badge.Child = badgePanel;
            DockPanel.SetDock(badge, Dock.Right);
            header.Children.Add(badge);

            var titleStack = new StackPanel();
            var title = new TextBlock
            {
                Text = card.DisplayName,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
            var subtitle = new TextBlock
            {
                Text = card.DcsId,
                FontSize = 11,
                FontFamily = new FontFamily("Consolas"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0)
            };
            subtitle.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            titleStack.Children.Add(title);
            titleStack.Children.Add(subtitle);
            header.Children.Add(titleStack);
            return header;
        }

        private static WrapPanel BuildModulePills(DcsLandingModuleCard card)
        {
            var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            if (card.Controllers.Count == 0)
            {
                var none = new TextBlock { Text = "No physical controller profiles", FontSize = 11 };
                none.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                wrap.Children.Add(none);
                return wrap;
            }

            foreach (var pill in card.Controllers)
                wrap.Children.Add(CreateControllerPill(pill));
            return wrap;
        }

        private static Border BuildModuleFooter(
            DcsLandingModuleCard card,
            bool canDeploy,
            bool canClear,
            Action<Guid> onOpen,
            Action<Guid> onDeploy,
            Action<Guid> onClear)
        {
            var divider = new Border
            {
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(0, 10, 0, 0)
            };
            divider.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");

            var row = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(buttons, Dock.Right);

            var openButton = new Button
            {
                Content = "Open",
                Padding = new Thickness(10, 3, 10, 3),
                MinHeight = 26,
                Margin = new Thickness(8, 0, 6, 0)
            };
            openButton.Click += (_, e) =>
            {
                e.Handled = true;
                onOpen(card.ModuleId);
            };
            buttons.Children.Add(openButton);

            var actionButton = new Button
            {
                Content = card.IsDeployed ? "Clear" : "Deploy",
                Padding = new Thickness(10, 3, 10, 3),
                MinHeight = 26,
                IsEnabled = card.IsDeployed ? canClear : canDeploy
            };
            actionButton.Click += (_, e) =>
            {
                e.Handled = true;
                if (card.IsDeployed) onClear(card.ModuleId);
                else onDeploy(card.ModuleId);
            };
            buttons.Children.Add(actionButton);
            row.Children.Add(buttons);

            var summary = new TextBlock
            {
                Text = card.FooterSummary,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            summary.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            row.Children.Add(summary);

            divider.Child = row;
            return divider;
        }

        private static Border CreateControllerPill(DcsLandingControllerPill pill)
        {
            var border = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 6),
                BorderThickness = new Thickness(1),
                Opacity = pill.State == DcsLandingControllerState.Disconnected ? 0.72 : 1.0
            };

            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var dot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            var label = new TextBlock
            {
                Text = pill.BadgeLabel,
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center
            };

            switch (pill.State)
            {
                case DcsLandingControllerState.Connected:
                    border.SetResourceReference(Border.BackgroundProperty, "SuccessSurfaceBrush");
                    border.SetResourceReference(Border.BorderBrushProperty, "SuccessAccentBrush");
                    dot.SetResourceReference(Shape.FillProperty, "SuccessAccentBrush");
                    label.SetResourceReference(TextBlock.ForegroundProperty, "PrimaryTextBrush");
                    break;
                case DcsLandingControllerState.Conflict:
                    border.SetResourceReference(Border.BackgroundProperty, "ErrorSurfaceBrush");
                    border.SetResourceReference(Border.BorderBrushProperty, "ErrorAccentBrush");
                    dot.SetResourceReference(Shape.FillProperty, "ErrorAccentBrush");
                    label.SetResourceReference(TextBlock.ForegroundProperty, "ErrorAccentBrush");
                    label.FontWeight = FontWeights.SemiBold;
                    break;
                default:
                    border.SetResourceReference(Border.BackgroundProperty, "WindowBackgroundBrush");
                    border.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
                    dot.StrokeThickness = 1.2;
                    dot.SetResourceReference(Shape.StrokeProperty, "SecondaryTextBrush");
                    label.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
                    break;
            }

            content.Children.Add(dot);
            content.Children.Add(label);
            border.Child = content;
            return border;
        }
        #endregion END private helpers
    }
}
