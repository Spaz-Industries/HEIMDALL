namespace Heimdall.Application.Games
{
    /// <summary>Event category filter for live DirectInput testing logs.</summary>
    public enum InputTestEventKind
    {
        /// <summary>Show both button/POV and axis events.</summary>
        Both,
        /// <summary>Show only button and POV hat events.</summary>
        Buttons,
        /// <summary>Show only analog axis events.</summary>
        Axes
    }
}
