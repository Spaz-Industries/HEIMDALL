using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Heimdall.Application;

namespace Heimdall.App.Games
{
    /// <summary>Applies the shared callout palette and distinguishes editor hints from assigned commands.</summary>
    internal static class CalloutTextAppearance
    {
        #region BEGIN Public
        /// <summary>Applies semantic text ink and dimness without changing assignment data or callout outlines.</summary>
        internal static void Apply(TextBlock text, bool assigned, string assignedColor = KneeboardStateColors.Base)
        {
            text.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
                assigned ? assignedColor : KneeboardStateColors.Unassigned));
            text.Opacity = KneeboardStateColors.TextOpacity * (assigned ? 1 : KneeboardStateColors.UnassignedOpacity);
            text.FontStyle = assigned ? FontStyles.Normal : FontStyles.Italic;
            if (!assigned) text.Effect = null;
        }
        #endregion END Public
    }
}
