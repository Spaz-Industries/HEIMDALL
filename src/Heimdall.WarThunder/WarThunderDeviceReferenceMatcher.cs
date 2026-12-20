using Heimdall.Application;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.WarThunder
{
    /// <summary>Matches saved VID/PID evidence only; selecting a unique instance remains an explicit user operation.</summary>
    public sealed class WarThunderDeviceReferenceMatcher : ISimDeviceReferenceMatcher
    {
        #region BEGIN Public
        /// <summary>Compares captured VID/PID with authoritative native product evidence.</summary>
        public bool Matches(PhysicalDeviceIdentity reference, DetectedDcsDevice observed)
        {
            ArgumentNullException.ThrowIfNull(reference); ArgumentNullException.ThrowIfNull(observed);
            return DirectInputProductIdentity.TryGetVidPid(observed.ProductGuid, out var vendorId, out var productId)
                && reference.VendorId == vendorId && reference.ProductId == productId;
        }
        #endregion END Public
    }
}
