using System.Linq;
using System.Windows;
using Flow.Launcher.Core.Grep;
using Flow.Launcher.Infrastructure.UserSettings;
using Flow.Launcher.Plugin;
using Flow.Launcher.ViewModel;
using NUnit.Framework;

namespace Flow.Launcher.Test;

[TestFixture]
public class GrepResultSetTest
{
    [Test]
    public void CountUsesTheLatestResultsFromEveryPlugin()
    {
        var grep = Create("grep -c match");
        var first = Batch("a", "match 1", "match 2");
        var second = Batch("b", "match 3");

        Assert.That(grep.CountOnly, Is.True);
        Assert.That(grep.Apply([first]), Has.Count.EqualTo(2));
        Assert.That(grep.Apply([second]), Has.Count.EqualTo(3));
        Assert.That(grep.Apply([Batch("a", "miss")]), Has.Count.EqualTo(1));
        Assert.That(grep.Apply([Batch("b")]), Is.Empty);
    }

    [Test]
    public void LimitUsesRankingAcrossBatchesAndReconsidersPreviouslyHiddenRows()
    {
        var grep = Create("grep -m1 match");
        var first = Batch("a", "match 1", "match 2");
        var second = Batch("b", "match 3");
        second.Results[0].Score = 100;

        Assert.That(grep.Apply([first]), Is.EqualTo(new[] { first.Results[0] }));
        Assert.That(grep.Apply([second]), Is.EqualTo(second.Results));
        Assert.That(Create("grep -m1 match").Apply([second, first]), Is.EqualTo(second.Results));
        Assert.That(grep.Apply([Batch("b")]), Is.EqualTo(new[] { first.Results[0] }));
    }

    [Test]
    public void NonMatchingUpdateOnlyRemovesTheUpdatingPluginsRows()
    {
        var grep = Create("grep match");
        var view = new ResultsViewModel(new Settings(), null);
        view.ReplaceResults(grep.Apply([Batch("a", "match 1")]), default, true);
        view.ReplaceResults(grep.Apply([Batch("b", "miss")]), default, true);
        Assert.That(view.Results.Select(r => r.Result.Title), Is.EqualTo(new[] { "match 1" }));

        view.ReplaceResults(grep.Apply([Batch("a", "miss")]), default, true);
        Assert.That(view.Results, Is.Empty);
        Assert.That(view.Visibility, Is.EqualTo(Visibility.Collapsed));
    }

    [Test]
    public void ContextSpansBatchesWithoutDuplicatingOverlappingRows()
    {
        var grep = Create("grep -C1 match");
        var first = Batch("a", "before", "match 1");
        var second = Batch("b", "between", "match 2", "after", "outside");

        grep.Apply([second]);
        Assert.That(grep.Apply([first]).Select(r => r.Title),
            Is.EqualTo(new[] { "before", "match 1", "between", "match 2", "after" }));
    }

    [Test]
    public void OnlyMatchingUsesTheRequestedStageWithoutMutatingCachedResults()
    {
        var grep = Create("grep folder | grep -o file");
        var first = Batch("a", "folder");
        first.Results[0].SubTitle = "file.txt";

        Assert.That(grep.Apply([first]).Single().Title, Is.EqualTo("file"));
        Assert.That(grep.Apply([Batch("b", "other")]).Single().Title, Is.EqualTo("file"));
        Assert.That(first.Results[0].Title, Is.EqualTo("folder"));
        Assert.That(first.Results[0].SubTitle, Is.EqualTo("file.txt"));
    }

    private static GrepResultSet Create(string pipeline)
    {
        Assert.That(GrepCommand.TryExtractPipeGrepChain("query | " + pipeline, out _, out var commands), Is.True);
        return new GrepResultSet(commands);
    }

    private static ResultsForUpdate Batch(string id, params string[] titles)
    {
        var results = titles.Select(title => new Result { Title = title, PluginID = id }).ToList();
        return new ResultsForUpdate(results, new PluginMetadata { ID = id }, new Query(), default);
    }
}
