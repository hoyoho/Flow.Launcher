using System;
using System.IO;
using Flow.Launcher.Infrastructure.UserSettings;
using Flow.Launcher.Plugin.SharedCommands;

namespace Flow.Launcher.Core.Configuration;

internal static class PortableData
{
    private const string PendingUpdate = ".flow-pending-update";

    internal static void DeferUpdate(string root, string version)
    {
        File.WriteAllText(Path.Combine(root, PendingUpdate), version);
    }

    internal static bool HasDeferredUpdate(string root) => File.Exists(Path.Combine(root, PendingUpdate));

    internal static void CancelDeferredUpdate(string root)
    {
        File.Delete(Path.Combine(root, PendingUpdate));
    }

    internal static bool StageDeferredUpdate(string source, string root, string version)
    {
        var pending = Path.Combine(root, PendingUpdate);
        if (!File.Exists(pending))
            return false;

        // Consume the decision once. A failed copy must not leave permission
        // to apply an unverified package on a later launch.
        var requestedVersion = File.ReadAllText(pending);
        File.Delete(pending);
        if (version == null || requestedVersion != version)
            return false;

        Copy(source, Path.Combine(root, DataLocation.PortableFolderName));
        return true;
    }

    // Publish only a complete copy. A previous update may have left the only
    // surviving copy at the destination, so never merge into or delete it.
    internal static void Copy(string source, string destination)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException($"User data already exists at {destination}");

        var temporary = destination + "." + Guid.NewGuid().ToString("N");
        try
        {
            FilesFolders.CopyAllOrThrow(source, temporary);
            Verify(source, temporary);
            Directory.Move(temporary, destination);
        }
        finally
        {
            if (Directory.Exists(temporary))
                Directory.Delete(temporary, recursive: true);
        }
    }

    internal static void Verify(string source, string destination)
    {
        var sourceDirectory = new DirectoryInfo(source);
        var destinationDirectory = new DirectoryInfo(destination);
        var entries = sourceDirectory.GetFileSystemInfos();
        if (entries.Length != destinationDirectory.GetFileSystemInfos().Length)
            throw new IOException($"Incomplete user data copy at {destination}");

        foreach (var entry in entries)
        {
            var target = Path.Combine(destination, entry.Name);
            if (entry is DirectoryInfo)
            {
                Verify(entry.FullName, target);
            }
            else if (entry is FileInfo file && file.Length != new FileInfo(target).Length)
            {
                throw new IOException($"Incomplete user data file at {target}");
            }
        }
    }

    internal static void Restore(string staged, string destination)
    {
        // Both paths are inside the same Velopack installation. A rename keeps
        // the staged directory intact on failure and avoids a second full copy.
        if (Directory.Exists(staged))
            Directory.Move(staged, destination);
    }
}
