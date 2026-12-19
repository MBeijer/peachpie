using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class RuntimeDiagnosticsTests
    {
        [TestMethod]
        public void SuccessfulArrayKeyConversionsDoNotAllocateDiagnosticStrings()
        {
            const string name = "a_string_key";
            var key = Pchp.Core.Convert.StringToArrayKey(name);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                key = Pchp.Core.Convert.StringToArrayKey(name);
            }
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreSame(name, key.String);
            Assert.AreEqual(0L, allocated);
        }

        [TestMethod, DoNotParallelize]
        public void EnumeratingOptionsKeepsPlaceholderValuesWithoutDebuggerOutput()
        {
            using var ctx = Context.CreateEmpty();
            using var output = new StringWriter();
            using var listener = new TextWriterTraceListener(output);
            Trace.Listeners.Add(listener);
            try
            {
                var option = StandardPhpOptions.DumpOptions(ctx).Single(o => o.Name == "display_errors");
                Assert.IsTrue(option.DefaultValue.IsFalse && option.LocalValue.IsFalse);
                Assert.IsFalse(output.ToString().Contains("is not implemented."));
            }
            finally
            {
                Trace.Listeners.Remove(listener);
            }
        }
    }
}
