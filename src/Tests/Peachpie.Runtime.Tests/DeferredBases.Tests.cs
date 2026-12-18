using System;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.CodeAnalysis;
using Pchp.CodeAnalysis.CommandLine;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class DeferredBasesTests
    {
        static PhpCompilationOptions Parse(params string[] args) =>
            (PhpCompilationOptions)PhpCommandLineParser.Default.Parse(args, AppContext.BaseDirectory, null, null).CompilationOptions;

        [TestMethod]
        public void DeferralRequiresExplicitOptIn()
        {
            Assert.IsFalse(Parse().DeferMissingBases);
            Assert.IsFalse(Parse("/defermissingbases:false").DeferMissingBases);
            Assert.IsTrue(Parse("/defermissingbases").DeferMissingBases);
        }

        [TestMethod]
        public void CompilerOptionsPreserveIndependentDeferralModes()
        {
            var strict = Parse();
            var conditional = strict.WithDeferredConditionalBases(true);
            var all = conditional.WithDeferredMissingBases(true);
            Assert.IsFalse(conditional.DeferMissingBases);
            Assert.IsTrue(all.DeferMissingConditionalBases);
            Assert.AreNotEqual(conditional, all);
            Assert.IsTrue(all.WithOutputKind(OutputKind.ConsoleApplication).DeferMissingBases);
            Assert.IsFalse(all.WithDeferredMissingBases(false).DeferMissingBases);
        }
    }
}
