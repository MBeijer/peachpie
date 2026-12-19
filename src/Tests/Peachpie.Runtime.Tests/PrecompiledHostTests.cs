using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public sealed class PrecompiledHostTests
    {
        [TestMethod, DoNotParallelize]
        public void HostCanDisableAnAlreadyLoadedScriptingProvider()
        {
            const string flag = "Peachpie.DisableRuntimeCompilation";
            AppContext.TryGetSwitch(flag, out var previous);
            var provider = Context.DefaultScriptingProvider;
            try
            {
                AppContext.SetSwitch(flag, true);
                Assert.AreNotSame(provider, Context.DefaultScriptingProvider);
                Assert.ThrowsException<NotSupportedException>(() =>
                    Context.DefaultScriptingProvider.CreateScript(default, string.Empty));
            }
            finally
            {
                AppContext.SetSwitch(flag, previous);
            }
        }
    }
}
