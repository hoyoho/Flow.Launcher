using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Flow.Launcher.Core.Configuration;
using Flow.Launcher.Infrastructure.Logger;
using Flow.Launcher.Infrastructure.UserSettings;
using Flow.Launcher.Plugin;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace Flow.Launcher.Core
{
    public class Updater
    {
        public string GitHubRepository { get; init; }

        private static readonly string ClassName = nameof(Updater);

        private readonly IPublicAPI _api;

        public Updater(IPublicAPI publicAPI, string gitHubRepository)
        {
            _api = publicAPI;
            GitHubRepository = gitHubRepository;
        }

        private SemaphoreSlim UpdateLock { get; } = new SemaphoreSlim(1);

        public async Task UpdateAppAsync(bool silentUpdate = true)
        {
            await UpdateLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!silentUpdate)
                    _api.ShowMsg(Localize.pleaseWait(),
                        Localize.update_flowlauncher_update_check());

                var updateManager = new UpdateManager(new GithubSource(GitHubRepository, null, false));

                var newUpdateInfo = await updateManager.CheckForUpdatesAsync().ConfigureAwait(false);

                if (newUpdateInfo == null)
                {
                    if (!silentUpdate)
                        _api.ShowMsgBox(Localize.update_flowlauncher_already_on_latest());
                    return;
                }

                var newRelease = newUpdateInfo.TargetFullRelease;

                _api.LogInfo(ClassName, $"Future Release <{Formatted(newRelease)}>");

                if (!silentUpdate)
                    _api.ShowMsg(Localize.update_flowlauncher_update_found(),
                        Localize.update_flowlauncher_updating());

                await updateManager.DownloadUpdatesAsync(newUpdateInfo).ConfigureAwait(false);

                var newVersionTips = NewVersionTips(newRelease.Version.ToNormalizedString());
                var restartNow = _api.ShowMsgBox(newVersionTips, Localize.update_flowlauncher_new_update(),
                    MessageBoxButton.YesNo) == MessageBoxResult.Yes;

                if (DataLocation.PortableDataLocationInUse())
                {
                    var root = CurrentLocator().RootAppDir!;
                    if (!restartNow)
                    {
                        // The running application can still change its profile. Take
                        // the snapshot on the next launch, before settings are loaded.
                        PortableData.DeferUpdate(root, newRelease.Version.ToNormalizedString());
                        return;
                    }

                    PortableData.CancelDeferredUpdate(root);
                    if (!TryStagePortableData(root))
                        return;
                }

                _api.LogInfo(ClassName, $"Applying update: {newVersionTips}");
                if (restartNow)
                {
                    updateManager.ApplyUpdatesAndRestart(newRelease);
                }
                else
                {
                    updateManager.WaitExitThenApplyUpdates(newRelease);
                }
            }
            catch (Exception e)
            {
                if (e is HttpRequestException or WebException or SocketException ||
                    e.InnerException is TimeoutException)
                {
                    _api.LogException(ClassName,
                        "Check your connection and proxy settings. Flow Launcher downloads updates from GitHub releases.", e);
                }
                else
                {
                    _api.LogException(ClassName, $"Error Occurred", e);
                }

                if (!silentUpdate)
                    _api.ShowMsgError(Localize.update_flowlauncher_fail(),
                        Localize.update_flowlauncher_check_connection());
            }
            finally
            {
                UpdateLock.Release();
            }
        }

        private bool TryStagePortableData(string root)
        {
            var source = DataLocation.PortableDataPath;
            var destination = Path.Combine(root, DataLocation.PortableFolderName);
            try
            {
                _api.SaveAppAllSettings();
                PortableData.Copy(source, destination);
                return true;
            }
            catch (Exception e)
            {
                _api.LogException(ClassName, $"Failed to stage portable user data from {source} to {destination}", e);
                _api.ShowMsgError(Localize.update_flowlauncher_fail(), e.Message);
                return false;
            }
        }

        public static void ApplyDeferredPortableUpdate(string gitHubRepository)
        {
            if (!DataLocation.PortableDataLocationInUse())
                return;

            try
            {
                var root = CurrentLocator().RootAppDir;
                if (string.IsNullOrEmpty(root) || !PortableData.HasDeferredUpdate(root))
                    return;

                // UpdatePendingRestart only inspects the local package directory.
                var manager = new UpdateManager(new GithubSource(gitHubRepository, null, false));
                var release = manager.UpdatePendingRestart;
                if (PortableData.StageDeferredUpdate(DataLocation.PortableDataPath, root,
                        release?.Version.ToNormalizedString()))
                    manager.ApplyUpdatesAndRestart(release);
            }
            catch (Exception e)
            {
                Log.Exception(ClassName, "Failed to apply the deferred portable update", e);
            }
        }

        public static void RecoverPortableData()
        {
            try
            {
                var locator = CurrentLocator();
                var stagedPortableDataPath = Path.Combine(locator.RootAppDir!, DataLocation.PortableFolderName);

                PortableData.Restore(stagedPortableDataPath,
                    Path.Combine(locator.AppContentDir!, DataLocation.PortableFolderName));
            }
            catch (Exception e)
            {
                Log.Exception(ClassName, "Failed to recover portable user data", e);
            }
        }

        private static IVelopackLocator CurrentLocator()
        {
            if (VelopackLocator.IsCurrentSet)
                return VelopackLocator.Current;

            return VelopackLocator.CreateDefaultForPlatform();
        }

        private static string NewVersionTips(string version)
        {
            var tips = Localize.newVersionTips(version);

            return tips;
        }

        private static string Formatted<T>(T t)
        {
            var formatted = JsonSerializer.Serialize(t, new JsonSerializerOptions { WriteIndented = true });

            return formatted;
        }
    }
}
