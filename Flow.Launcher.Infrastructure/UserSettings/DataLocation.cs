using System;
using System.IO;

namespace Flow.Launcher.Infrastructure.UserSettings
{
    public static class DataLocation
    {
        public const string PortableFolderName = "UserData";
        public const string DeletionIndicatorFile = ".dead";

        /// <summary>
        /// Marker file that <c>vpk</c> places next to the <c>current</c> directory in
        /// portable bundles. It identifies portable packages without relying on the
        /// install path, so Scoop/custom installs keep using roaming data.
        /// </summary>
        private const string VelopackPortableMarker = ".portable";
        private const string RoamingOverride = ".flow-roaming";

        public static readonly string PortableDataPath = Path.Combine(Constant.ProgramDirectory, PortableFolderName);

        public static readonly string RoamingDataPath =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FlowLauncher");

        static DataLocation()
        {
            CacheDirectory = Path.Combine(DataDirectory(), Constant.Cache);
            SettingsDirectory = Path.Combine(DataDirectory(), Constant.Settings);
            PluginsDirectory = Path.Combine(DataDirectory(), Constant.Plugins);
            ThemesDirectory = Path.Combine(DataDirectory(), Constant.Themes);
            PluginSettingsDirectory = Path.Combine(SettingsDirectory, Constant.Plugins);
            PluginCacheDirectory = Path.Combine(DataDirectory(), Constant.Cache, Constant.Plugins);
            PluginEnvironmentsPath = Path.Combine(DataDirectory(), PluginEnvironments);
        }

        public static string DataDirectory()
        {
            if (PortableDataLocationInUse())
                return PortableDataPath;

            return RoamingDataPath;
        }

        public static bool PortableDataLocationInUse()
        {
            return IsPortableDataLocation(Constant.ProgramDirectory, Constant.ApplicationDirectory);
        }

        internal static bool IsPortableDataLocation(string programDirectory, string applicationDirectory)
        {
            var userData = Path.Combine(programDirectory, PortableFolderName);
            if (File.Exists(Path.Combine(userData, DeletionIndicatorFile)))
                return false;

            if (Directory.Exists(userData))
                return true;

            // The package marker describes the installation. An explicit switch
            // to roaming must survive both UserData cleanup and replacing current/.
            var overridePath = GetRoamingOverridePath(programDirectory, applicationDirectory);
            return overridePath != null && !File.Exists(overridePath);
        }

        private static string GetRoamingOverridePath(string programDirectory, string applicationDirectory)
        {
            if (File.Exists(Path.Combine(applicationDirectory, VelopackPortableMarker)))
                return Path.Combine(applicationDirectory, RoamingOverride);
            if (File.Exists(Path.Combine(programDirectory, VelopackPortableMarker)))
                return Path.Combine(programDirectory, RoamingOverride);
            return null;
        }

        internal static void SetRoamingOverride(string programDirectory, string applicationDirectory, bool enabled)
        {
            var path = GetRoamingOverridePath(programDirectory, applicationDirectory);
            if (path == null)
                return;

            if (enabled)
                File.WriteAllText(path, string.Empty);
            else
                File.Delete(path);
        }

        public static string VersionLogDirectory => Path.Combine(LogDirectory, Constant.Version);
        public static string LogDirectory => Path.Combine(DataDirectory(), Constant.Logs);

        public static readonly string CacheDirectory;
        public static readonly string SettingsDirectory;
        public static readonly string PluginsDirectory;
        public static readonly string ThemesDirectory;

        public static readonly string PluginSettingsDirectory;
        public static readonly string PluginCacheDirectory;

        public const string PythonEnvironmentName = "Python";
        public const string NodeEnvironmentName = "Node.js";
        public const string PluginEnvironments = "Environments";
        public const string PluginDeleteFile = "NeedDelete.txt";
        public static readonly string PluginEnvironmentsPath;
    }
}
