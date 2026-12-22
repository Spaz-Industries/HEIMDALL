using System.Globalization;
using System.IO.Compression;
using System.Text;
using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Plans and executes atomic in-place deployment into existing MSFS 2020 wgs or Steam profile containers with automatic ZIP backup and restore.</summary>
    public sealed class Msfs2020ContainerDeployer
    {
        private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
        private const string MissingContainerGuidance =
            "No existing MSFS 2020 custom profile container found. Create or duplicate a custom profile for this controller inside MSFS 2020 first, close MSFS 2020, then re-run Deploy.";

        #region BEGIN Public
        /// <summary>Scans <paramref name="targetFolder"/> for existing MSFS 2020 profile files and matches each exported controller.</summary>
        public static GenericDeployPlan Plan(Msfs2020ProfileBackend backend, ProfileDocument profile, string targetFolder)
        {
            ArgumentNullException.ThrowIfNull(backend);
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentException.ThrowIfNullOrWhiteSpace(targetFolder);
            if (!Directory.Exists(targetFolder))
                throw new DirectoryNotFoundException("Target MSFS 2020 profile folder does not exist: " + targetFolder);

            var exportPlan = backend.Export(profile);
            if (exportPlan.Diagnostics.Any(d => d.IsError))
                throw new InvalidOperationException(exportPlan.Diagnostics.First(d => d.IsError).Message);

            var containers = ScanContainers(backend, targetFolder);
            var claimed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var matched = new List<GenericDeployMatch>();
            var unmatched = new List<GenericDeployUnmatched>();

            foreach (var xml in exportPlan.Files.Values)
            {
                var doc = new Msfs2020NativeDocument(xml);
                var normalizedGuid = NormalizeGuid(doc.DeviceGuid);
                var logicalId = "msfs:" + normalizedGuid;
                var candidate = FindBestContainer(containers, claimed, normalizedGuid, doc.DeviceName, doc.FriendlyName);
                if (candidate is { } found)
                {
                    claimed.Add(found.FilePath);
                    matched.Add(new(doc.DeviceName, logicalId, found.FilePath, found.FriendlyName, xml));
                }
                else
                {
                    unmatched.Add(new(doc.DeviceName, logicalId, MissingContainerGuidance));
                }
            }

            return new(targetFolder, matched, unmatched);
        }

        /// <summary>Creates a timestamped ZIP backup of every matched container file and writes updated XML payloads atomically.</summary>
        public static GenericDeployResult Execute(GenericDeployPlan plan, string backupRootFolder)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentException.ThrowIfNullOrWhiteSpace(backupRootFolder);
            if (plan.Matched.Count == 0)
                throw new InvalidOperationException("No matched MSFS 2020 profile containers to deploy.");

            Directory.CreateDirectory(backupRootFolder);
            var backupPath = CreateBackupZip(plan, backupRootFolder);
            var written = new List<string>(plan.Matched.Count);

            foreach (var match in plan.Matched)
            {
                WriteAtomic(match.TargetFilePath, match.XmlPayload);
                written.Add(match.TargetFilePath);
            }

            return new(backupPath, written);
        }

        /// <summary>Restores backed-up MSFS 2020 container files from <paramref name="backupZipPath"/> into <paramref name="targetFolder"/>.</summary>
        public static void Restore(string backupZipPath, string targetFolder)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(backupZipPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(targetFolder);
            if (!File.Exists(backupZipPath))
                throw new FileNotFoundException("Backup archive not found.", backupZipPath);
            if (!Directory.Exists(targetFolder))
                throw new DirectoryNotFoundException("Target MSFS 2020 folder not found: " + targetFolder);

            var rootFull = Path.GetFullPath(targetFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            using var archive = ZipFile.OpenRead(backupZipPath);
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                var destination = Path.GetFullPath(Path.Combine(targetFolder, entry.FullName));
                if (!destination.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Backup entry escapes the target folder: " + entry.FullName);
                var directory = Path.GetDirectoryName(destination);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                using var stream = entry.Open();
                using var reader = new StreamReader(stream, Encoding.UTF8);
                WriteAtomic(destination, reader.ReadToEnd());
            }
        }
        #endregion END Public

        #region BEGIN private helpers
        private static List<(string FilePath, string NormalizedGuid, string DeviceName, string FriendlyName)> ScanContainers(Msfs2020ProfileBackend backend, string targetFolder)
        {
            var result = new List<(string FilePath, string NormalizedGuid, string DeviceName, string FriendlyName)>();
            foreach (var file in backend.DiscoverProfileFiles(targetFolder))
            {
                try
                {
                    var text = ReadSharedText(file);
                    var doc = new Msfs2020NativeDocument(text);
                    result.Add((file, NormalizeGuid(doc.DeviceGuid), doc.DeviceName, doc.FriendlyName));
                }
                catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    // Skip unreadable or non-profile files.
                }
            }
            return result;
        }

        private static (string FilePath, string NormalizedGuid, string DeviceName, string FriendlyName)? FindBestContainer(
            List<(string FilePath, string NormalizedGuid, string DeviceName, string FriendlyName)> containers,
            HashSet<string> claimed,
            string normalizedGuid,
            string deviceName,
            string friendlyName)
        {
            var available = containers.Where(c => !claimed.Contains(c.FilePath)).ToArray();
            foreach (var c in available)
                if (c.NormalizedGuid == normalizedGuid && string.Equals(c.FriendlyName, friendlyName, StringComparison.OrdinalIgnoreCase)) return c;
            foreach (var c in available)
                if (c.NormalizedGuid == normalizedGuid) return c;
            foreach (var c in available)
                if (string.Equals(c.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return c;
            return null;
        }

        private static string CreateBackupZip(GenericDeployPlan plan, string backupRootFolder)
        {
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            var backupPath = Path.Combine(backupRootFolder, $"msfs2020-backup-{stamp}.zip");
            var suffix = 2;
            while (File.Exists(backupPath))
                backupPath = Path.Combine(backupRootFolder, $"msfs2020-backup-{stamp}-{suffix++}.zip");

            using var archive = ZipFile.Open(backupPath, ZipArchiveMode.Create);
            foreach (var match in plan.Matched)
            {
                var relative = Path.GetRelativePath(plan.TargetFolder, match.TargetFilePath).Replace('\\', '/');
                var entry = archive.CreateEntry(relative, CompressionLevel.Optimal);
                using var writer = new StreamWriter(entry.Open(), Utf8NoBom);
                writer.Write(ReadSharedText(match.TargetFilePath));
            }
            return backupPath;
        }

        private static void WriteAtomic(string destinationPath, string content)
        {
            var tempPath = destinationPath + ".heimdall.tmp";
            File.WriteAllText(tempPath, content, Utf8NoBom);
            File.Move(tempPath, destinationPath, overwrite: true);
        }

        private static string NormalizeGuid(string guid) => guid.Trim().Trim('{', '}').ToLowerInvariant();

        private static string ReadSharedText(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        #endregion END private helpers
    }
}
