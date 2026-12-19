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
    }
}
