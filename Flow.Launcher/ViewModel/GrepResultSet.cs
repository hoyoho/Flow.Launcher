using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Flow.Launcher.Core.Grep;
using Flow.Launcher.Plugin;

namespace Flow.Launcher.ViewModel;

/// <summary>
/// The result channel has one reader. Keep each plugin's latest scored results
/// for this query so the pipeline sees the same input regardless of batch timing.
/// </summary>
internal sealed class GrepResultSet(IReadOnlyList<GrepCommand> commands)
{
    private readonly Dictionary<string, IReadOnlyList<Result>> _resultsByPlugin = new();
    private readonly GrepMatcher _onlyMatching = commands.LastOrDefault(c => c.Matcher.Options.OnlyMatching)?.Matcher;

    internal bool CountOnly { get; } = commands.Any(c => c.Matcher.Options.CountOnly);

    internal List<Result> Apply(ICollection<ResultsForUpdate> updates)
    {
        var token = updates.First().Token;
        foreach (var update in updates)
            _resultsByPlugin[update.ID] = update.Results;

        // Use the visible ranking for -m and context. Ties must not depend on
        // which plugin happened to finish first.
        var results = _resultsByPlugin.OrderBy(p => p.Key, StringComparer.Ordinal)
            .SelectMany(p => p.Value)
            .OrderByDescending(result => result.Score)
            .ToList();

        foreach (var command in commands)
        {
            if (token.IsCancellationRequested || results.Count == 0)
                break;

            results = Filter(results, command.Matcher, token);
        }

        if (_onlyMatching != null && !CountOnly)
        {
            for (var i = 0; i < results.Count && !token.IsCancellationRequested; i++)
                results[i] = ShowMatchingText(results[i]);
        }

        return results;
    }

    private static List<Result> Filter(List<Result> results, GrepMatcher matcher, CancellationToken token)
    {
        var options = matcher.Options;
        var before = options.CountOnly ? 0 : Math.Max(0, options.BeforeContext);
        var after = options.CountOnly ? 0 : Math.Max(0, options.AfterContext);
        var filtered = new List<Result>();
        var matched = 0;
        var nextIndex = 0;
        for (var i = 0; i < results.Count && !token.IsCancellationRequested; i++)
        {
            if (!matcher.IsMatch(GetText(results[i])))
                continue;

            // Add each context row once, even when adjacent matches overlap.
            var first = Math.Max(nextIndex, i - before);
            var last = i + Math.Min(after, results.Count - i - 1);
            for (var j = first; j <= last; j++)
                filtered.Add(results[j]);
            nextIndex = last + 1;

            if (++matched == options.MaxCount)
                break;
        }
        return filtered;
    }

    private Result ShowMatchingText(Result result)
    {
        var text = GetText(result);
        var matches = _onlyMatching.Matches(text);
        if (matches.Count == 0)
            return result;

        var display = result is DialogJumpResult dialog ? dialog.Clone() : result.Clone();
        display.Title = string.Join(" ", matches.Select(m => text.Substring(m.Offset, m.Length)));
        display.SubTitle = string.Empty;
        display.TitleHighlightData = null;
        return display;
    }

    private static string GetText(Result result) => result.Title + " " + result.SubTitle;
}
