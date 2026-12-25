using System;
using System.IO;
using Flow.Launcher.Plugin.SharedCommands;

namespace Flow.Launcher.Core.Configuration;

internal static class PortableData
{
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
