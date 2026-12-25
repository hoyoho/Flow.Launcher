using System.IO;
using Flow.Launcher.Core.Configuration;
using Flow.Launcher.Infrastructure.UserSettings;
using NUnit.Framework;

namespace Flow.Launcher.Test;

[TestFixture]
public class PortableDataTest
{
    private string _root;
    private string _source;
    private string _staged;
    private string _destination;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("flow-portable-").FullName;
        _source = Path.Combine(_root, "source");
        _staged = Path.Combine(_root, "UserData");
        _destination = Path.Combine(_root, "current", "UserData");
        Directory.CreateDirectory(Path.Combine(_root, "current"));
        Directory.CreateDirectory(Path.Combine(_source, "Settings"));
        File.WriteAllText(Path.Combine(_source, "Settings", "Settings.json"), "original");
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_root, recursive: true);
    }

    [Test]
    public void DeferredUpdateStagesOnlyTheSavedProfileAtTheNextLaunch()
    {
        PortableData.DeferUpdate(_root, "2.2.0");
        Assert.That(Directory.Exists(_staged), Is.False);
        var settings = Path.Combine(_source, "Settings", "Settings.json");
        File.WriteAllText(settings, "updated after download");

        Assert.That(PortableData.StageDeferredUpdate(_source, _root, "2.2.0"), Is.True);
        PortableData.Restore(_staged, _destination);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "Settings", "Settings.json")),
            Is.EqualTo("updated after download"));
        Assert.That(PortableData.StageDeferredUpdate(_source, _root, "2.2.0"), Is.False);
    }

    [TestCase(null)]
    [TestCase("2.3.0")]
    public void MissingOrDifferentPackageDoesNotTriggerStaging(string version)
    {
        PortableData.DeferUpdate(_root, "2.2.0");
        Assert.That(PortableData.StageDeferredUpdate(_source, _root, version), Is.False);
        Assert.That(Directory.Exists(_staged), Is.False);
        Assert.That(PortableData.HasDeferredUpdate(_root), Is.False);
    }

    [Test]
    public void FailedDeferredCopyCannotApplyOnASubsequentLaunch()
    {
        PortableData.DeferUpdate(_root, "2.2.0");
        using (File.Open(Path.Combine(_source, "Settings", "Settings.json"), FileMode.Open,
                   FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Throws<IOException>(() => PortableData.StageDeferredUpdate(_source, _root, "2.2.0"));
        }

        Assert.That(PortableData.StageDeferredUpdate(_source, _root, "2.2.0"), Is.False);
        Assert.That(Directory.Exists(_staged), Is.False);
        Assert.That(File.ReadAllText(Path.Combine(_source, "Settings", "Settings.json")), Is.EqualTo("original"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RoamingChoiceSurvivesCleanupAndCanBeReversed(bool markerAtRoot)
    {
        var program = Path.Combine(_root, "current");
        var markerDir = markerAtRoot ? _root : program;
        File.WriteAllText(Path.Combine(markerDir, ".portable"), string.Empty);
        Assert.That(DataLocation.IsPortableDataLocation(program, _root), Is.True);
        Directory.CreateDirectory(_destination);
        File.WriteAllText(Path.Combine(_destination, DataLocation.DeletionIndicatorFile), string.Empty);
        Assert.That(DataLocation.IsPortableDataLocation(program, _root), Is.False);

        DataLocation.SetRoamingOverride(program, _root, true);
        Directory.Move(_destination, Path.Combine(_root, "old"));
        Assert.That(DataLocation.IsPortableDataLocation(program, _root), Is.False);
        DataLocation.SetRoamingOverride(program, _root, false);
        Assert.That(DataLocation.IsPortableDataLocation(program, _root), Is.True);
    }

    [Test]
    public void StagingAndRecoveryPreserveNestedFilesAndEmptyDirectories()
    {
        Directory.CreateDirectory(Path.Combine(_source, "Plugins"));
        PortableData.Copy(_source, _staged);
        PortableData.Restore(_staged, _destination);
        PortableData.Restore(_staged, _destination);

        Assert.That(Directory.Exists(_staged), Is.False);
        Assert.That(Directory.Exists(Path.Combine(_destination, "Plugins")), Is.True);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "Settings", "Settings.json")), Is.EqualTo("original"));
        PortableData.Verify(_source, _destination);
    }

    [Test]
    public void FailedCopyDoesNotPublishPartialDataAndCanBeRetried()
    {
        var settingsPath = Path.Combine(_source, "Settings", "Settings.json");
        using (File.Open(settingsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Throws<IOException>(() => PortableData.Copy(_source, _staged));
        }

        Assert.That(Directory.Exists(_staged), Is.False);
        Assert.That(Directory.GetDirectories(_root, "UserData.*"), Is.Empty);
        PortableData.Copy(_source, _staged);
        PortableData.Verify(_source, _staged);
    }

    [Test]
    public void ExistingDataSurvivesStagingAndRecoveryConflicts()
    {
        PortableData.Copy(_source, _staged);
        File.WriteAllText(Path.Combine(_staged, "Settings", "Settings.json"), "staged");
        Assert.Throws<IOException>(() => PortableData.Copy(_source, _staged));

        Directory.CreateDirectory(_destination);
        File.WriteAllText(Path.Combine(_destination, "existing.txt"), "existing");
        Assert.Throws<IOException>(() => PortableData.Restore(_staged, _destination));

        Assert.That(File.ReadAllText(Path.Combine(_staged, "Settings", "Settings.json")), Is.EqualTo("staged"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "existing.txt")), Is.EqualTo("existing"));
    }

    [Test]
    public void VerificationRejectsTruncatedFilesEvenWhenCountsMatch()
    {
        PortableData.Copy(_source, _staged);
        File.WriteAllText(Path.Combine(_staged, "Settings", "Settings.json"), "short");
        Assert.Throws<IOException>(() => PortableData.Verify(_source, _staged));
    }
}
