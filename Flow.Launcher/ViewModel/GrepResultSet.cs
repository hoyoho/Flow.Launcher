using System;
using System.Collections.Generic;
using System.Linq;
using Flow.Launcher.Core.Grep;
using Flow.Launcher.Plugin;

namespace Flow.Launcher.ViewModel;

/// <summary>
/// The result channel has one reader. Keep each plugin's latest scored results
/// for this query so the pipeline sees the same input regardless of batch timing.
/// </summary>
internal sealed class GrepResultSet
{
    private readonly Dictionary<string, IReadOnlyList<Result>> _resultsByPlugin = new();
    private List<Result> _rankedResults;

    internal bool HasResults => _resultsByPlugin.Count > 0;

    internal void Update(ICollection<ResultsForUpdate> updates)
    {
        foreach (var update in updates)
            _resultsByPlugin[update.ID] = update.Results;
        _rankedResults = null;
    }

    internal List<Result> Apply(IReadOnlyList<GrepCommand> commands, Func<bool> superseded = null)
    {
        // Use the visible ranking for -m and context. Ties must not depend on
        // which plugin happened to finish first.
        var results = _rankedResults ??= _resultsByPlugin.OrderBy(p => p.Key, StringComparer.Ordinal)
            .SelectMany(p => p.Value)
            .OrderByDescending(result => result.Score)
            .ToList();

        if (commands is not { Count: > 0 })
            return results;

        superseded ??= static () => false;
        foreach (var command in commands)
        {
            if (superseded() || results.Count == 0)
                break;

            results = Filter(results, command.Matcher, superseded);
            if (command.Matcher.Options.OnlyMatching && !command.Matcher.Options.CountOnly)
            {
                for (var i = 0; i < results.Count && !superseded(); i++)
                    results[i] = ShowMatchingText(results[i], command.Matcher);
            }
        }

        return results;
    }

    private static List<Result> Filter(List<Result> results, GrepMatcher matcher, Func<bool> superseded)
    {
        var options = matcher.Options;
        var before = options.CountOnly ? 0 : Math.Max(0, options.BeforeContext);
        var after = options.CountOnly ? 0 : Math.Max(0, options.AfterContext);
        var filtered = new List<Result>();
        var matched = 0;
        var nextIndex = 0;
        for (var i = 0; i < results.Count && !superseded(); i++)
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

    private static Result ShowMatchingText(Result result, GrepMatcher matcher)
    {
        var text = GetText(result);
        var matches = matcher.Matches(text);
        if (matches.Count == 0)
            return result;

        var display = result is DialogJumpResult dialog ? dialog.Clone() : result.Clone();
        display.Title = string.Join(" ", matches.Select(m => text.Substring(m.Offset, m.Length)));
        display.SubTitle = string.Empty;
        display.TitleHighlightData = null;
        return display;
    }

    private static string GetText(Result result)
    {
        if (string.IsNullOrEmpty(result.SubTitle))
            return result.Title ?? string.Empty;
        if (string.IsNullOrEmpty(result.Title))
            return result.SubTitle;
        return result.Title + " " + result.SubTitle;
    }
}
