using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Tests
{
    /// <summary>Minimal command catalog used by <see cref="StubProfileBackend"/>.</summary>
    public sealed class StubCommandCatalog(string simId, IReadOnlyList<SimCommand> commands) : CommandCatalogBase
    {
        #region BEGIN Public
        /// <inheritdoc/>
        public override string SimId => simId;
        /// <inheritdoc/>
        public override IReadOnlyList<SimCommand> Commands => commands;
        #endregion END Public
    }
}
