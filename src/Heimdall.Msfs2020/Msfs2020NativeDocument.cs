using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Heimdall.Msfs2020
{
    /// <summary>Lossless XML-fragment parser and editor for Microsoft Flight Simulator 2020 controller profiles.</summary>
    public sealed class Msfs2020NativeDocument
    {
        private readonly List<XNode> _nodes;
        private readonly XElement _device;

        /// <summary>Parses a captured MSFS 2020 XML fragment containing Version, FriendlyName, and Device elements.</summary>
        public Msfs2020NativeDocument(string xml)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(xml);
            _nodes = ParseFragment(xml);
            var elements = _nodes.OfType<XElement>().ToArray();
            var version = elements.FirstOrDefault(e => e.Name.LocalName == "Version")
                ?? throw new InvalidDataException("MSFS 2020 profile is missing <Version>.");
            var friendlyName = elements.FirstOrDefault(e => e.Name.LocalName == "FriendlyName");
            _device = elements.FirstOrDefault(e => e.Name.LocalName == "Device")
                ?? throw new InvalidDataException("MSFS 2020 profile is missing <Device>.");

            Version = (string?)version.Attribute("Num") ?? "";
            DeviceName = RequiredAttribute(_device, "DeviceName");
            FriendlyName = string.IsNullOrWhiteSpace(friendlyName?.Value) ? DeviceName : friendlyName.Value.Trim();
            DeviceGuid = RequiredAttribute(_device, "GUID");
            ProductId = (string?)_device.Attribute("ProductID") ?? "";
            CompositeId = (string?)_device.Attribute("CompositeID") ?? "";
            Axes = ReadAxes(_device);
            Bindings = ReadBindings(_device);
            RawXml = xml;
        }

        #region BEGIN Public
        /// <summary>Gets the MSFS schema version number.</summary>
        public string Version { get; }
        /// <summary>Gets the user-visible profile name from FriendlyName.</summary>
        public string FriendlyName { get; }
        /// <summary>Gets the captured DirectInput DeviceName attribute.</summary>
        public string DeviceName { get; }
        /// <summary>Gets the captured DirectInput instance GUID attribute.</summary>
        public string DeviceGuid { get; }
        /// <summary>Gets the captured decimal ProductID attribute.</summary>
        public string ProductId { get; }
        /// <summary>Gets the captured CompositeID attribute.</summary>
        public string CompositeId { get; }
        /// <summary>Gets the original unmodified XML text.</summary>
        public string RawXml { get; }
        /// <summary>Gets all captured per-axis tuning entries.</summary>
        public IReadOnlyList<Msfs2020AxisTuning> Axes { get; }
        /// <summary>Gets all captured Primary and Secondary action bindings.</summary>
        public IReadOnlyList<Msfs2020ActionBinding> Bindings { get; }

        /// <summary>Returns updated XML with the specified action slot rebound to <paramref name="keys"/>, preserving all other elements verbatim.</summary>
        public string Rebind(string contextName, string actionName, string slot, IReadOnlyList<Msfs2020BindingKey> keys, int flag = 2)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(contextName);
            ArgumentException.ThrowIfNullOrWhiteSpace(actionName);
            if (slot is not ("Primary" or "Secondary"))
                throw new ArgumentException("MSFS 2020 slot must be Primary or Secondary.", nameof(slot));
            ArgumentNullException.ThrowIfNull(keys);
            if (keys.Count == 0) throw new ArgumentException("At least one binding key is required.", nameof(keys));

            var cloned = ParseFragment(RawXml);
            var device = cloned.OfType<XElement>().First(e => e.Name.LocalName == "Device");
            var context = device.Elements("Context").FirstOrDefault(e => (string?)e.Attribute("ContextName") == contextName);
            if (context is null)
            {
                context = new XElement("Context", new XAttribute("ContextName", contextName));
                device.Add(context);
            }
            var action = context.Elements("Action").FirstOrDefault(e => (string?)e.Attribute("ActionName") == actionName);
            if (action is null)
            {
                action = new XElement("Action", new XAttribute("ActionName", actionName), new XAttribute("Flag", flag.ToString(CultureInfo.InvariantCulture)));
                context.Add(action);
            }
            var slotElement = action.Element(slot);
            if (slotElement is null)
            {
                slotElement = new XElement(slot);
                action.Add(slotElement);
            }
            slotElement.RemoveNodes();
            foreach (var key in keys)
                slotElement.Add(new XElement("KEY", new XAttribute("Information", key.Information), key.Code.ToString(CultureInfo.InvariantCulture)));
            return SerializeFragment(cloned);
        }

        /// <summary>Returns updated XML with the specified action slot removed while keeping all other bindings and tuning untouched.</summary>
        public string Clear(string contextName, string actionName, string slot)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(contextName);
            ArgumentException.ThrowIfNullOrWhiteSpace(actionName);
            if (slot is not ("Primary" or "Secondary"))
                throw new ArgumentException("MSFS 2020 slot must be Primary or Secondary.", nameof(slot));

            var cloned = ParseFragment(RawXml);
            var device = cloned.OfType<XElement>().First(e => e.Name.LocalName == "Device");
            var context = device.Elements("Context").FirstOrDefault(e => (string?)e.Attribute("ContextName") == contextName);
            var action = context?.Elements("Action").FirstOrDefault(e => (string?)e.Attribute("ActionName") == actionName);
            action?.Element(slot)?.Remove();
            if (action is not null && !action.HasElements) action.Remove();
            if (context is not null && !context.HasElements) context.Remove();
            return SerializeFragment(cloned);
        }

        /// <summary>Returns updated XML with one axis curve updated or added inside &lt;Axes&gt; while preserving MSFS attribute spelling and all bindings.</summary>
        public string SetAxisTuning(Msfs2020AxisTuning tuning)
        {
            ArgumentNullException.ThrowIfNull(tuning);
            ArgumentException.ThrowIfNullOrWhiteSpace(tuning.AxisName);

            var cloned = ParseFragment(RawXml);
            var device = cloned.OfType<XElement>().First(e => e.Name.LocalName == "Device");
            var axes = device.Element("Axes");
            if (axes is null)
            {
                axes = new XElement("Axes");
                device.AddFirst(axes);
            }
            var axis = axes.Elements("Axis").FirstOrDefault(e => string.Equals((string?)e.Attribute("AxisName"), tuning.AxisName, StringComparison.OrdinalIgnoreCase));
            if (axis is null)
            {
                axis = new XElement("Axis", new XAttribute("AxisName", tuning.AxisName));
                axes.Add(axis);
            }
            axis.SetAttributeValue("AxisSensitivy", tuning.Sensitivity);
            axis.SetAttributeValue("AxisSensitivyMinus", tuning.SensitivityMinus);
            axis.SetAttributeValue("AxisNeutral", tuning.Neutral);
            axis.SetAttributeValue("AxisDeadZone", tuning.DeadZone);
            axis.SetAttributeValue("AxisOutDeadZone", tuning.OutDeadZone);
            axis.SetAttributeValue("AxisResponseRate", tuning.ResponseRate);
            return SerializeFragment(cloned);
        }
        /// <summary>Creates a valid blank MSFS 2020 controller XML fragment for a newly added DirectInput controller.</summary>
        public static string CreateBlank(string deviceName, string deviceGuid, string productId, string friendlyName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(deviceName);
            ArgumentException.ThrowIfNullOrWhiteSpace(deviceGuid);
            var safeFriendly = string.IsNullOrWhiteSpace(friendlyName) ? deviceName.Trim() : friendlyName.Trim();
            var nodes = new List<XNode>
            {
                new XElement("Version", new XAttribute("Num", "3134")),
                new XElement("FriendlyName", new XAttribute("PlatformAvailability", "15"), safeFriendly),
                new XElement("Device",
                    new XAttribute("DeviceName", deviceName.Trim()),
                    new XAttribute("GUID", deviceGuid.Trim()),
                    new XAttribute("ProductID", string.IsNullOrWhiteSpace(productId) ? "0" : productId.Trim()),
                    new XAttribute("CompositeID", "0"))
            };
            return SerializeFragment(nodes);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static List<XNode> ParseFragment(string xml)
        {
            var settings = new XmlReaderSettings
            {
                ConformanceLevel = ConformanceLevel.Fragment,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 4 * 1024 * 1024,
                IgnoreWhitespace = true
            };
            var nodes = new List<XNode>();
            try
            {
                using var reader = XmlReader.Create(new StringReader(xml), settings);
                reader.MoveToContent();
                while (!reader.EOF)
                {
                    if (reader.NodeType == XmlNodeType.Element)
                        nodes.Add(XNode.ReadFrom(reader));
                    else
                        reader.Read();
                }
            }
            catch (XmlException error) { throw new InvalidDataException("Invalid MSFS 2020 profile XML.", error); }
            return nodes;
        }

        private static string SerializeFragment(IEnumerable<XNode> nodes)
        {
            var builder = new StringBuilder();
            builder.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            var settings = new XmlWriterSettings
            {
                ConformanceLevel = ConformanceLevel.Fragment,
                Indent = true,
                IndentChars = "\t",
                OmitXmlDeclaration = true,
                NewLineChars = "\n"
            };
            using (var writer = XmlWriter.Create(builder, settings))
            {
                foreach (var node in nodes)
                {
                    node.WriteTo(writer);
                    writer.Flush();
                    builder.Append('\n');
                }
            }
            return builder.ToString();
        }

        private static string RequiredAttribute(XElement element, string name)
        {
            var value = (string?)element.Attribute(name);
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidDataException($"MSFS 2020 <{element.Name.LocalName}> is missing required attribute '{name}'.");
            return value;
        }

        private static Msfs2020AxisTuning[] ReadAxes(XElement device)
        {
            var axes = device.Element("Axes");
            if (axes is null) return [];
            return axes.Elements("Axis").Select(axis => new Msfs2020AxisTuning(
                (string?)axis.Attribute("AxisName") ?? "",
                (string?)axis.Attribute("AxisSensitivy") ?? "",
                (string?)axis.Attribute("AxisSensitivyMinus") ?? "",
                (string?)axis.Attribute("AxisNeutral") ?? "",
                (string?)axis.Attribute("AxisDeadZone") ?? "",
                (string?)axis.Attribute("AxisOutDeadZone") ?? "",
                (string?)axis.Attribute("AxisResponseRate") ?? "")).ToArray();
        }

        private static List<Msfs2020ActionBinding> ReadBindings(XElement device)
        {
            var result = new List<Msfs2020ActionBinding>();
            foreach (var context in device.Elements("Context"))
            {
                var contextName = (string?)context.Attribute("ContextName") ?? "";
                foreach (var action in context.Elements("Action"))
                {
                    var actionName = (string?)action.Attribute("ActionName") ?? "";
                    var flag = int.TryParse((string?)action.Attribute("Flag"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedFlag) ? parsedFlag : 2;
                    AddSlot(result, contextName, actionName, flag, action.Element("Primary"), "Primary");
                    AddSlot(result, contextName, actionName, flag, action.Element("Secondary"), "Secondary");
                }
            }
            return result;
        }

        private static void AddSlot(List<Msfs2020ActionBinding> result, string contextName, string actionName, int flag, XElement? slotElement, string slotName)
        {
            if (slotElement is null) return;
            var keys = new List<Msfs2020BindingKey>();
            foreach (var key in slotElement.Elements("KEY"))
            {
                if (!int.TryParse(key.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
                    throw new InvalidDataException($"Invalid MSFS 2020 keycode '{key.Value}' on {actionName}.");
                keys.Add(new(code, (string?)key.Attribute("Information") ?? ""));
            }
            if (keys.Count > 0) result.Add(new(contextName, actionName, flag, slotName, keys));
        }
        #endregion END private helpers
    }
}
