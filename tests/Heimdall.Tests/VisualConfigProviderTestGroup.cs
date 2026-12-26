using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Serializes tests that mutate or depend on the process-wide <see cref="Heimdall.Application.VisualConfig.HeimdallVisualConfigLoader.SetActiveProvider"/> state.</summary>
    [CollectionDefinition("VisualConfigProvider", DisableParallelization = true)]
    public sealed class VisualConfigProviderTestGroup
    {
    }
}
