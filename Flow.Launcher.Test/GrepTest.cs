using Flow.Launcher.Core.Grep;
using NUnit.Framework;
using System.Collections.Generic;
using System.Linq;

namespace Flow.Launcher.Test
{
    [TestFixture]
    public class GrepTest
    {
        [Test]
        public void Kwset_FixedStringMatch()
        {
            var kwset = new Kwset();
            kwset.Add("hello");
            kwset.Prepare();

            var m = kwset.Search("say hello world");
            Assert.That(m, Is.Not.Null);
            Assert.That(m.Value.Offset, Is.EqualTo(4));
            Assert.That(m.Value.Length, Is.EqualTo(5));
        }

        [TestCase("foo", "xfoo", 1)]
        [TestCase("aa", "xaa", 1)]
        [TestCase("aba", "xxaba", 2)]
        [TestCase("abba", "xyzabba", 3)]
        [TestCase("aa", "baaa", 1)]
        public void Kwset_MatchedSuffixDoesNotSkipTheFirstOccurrence(string pattern, string text, int expected)
        {
            var kwset = new Kwset();
            kwset.Add(pattern);
            kwset.Prepare();

            Assert.That(kwset.Search(text)?.Offset, Is.EqualTo(expected));
        }

        [Test]
        public void Kwset_CaseInsensitive()
        {
            var kwset = new Kwset(char.ToLowerInvariant);
            kwset.Add("HELLO");
            kwset.Prepare();

            var m = kwset.Search("say hello world");
            Assert.That(m, Is.Not.Null);
            Assert.That(m.Value.Offset, Is.EqualTo(4));
        }

        [Test]
        public void Kwset_MultiplePatterns()
        {
            var kwset = new Kwset();
            kwset.Add("foo");
            kwset.Add("bar");
            kwset.Prepare();

            Assert.That(kwset.Search("this has foo"), Is.Not.Null);
            Assert.That(kwset.Search("this has bar"), Is.Not.Null);
            Assert.That(kwset.Search("nothing here"), Is.Null);
        }

        [Test]
        public void GrepMatcher_FixedString()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.Fixed };
            var matcher = new GrepMatcher(new[] { "hello" }, opts);

