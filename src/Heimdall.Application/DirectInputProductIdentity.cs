using System.Globalization;

namespace Heimdall.Application
{
    /// <summary>Extracts verified DirectInput USB vendor and product identifiers from standard PIDVID product GUIDs.</summary>
    public static class DirectInputProductIdentity
    {
        private const string PidVidSuffix = "504944564944";
        #region BEGIN Public
        /// <summary>Attempts to parse nonzero DirectInput VID and PID values from a product GUID.</summary>
        public static bool TryGetVidPid(Guid productGuid, out int vendorId, out int productId)
        {
            if (!productGuid.ToString("D").EndsWith(PidVidSuffix, StringComparison.OrdinalIgnoreCase))
            {
                vendorId = 0;
                productId = 0;
                return false;
            }
            var bytes = productGuid.ToByteArray();
            vendorId = bytes[0] | (bytes[1] << 8);
            productId = bytes[2] | (bytes[3] << 8);
            if (vendorId == 0 || productId == 0)
            {
                vendorId = 0;
                productId = 0;
                return false;
            }
            return true;
        }
        /// <summary>Formats nonzero VID/PID as uppercase hex using the supplied separator (for example "" or ":").</summary>
        public static string? FormatHex(Guid productGuid, string separator = "") =>
            TryGetVidPid(productGuid, out var vendor, out var product)
                ? vendor.ToString("X4", CultureInfo.InvariantCulture) + separator + product.ToString("X4", CultureInfo.InvariantCulture)
                : null;
        #endregion END Public
    }
}
