using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class RegexPredicateTests
    {
        [TestMethod]
        public void PredicateAgreesWithCapturingMatch()
        {
            foreach (var pattern in new[] { "/^$/", @"/^(\w+)\s+\1$/i", "/(?<=a)b/", "/(?=x)/", "/é/u" })
            {
                foreach (var text in new[] { null, "", "ab", "x", "hi HI", "café" })
                {
                    var expected = PCRE.preg_match(pattern, text, out var matches);
                    Assert.AreEqual(expected, PCRE.preg_match(pattern, text));
                    Assert.AreEqual(expected == 1, matches.Count > 0);
                }
            }
        }

        [TestMethod]
        public void RepeatedMatchesBuildFreshCapturesForEachFlagCombination()
        {
            var prefix = new string('x', 2048);
            var text = prefix + "bc";
            const string pattern = "/(a)?(b)()c$/";
            Assert.AreEqual(1, PCRE.preg_match(pattern, text, out var first));
            Assert.AreEqual(4, first.Count);
            Assert.AreEqual(string.Empty, first[1].String);
            first[2] = "changed";

            var flags = PCRE.PREG_OFFSET_CAPTURE | PCRE.PREG_UNMATCHED_AS_NULL;
            Assert.AreEqual(1, PCRE.preg_match(pattern, new string(text.ToCharArray()), out var second, flags));
            Assert.AreEqual("bc", second[0].Array[0].String);
            Assert.AreEqual(2048L, second[0].Array[1].ToLong());
            Assert.IsTrue(second[1].Array[0].IsNull);
            Assert.AreEqual(-1L, second[1].Array[1].ToLong());
            Assert.AreEqual("b", second[2].Array[0].String);
            Assert.AreEqual(string.Empty, second[3].Array[0].String);
            Assert.AreEqual(2049L, second[3].Array[1].ToLong());
            second[2].Array[0] = "changed";

            Assert.AreEqual(1, PCRE.preg_match(pattern, text, out var third, PCRE.PREG_OFFSET_CAPTURE));
            Assert.AreEqual(string.Empty, third[1].Array[0].String);
            Assert.AreEqual("b", third[2].Array[0].String);
            Assert.AreEqual(1, PCRE.preg_match(pattern, text));
            Assert.AreEqual(0, PCRE.preg_match(pattern, text, out _, offset: 2049));
            Assert.AreEqual(0, PCRE.preg_match(pattern, prefix + "ba"));
        }

        [TestMethod]
        public void RepeatedMatchesKeepNamedGroupsGlobalMatchesAndLargeGroupSets()
        {
            string text = new string('x', 2048) + "ab ab";
            var many = "/" + string.Concat(System.Linq.Enumerable.Repeat("(x)", 17)) + "/";
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(1, PCRE.preg_match("/(?<letter>a)b/", text, out var named));
                Assert.AreEqual("a", named["letter"].String);
                Assert.AreEqual("a", named[1].String);
                Assert.AreEqual(1, PCRE.preg_match(many, text, out var large));
                Assert.AreEqual("x", large[17].String);
                Assert.AreEqual(1, PCRE.preg_match("/(a)b/", text, out _));
                Assert.AreEqual(2, PCRE.preg_match_all("/(a)b/", text, out var all));
                Assert.AreEqual(2, all[1].Array.Count);
            }
        }

        [TestMethod]
        public void RepeatedMissesRespectInputsOffsetsAndCaptureShape()
        {
            string text = new string('a', 4096) + "b";
            const string pattern = @"/\G(b)/";
            Assert.AreEqual(0, PCRE.preg_match(pattern, text));
            Assert.AreEqual(0, PCRE.preg_match(pattern, text, out var first));
            first.Add("changed");
            Assert.AreEqual(0, PCRE.preg_match(pattern, text, out var second));
            Assert.AreEqual(0, second.Count);
            Assert.AreEqual(1, PCRE.preg_match(pattern, text, out var atEnd, offset: 4096));
            Assert.AreEqual("b", atEnd[1].String);
            Assert.AreEqual(1, PCRE.preg_match("/(b)/", text, out var changed));
            Assert.AreEqual("b", changed[1].String);
            Assert.AreEqual(1, PCRE.preg_match(pattern, "b" + text[1..]));
            Assert.AreEqual(0, PCRE.preg_match_all(pattern, text, out var groups));
            Assert.AreEqual(2, groups.Count);
            Assert.AreEqual(0, groups[1].Array.Count);
        }

        [TestMethod]
        public void RepeatedScansKeepInvalidPatternsAndChangedInputsDistinct()
        {
            var prefix = new string('a', 8192);
            var first = prefix + "x";
            var second = prefix + "y";
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual(0, PCRE.preg_match("/y$/", first));
                Assert.AreEqual(0, PCRE.preg_match("/z$/", first, out _));
                Assert.AreEqual(-1, PCRE.preg_match("/(/", first, out _));
                Assert.AreEqual(1, PCRE.preg_match("/(y)$/", second, out var matches));
                Assert.AreEqual("y", matches[1].String);
                Assert.AreEqual(1, PCRE.preg_match("/y$/", second));
            }
        }

        [TestMethod]
        public void ParallelMissesDoNotHideSuccessfulMatches()
        {
            string prefix = new string('a', 2048);
            System.Threading.Tasks.Parallel.For(0, 512, i =>
            {
                string text = prefix + (i % 16);
                string pattern = $"/({i % 16})$/";
                Assert.AreEqual(0, PCRE.preg_match(pattern, text + "x", out _));
                Assert.AreEqual(1, PCRE.preg_match(pattern, text, out var found));
                Assert.AreEqual((i % 16).ToString(), found[1].String);
            });
        }

        [TestMethod]
        public void GrepPreservesOriginalKeysAndInvertsMatches()
        {
            using var ctx = Context.CreateEmpty();
            var input = new PhpArray { ["first"] = "aa", [7] = "ab", [11] = "bb" };
            const string pattern = @"/^(.)\1$/";
            var matches = PCRE.preg_grep(ctx, pattern, input);
            var inverse = PCRE.preg_grep(ctx, pattern, input, PCRE.PREG_GREP_INVERT);
            Assert.AreEqual(2, matches.Count);
            Assert.AreEqual("aa", matches["first"].String);
            Assert.AreEqual("bb", matches[11].String);
            Assert.AreEqual(1, inverse.Count);
            Assert.AreEqual("ab", inverse[7].String);
        }

        [TestMethod]
        public void SingleAndMultipleReplacementsKeepKeysLimitsAndCounts()
        {
            using var ctx = Context.CreateEmpty();
            var data = new PhpArray { ["first"] = "abba", ["other"] = "xyz" };
            var result = PCRE.preg_filter(ctx, "/b/", "!", data, 1, out var count).Array;
            Assert.AreEqual(1L, count);
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual("a!ba", result["first"].ToString(ctx));
            Assert.IsTrue(PCRE.preg_filter(ctx, "/b/", "!", "abba", 0).IsNull);
            var all = PCRE.preg_replace(ctx, new PhpArray { "/a/", "/b/" }, "!", "abba", -1, out count);
            Assert.AreEqual("!!!!", all.ToString(ctx));
            Assert.AreEqual(4L, count);
            Assert.AreEqual("abba", data["first"].String);
        }
    }
}
