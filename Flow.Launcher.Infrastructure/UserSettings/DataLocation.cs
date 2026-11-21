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
            // Portable mode was explicitly disabled on this installation.
            if (File.Exists(Path.Combine(PortableDataPath, DeletionIndicatorFile)))
                return false;

            if (Directory.Exists(PortableDataPath))
                return true;

            // Velopack portable bundles ship a .portable marker next to current/.
            // Older Squirrel portable packages already contain a UserData folder.
            return File.Exists(Path.Combine(Constant.ApplicationDirectory, VelopackPortableMarker))
                   || File.Exists(Path.Combine(Constant.ProgramDirectory, VelopackPortableMarker));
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
