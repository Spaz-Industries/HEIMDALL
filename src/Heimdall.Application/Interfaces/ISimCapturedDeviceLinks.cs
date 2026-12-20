using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Opts an adapter into explicit physical links where native slots cannot prove product or instance identity.</summary>
    public interface ISimCapturedDeviceLinks : ISimCapturedDeviceLinkValidator
    {
        #region BEGIN Public
        /// <summary>Remove only unreferenced captured slots.</summary>
        ProfileDocument RemoveUnusedCapturedDevice(ProfileDocument profile, string logicalDeviceId);
        /// <summary>Clears all captured joystick binding records on one slot.</summary>
        int CountCapturedAssignments(ProfileDocument profile, string logicalDeviceId);
        ProfileDocument ClearCapturedAssignments(ProfileDocument profile, string logicalDeviceId);
        /// <summary>Clears a single native joystick binding record.</summary>
        ProfileDocument ClearCapturedRecord(ProfileDocument profile, string recordId);
        /// <summary>Gets logical device IDs in ascending native slot order.</summary>
        IReadOnlyList<string> OrderedCapturedSlotIds(ProfileDocument profile);
        /// <summary>Formats the logical device identifier for a one-based native slot index.</summary>
        string CapturedSlotId(int oneBasedSlot);
        /// <summary>Renumbers all declared native slots and matching input references.</summary>
        ProfileDocument ReorderCapturedSlots(ProfileDocument profile, IReadOnlyList<string> order);
        #endregion END Public
    }
}
