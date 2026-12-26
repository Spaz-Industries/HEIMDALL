using Heimdall.Application;
using Heimdall.Application.Interfaces;

namespace Heimdall.Tests
{
    /// <summary>Per-module test payload builder for multi-module Fly Now! tests.</summary>
    internal sealed class MultiModuleFlyNowPayloadBuilder : IDcsFlyNowPayloadBuilder
    {
        private readonly Dictionary<Guid, (string Name, Dictionary<string, byte[]> Files)> _payloads = new();

        #region BEGIN Public
        /// <summary>Registers a deterministic payload for one module identity.</summary>
        public void SetPayload(Guid moduleId, string name, Dictionary<string, byte[]> files) =>
            _payloads[moduleId] = (name, files);

        /// <inheritdoc/>
        public Task<DcsFlyNowPayload> BuildAsync(Guid moduleId, CancellationToken ct = default)
        {
            var entry = _payloads[moduleId];
            return Task.FromResult(new DcsFlyNowPayload(entry.Name, entry.Files));
        }
        #endregion END Public
    }
}