            Assert.That(matcher.IsMatch("say hello world"), Is.True);
            Assert.That(matcher.IsMatch("nothing here"), Is.False);
        }

        [Test]
        public void GrepMatcher_IgnoreCase()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.Fixed, IgnoreCase = true };
            var matcher = new GrepMatcher(new[] { "HELLO" }, opts);

            Assert.That(matcher.IsMatch("say hello world"), Is.True);
        }

        [Test]
        public void GrepMatcher_Invert()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.Fixed, Invert = true };
            var matcher = new GrepMatcher(new[] { "hello" }, opts);

            Assert.That(matcher.IsMatch("say hello world"), Is.False);
            Assert.That(matcher.IsMatch("nothing here"), Is.True);
        }

        [Test]
        public void GrepMatcher_WordMatch()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.Fixed, WordMatch = true };
            var matcher = new GrepMatcher(new[] { "cat" }, opts);

            Assert.That(matcher.IsMatch("the cat sat"), Is.True);
            Assert.That(matcher.IsMatch("the category sat"), Is.False);
        }

        [Test]
        public void GrepMatcher_LineMatch()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.Fixed, LineMatch = true };
            var matcher = new GrepMatcher(new[] { "hello" }, opts);

            Assert.That(matcher.IsMatch("hello"), Is.True);
            Assert.That(matcher.IsMatch("hello world"), Is.False);
        }

        [Test]
        public void GrepMatcher_RegexExtended()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.ExtendedRegex };
            var matcher = new GrepMatcher(new[] { "a.*b" }, opts);

            Assert.That(matcher.IsMatch("axxxb"), Is.True);
            Assert.That(matcher.IsMatch("bxxxa"), Is.False);
        }

        [Test]
        public void GrepMatcher_BasicRegex_DotIsMetachar()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.BasicRegex };
            var matcher = new GrepMatcher(new[] { "a.b" }, opts);

            // In BRE, "." is a metacharacter (matches any char)
            Assert.That(matcher.IsMatch("axb"), Is.True);
            Assert.That(matcher.IsMatch("a.b"), Is.True);
        }

        [Test]
        public void GrepMatcher_FixedLineMatch_ChecksAllPatterns()
        {
            var opts = new GrepOptions { MatcherType = GrepMatcherType.Fixed, LineMatch = true };
            var matcher = new GrepMatcher(new[] { "alpha", "beta" }, opts);

            Assert.That(matcher.IsMatch("alpha"), Is.True);
            Assert.That(matcher.IsMatch("beta"), Is.True);
            Assert.That(matcher.IsMatch("gamma"), Is.False);
        }

        [Test]
        public void GrepCommand_InvalidRegex_IsRejected()
        {
            Assert.That(GrepCommand.TryParse("[z-a]", out var cmd), Is.False);
            Assert.That(cmd, Is.Null);
        }

        [Test]
        public void GrepCommand_ParseSimple()
        {
            Assert.That(GrepCommand.TryParse("hello", out var cmd), Is.True);
            Assert.That(cmd, Is.Not.Null);
            Assert.That(cmd.Matcher.IsMatch("say hello world"), Is.True);
        }

        [Test]
        public void GrepCommand_ParseOptions()
        {
            Assert.That(GrepCommand.TryParse("-i hello", out var cmd), Is.True);
            Assert.That(cmd, Is.Not.Null);
            Assert.That(cmd.Matcher.Options.IgnoreCase, Is.True);
        }

        [Test]
        public void GrepCommand_ExtractPipeChain()
        {
            bool found = GrepCommand.TryExtractPipeGrepChain("search term | grep -i foo | grep bar",
                out var searchQuery, out var grepCommands);

            Assert.That(found, Is.True);
            Assert.That(searchQuery, Is.EqualTo("search term"));
            Assert.That(grepCommands.Count, Is.EqualTo(2));
            Assert.That(grepCommands[0].Matcher.Options.IgnoreCase, Is.True);
        }

        [Test]
        public void GrepCommand_NoPipe()
        {
            bool found = GrepCommand.TryExtractPipeGrepChain("just a search",
                out var searchQuery, out var grepCommands);

            Assert.That(found, Is.False);
            Assert.That(grepCommands, Is.Null);
        }

        [Test]
        public void GrepCommand_EditingKeepsTheBaseQueryUntilTheFirstPatternCharacter()
        {
            const string query = "vllm-ascend";
            const string suffix = " | grep -i github";
            for (int i = 2; i <= suffix.Length; i++)
            {
                var input = query + suffix[..i];
                var found = GrepCommand.TryExtractPipeGrepChain(input, out var search, out var commands);
                Assert.That(search, Is.EqualTo(query), input);
                Assert.That(found, Is.EqualTo(i > suffix.IndexOf("github", System.StringComparison.Ordinal)), input);
                Assert.That(commands, Has.Count.EqualTo(found ? 1 : 0), input);
                if (found)
                    Assert.That(commands[0].Matcher.IsMatch("GitHub"), Is.True, input);
            }
        }

        [TestCase("|")]
        [TestCase("| Gr")]
        [TestCase("| grep -")]
        [TestCase("| grep -m")]
        [TestCase("| grep -mwrong docs")]
        [TestCase("| grep --context=bad docs")]
        [TestCase("| grep -A -1 docs")]
        [TestCase("| grep -i \"git")]
        [TestCase("| grep [")]
        [TestCase("| grep --regexp=")]
        public void GrepCommand_IncompleteSecondStageKeepsTheFirst(string suffix)
        {
            Assert.That(GrepCommand.TryExtractPipeGrepChain("query | grep -i github " + suffix,
                out var search, out var commands), Is.True);
            Assert.That(search, Is.EqualTo("query"));
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0].Matcher.IsMatch("GitHub"), Is.True);
        }

        [TestCase("foo | sort")]
        [TestCase("foo | grepper")]
        [TestCase("foo \\|")]
        [TestCase("foo \\| grep -i github")]
        public void GrepCommand_LiteralPipesStayInThePluginQuery(string input)
        {
            Assert.That(GrepCommand.TryExtractPipeGrepChain(input, out var search, out var commands), Is.False);
            Assert.That(search, Is.EqualTo(input));
            Assert.That(commands, Is.Null);
        }

        [Test]
        public void GrepCommand_BarePipeWithoutSpacesKeepsTheFirstFilter()
        {
            Assert.That(GrepCommand.TryExtractPipeGrepChain("query|grep github|", out var search, out var commands), Is.True);
            Assert.That(search, Is.EqualTo("query"));
            Assert.That(commands.Single().RawCommand, Is.EqualTo("github"));
        }

        [Test]
        public void GrepCommand_PreservesTheTypedSuffixForShortcutExpansion()
        {
            const string suffix = "  | grep -i github | grep -";
            Assert.That(GrepCommand.TryExtractPipeGrepChain("{active_explorer_path}" + suffix,
                out var search, out var commands, out var actualSuffix), Is.True);
            Assert.That(search, Is.EqualTo("{active_explorer_path}"));
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(actualSuffix, Is.EqualTo(suffix));
        }

        [TestCase("query | grep -F 'github | grep docs'", "github | grep docs")]
        [TestCase("query | grep -F \"github | grep docs\"", "github | grep docs")]
        [TestCase("query | grep -E github|g", "gitlab")]
        public void GrepCommand_KeepsPipesInsidePatterns(string input, string text)
        {
            Assert.That(GrepCommand.TryExtractPipeGrepChain(input, out _, out var commands), Is.True);
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0].Matcher.IsMatch(text), Is.True);
        }

        [Test]
        public void GrepCommand_EscapedPipe()
        {
            bool found = GrepCommand.TryExtractPipeGrepChain("a \\| b | grep foo",
                out var searchQuery, out var grepCommands);

            Assert.That(found, Is.True);
            Assert.That(searchQuery, Is.EqualTo("a | b"));
            Assert.That(grepCommands.Count, Is.EqualTo(1));
        }
    }
}
