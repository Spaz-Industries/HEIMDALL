namespace Heimdall.Application.Games
{
    /// <summary>Maps canonical DirectInput axis keys to simulator axis-curve names.</summary>
    public static class GenericAxisKeyMapper
    {
        #region BEGIN Public
        /// <summary>Converts a canonical axis key (such as JOY_X or JOY_SLIDER1) to a curve axis name (X, Slider X).</summary>
        public static string ToCurveAxisName(string canonicalAxisKey) => canonicalAxisKey switch
        {
            "JOY_X" => "X",
            "JOY_Y" => "Y",
            "JOY_Z" => "Z",
            "JOY_RX" => "RX",
            "JOY_RY" => "RY",
            "JOY_RZ" => "RZ",
            "JOY_SLIDER1" => "Slider X",
            "JOY_SLIDER2" => "Slider Y",
            _ => canonicalAxisKey
        };
        #endregion END Public
    }
}
