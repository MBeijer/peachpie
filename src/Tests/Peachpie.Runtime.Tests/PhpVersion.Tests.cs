using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.CodeAnalysis;
using Pchp.Library.Standard;
using PhpEnvironment = Pchp.Library.Environment;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class PhpVersionTests
    {
        [TestMethod]
        public void LibraryAndDefaultCompilerTargetAgree()
        {
            var target = PhpSyntaxTree.DefaultLanguageVersion;
            Assert.IsTrue(PhpSyntaxTree.SupportedLanguageVersions.Contains(target));
            var version = $"{target}.{PhpEnvironment.PHP_RELEASE_VERSION}";
            Assert.AreEqual(version, Miscellaneous.phpversion());
            Assert.AreEqual(version + PhpEnvironment.PHP_EXTRA_VERSION, PhpEnvironment.PHP_VERSION);
            Assert.AreEqual(target.Major * 10000 + target.Minor * 100 + PhpEnvironment.PHP_RELEASE_VERSION, PhpEnvironment.PHP_VERSION_ID);
        }
    }
}
