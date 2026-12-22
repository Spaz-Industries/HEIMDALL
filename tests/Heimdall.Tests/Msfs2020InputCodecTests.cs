using Heimdall.Msfs2020;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies MSFS 2020 keycode codec round-trips for buttons, POV hats, axes, and unknown inputs.</summary>
    public sealed class Msfs2020InputCodecTests
    {
        #region BEGIN Public
        /// <summary>Known POV and axis codes round-trip cleanly between MSFS numeric keycodes and canonical DirectInput keys.</summary>
        [Theory]
        [InlineData(0, "JOY_BTN1", false)]
        [InlineData(255, "JOY_BTN256", false)]
        [InlineData(256, "JOY_BTN_POV1_U", false)]
        [InlineData(257, "JOY_BTN_POV1_R", false)]
        [InlineData(258, "JOY_BTN_POV1_D", false)]
        [InlineData(259, "JOY_BTN_POV1_L", false)]
        [InlineData(1026, "JOY_X", true)]
        [InlineData(1042, "JOY_Y", true)]
        [InlineData(1058, "JOY_Z", true)]
        [InlineData(1074, "JOY_RX", true)]
        [InlineData(1090, "JOY_RY", true)]
        [InlineData(1106, "JOY_RZ", true)]
        [InlineData(1122, "JOY_SLIDER1", true)]
        [InlineData(1138, "JOY_SLIDER2", true)]
        public void Msfs2020InputCodec_round_trips_buttons_pov_and_axes(int code, string canonical, bool isAxis)
        {
            Assert.Equal(canonical, Msfs2020InputCodec.ToCanonicalKey(code, ""));
            Assert.Equal(isAxis, Msfs2020InputCodec.IsAxis(code, 0));
            Assert.True(Msfs2020InputCodec.TryFromCanonicalKey(canonical, out var roundTrippedCode, out var info));
            Assert.Equal(code, roundTrippedCode);
            Assert.False(string.IsNullOrWhiteSpace(info));
        }

        /// <summary>Unknown codes preserve Information text or fall back to MSFS_KEY_*, and invalid canonical keys return false.</summary>
        [Fact]
        public void Msfs2020InputCodec_handles_unknown_codes_and_invalid_canonical_keys()
        {
            Assert.Equal("Custom Key", Msfs2020InputCodec.ToCanonicalKey(9999, "  Custom Key  "));
            Assert.Equal("MSFS_KEY_9999", Msfs2020InputCodec.ToCanonicalKey(9999, " "));
            Assert.True(Msfs2020InputCodec.IsAxis(0, 4));

            Assert.False(Msfs2020InputCodec.TryFromCanonicalKey("JOY_BTN0", out var code0, out _));
            Assert.Equal(-1, code0);
            Assert.False(Msfs2020InputCodec.TryFromCanonicalKey("JOY_BTN257", out _, out _));
            Assert.False(Msfs2020InputCodec.TryFromCanonicalKey("UNKNOWN_KEY", out _, out _));
        }
        #endregion END Public
    }
}
