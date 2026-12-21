using System.Globalization;

namespace Heimdall.Msfs2020
{
    /// <summary>Maps captured MSFS 2020 numeric keycodes to canonical DirectInput keys and back without guessing unknown codes.</summary>
    public static class Msfs2020InputCodec
    {
        #region BEGIN Public
        /// <summary>Converts an MSFS 2020 numeric keycode and Information label into a canonical DirectInput control key.</summary>
        public static string ToCanonicalKey(int code, string information)
        {
            if (code is >= 0 and <= 255) return "JOY_BTN" + (code + 1).ToString(CultureInfo.InvariantCulture);
            return code switch
            {
                256 => "JOY_BTN_POV1_U",
                257 => "JOY_BTN_POV1_R",
                258 => "JOY_BTN_POV1_D",
                259 => "JOY_BTN_POV1_L",
                1026 => "JOY_X",
                1042 => "JOY_Y",
                1058 => "JOY_Z",
                1074 => "JOY_RX",
                1090 => "JOY_RY",
                1106 => "JOY_RZ",
                1122 => "JOY_SLIDER1",
                1138 => "JOY_SLIDER2",
                _ => string.IsNullOrWhiteSpace(information)
                    ? "MSFS_KEY_" + code.ToString(CultureInfo.InvariantCulture)
                    : information.Trim()
            };
        }

        /// <summary>Gets whether an MSFS 2020 binding key represents an analog axis.</summary>
        public static bool IsAxis(int code, int flag) => flag == 4 || code is 1026 or 1042 or 1058 or 1074 or 1090 or 1106 or 1122 or 1138;

        /// <summary>Attempts to convert a canonical DirectInput key back to an MSFS 2020 numeric keycode and Information label.</summary>
        public static bool TryFromCanonicalKey(string canonicalKey, out int code, out string information)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(canonicalKey);
            if (canonicalKey.StartsWith("JOY_BTN", StringComparison.Ordinal)
                && int.TryParse(canonicalKey["JOY_BTN".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var button)
                && button is >= 1 and <= 256)
            {
                code = button - 1;
                information = "Joystick Button " + button.ToString(CultureInfo.InvariantCulture);
                return true;
            }
            (code, information) = canonicalKey switch
            {
                "JOY_BTN_POV1_U" => (256, "Joystick Pov Up"),
                "JOY_BTN_POV1_R" => (257, "Joystick Pov Right"),
                "JOY_BTN_POV1_D" => (258, "Joystick Pov Down"),
                "JOY_BTN_POV1_L" => (259, "Joystick Pov Left"),
                "JOY_X" => (1026, "Joystick L-Axis X "),
                "JOY_Y" => (1042, "Joystick L-Axis Y "),
                "JOY_Z" => (1058, "Joystick L-Axis Z "),
                "JOY_RX" => (1074, "Joystick R-Axis X "),
                "JOY_RY" => (1090, "Joystick R-Axis Y "),
                "JOY_RZ" => (1106, "Joystick R-Axis Z "),
                "JOY_SLIDER1" => (1122, "Joystick Slider X "),
                "JOY_SLIDER2" => (1138, "Joystick Slider Y "),
                _ => (-1, "")
            };
            return code >= 0;
        }
        #endregion END Public
    }
}
