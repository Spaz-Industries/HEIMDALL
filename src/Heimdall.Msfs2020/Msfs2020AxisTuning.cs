namespace Heimdall.Msfs2020
{
    /// <summary>Captured MSFS 2020 per-axis sensitivity and deadzone tuning preserved verbatim across edits.</summary>
    public sealed record Msfs2020AxisTuning(
        string AxisName,
        string Sensitivity,
        string SensitivityMinus,
        string Neutral,
        string DeadZone,
        string OutDeadZone,
        string ResponseRate);
}
