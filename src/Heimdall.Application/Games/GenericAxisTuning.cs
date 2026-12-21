namespace Heimdall.Application.Games
{
    /// <summary>Sim-agnostic per-axis response curve settings for generic simulator workspaces.</summary>
    public sealed record GenericAxisTuning(
        string AxisName,
        double Sensitivity,
        double SensitivityMinus,
        double Neutral,
        double DeadZone,
        double OutDeadZone,
        double ResponseRate);
}
