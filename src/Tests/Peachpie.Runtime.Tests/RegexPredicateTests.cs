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
