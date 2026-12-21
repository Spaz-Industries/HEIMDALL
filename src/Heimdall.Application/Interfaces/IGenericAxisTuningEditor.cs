using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Optional backend capability enabling per-axis sensitivity and deadzone editing in generic simulator workspaces.</summary>
    public interface IGenericAxisTuningEditor
    {
        #region BEGIN Public
        /// <summary>Reads all captured axis tuning curves from <paramref name="profile"/>.</summary>
        IReadOnlyList<GenericAxisTuning> ReadAxisTuning(ProfileDocument profile);

        /// <summary>Creates a validated native edit updating or adding one axis tuning curve.</summary>
        ISimNativeEdit CreateAxisTuningEdit(GenericAxisTuning tuning);
        #endregion END Public
    }
}
