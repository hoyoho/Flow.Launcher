using System.Collections.Generic;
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
    [TestCase("grep -ix github", "GitHub", "")]
    [TestCase("grep -Fix github", "GitHub", null)]
    [TestCase("grep -ix github", "", "GitHub")]
    [TestCase("grep -ix \"github docs\"", "GitHub", "docs")]
    [TestCase("grep -F foo", "xfoo", "")]
    public void MatchingUsesOnlyPresentFields(string pipeline, string title, string subtitle)
    {
        var grep = new GrepResultSet();
        var batch = Batch("a", title);
        batch.Results[0].SubTitle = subtitle;
        grep.Update([batch]);

        Assert.That(grep.Apply(Parse(pipeline), default), Is.EqualTo(batch.Results));
    }

    [Test]
    public void CountUsesTheLatestResultsFromEveryPlugin()
    {
        var grep = new GrepResultSet();
        var commands = Parse("grep -c match");
        var first = Batch("a", "match 1", "match 2");
        var second = Batch("b", "match 3");

        grep.Update([first]);
        Assert.That(grep.Apply(commands, default), Has.Count.EqualTo(2));
        grep.Update([second]);
        Assert.That(grep.Apply(commands, default), Has.Count.EqualTo(3));
        grep.Update([Batch("a", "miss")]);
        Assert.That(grep.Apply(commands, default), Has.Count.EqualTo(1));
        grep.Update([Batch("b")]);
        Assert.That(grep.Apply(commands, default), Is.Empty);
    }

    [Test]
    public void LimitUsesRankingAcrossBatchesAndReconsidersPreviouslyHiddenRows()
    {
        var grep = new GrepResultSet();
        var commands = Parse("grep -m1 match");
        var first = Batch("a", "match 1", "match 2");
        var second = Batch("b", "match 3");
        second.Results[0].Score = 100;

        grep.Update([first]);
        Assert.That(grep.Apply(commands, default), Is.EqualTo(new[] { first.Results[0] }));
        grep.Update([second]);
        Assert.That(grep.Apply(commands, default), Is.EqualTo(second.Results));
        var together = new GrepResultSet();
        together.Update([second, first]);
        Assert.That(together.Apply(commands, default), Is.EqualTo(second.Results));
        grep.Update([Batch("b")]);
        Assert.That(grep.Apply(commands, default), Is.EqualTo(new[] { first.Results[0] }));
    }

    [Test]
    public void NonMatchingUpdateOnlyRemovesTheUpdatingPluginsRows()
    {
        var grep = new GrepResultSet();
        var commands = Parse("grep match");
        var view = new ResultsViewModel(new Settings(), null);
        grep.Update([Batch("a", "match 1")]);
        view.ReplaceResults(grep.Apply(commands, default), default, true);
        grep.Update([Batch("b", "miss")]);
        view.ReplaceResults(grep.Apply(commands, default), default, true);
        Assert.That(view.Results.Select(r => r.Result.Title), Is.EqualTo(new[] { "match 1" }));

        grep.Update([Batch("a", "miss")]);
        view.ReplaceResults(grep.Apply(commands, default), default, true);
        Assert.That(view.Results, Is.Empty);
        Assert.That(view.Visibility, Is.EqualTo(Visibility.Collapsed));
    }

    [Test]
    public void ContextSpansBatchesWithoutDuplicatingOverlappingRows()
    {
        var grep = new GrepResultSet();
        var commands = Parse("grep -C1 match");
        var first = Batch("a", "before", "match 1");
        var second = Batch("b", "between", "match 2", "after", "outside");

        grep.Update([second]);
        grep.Update([first]);
        Assert.That(grep.Apply(commands, default).Select(r => r.Title),
            Is.EqualTo(new[] { "before", "match 1", "between", "match 2", "after" }));
    }

    [Test]
    public void OnlyMatchingUsesTheRequestedStageWithoutMutatingCachedResults()
    {
        var grep = new GrepResultSet();
        var commands = Parse("grep folder | grep -o file");
        var first = Batch("a", "folder");
        first.Results[0].SubTitle = "file.txt";

        grep.Update([first]);
        Assert.That(grep.Apply(commands, default).Single().Title, Is.EqualTo("file"));
        grep.Update([Batch("b", "other")]);
        Assert.That(grep.Apply(commands, default).Single().Title, Is.EqualTo("file"));
        Assert.That(first.Results[0].Title, Is.EqualTo("folder"));
        Assert.That(first.Results[0].SubTitle, Is.EqualTo("file.txt"));
    }

    [Test]
    public void FilterEditStopsTheOldScanWithoutDiscardingPluginResults()
    {
        var grep = new GrepResultSet();
        grep.Update([Batch("a", "first", "second", "third")]);
        var checks = 0;
        grep.Apply(Parse("grep ."), () => ++checks >= 3);
        Assert.That(checks, Is.EqualTo(3));
        Assert.That(grep.Apply(Parse("grep third"), default).Single().Title, Is.EqualTo("third"));
    }

    [Test]
    public void FollowingStageSearchesOnlyTheProjectedMatches()
    {
        var grep = new GrepResultSet();
        grep.Update([Batch("a", "GitHub release")]);
        Assert.That(grep.Apply(Parse("grep -io github | grep release"), default), Is.Empty);
        Assert.That(grep.Apply(Parse("grep -io github | grep GitHub"), default).Single().Title, Is.EqualTo("GitHub"));
    }

    [Test]
    public void EditingAndRemovingFiltersReusesOriginalRowsAndLateUpdates()
    {
        var grep = new GrepResultSet();
        grep.Update([Batch("a", "GitHub", "GitLab", "local")]);
        Assert.That(grep.Apply(Parse("grep -i g"), default).Select(r => r.Title),
            Is.EqualTo(new[] { "GitHub", "GitLab" }));
        Assert.That(grep.Apply(Parse("grep -i github"), default).Single().Title, Is.EqualTo("GitHub"));

        grep.Update([Batch("b", "github release", "other")]);
        Assert.That(grep.Apply(Parse("grep -i github | grep -"), default).Select(r => r.Title),
            Is.EqualTo(new[] { "GitHub", "github release" }));
        Assert.That(grep.Apply(Parse("grep -i github | grep release"), default).Single().Title,
            Is.EqualTo("github release"));
        Assert.That(grep.Apply([], default).Select(r => r.Title),
            Is.EqualTo(new[] { "GitHub", "GitLab", "local", "github release", "other" }));
    }

    private static List<GrepCommand> Parse(string pipeline)
    {
        Assert.That(GrepCommand.TryExtractPipeGrepChain("query | " + pipeline, out _, out var commands), Is.True);
        return commands;
    }

    private static ResultsForUpdate Batch(string id, params string[] titles)
    {
        var results = titles.Select(title => new Result { Title = title, PluginID = id }).ToList();
        return new ResultsForUpdate(results, new PluginMetadata { ID = id }, new Query(), default);
    }
}
