namespace Heimdall.Application.Games
{
    /// <summary>Live input event transition filter matching DCS input testing.</summary>
    public enum InputTestEventKind
    {
        /// <summary>Show both button press and release events.</summary>
        Both,
        /// <summary>Show only button press events.</summary>
        Press,
        /// <summary>Show only button release events.</summary>
        Release
    }
}
