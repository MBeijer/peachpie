using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Core.Reflection;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class ReturnTypeTests
    {
        private int _calls;

        public bool? Echo(bool? value)
        {
            _calls++;
            return value;
        }

        [TestMethod]
        public void NullableCallbackPreservesFalseAndEvaluatesOnce()
        {
            using var context = Context.CreateEmpty();
            var echo = RoutineInfo.CreateUserRoutine(nameof(Echo), new[] { GetType().GetMethod(nameof(Echo)) });

            Assert.IsTrue(echo.Invoke(context, this, PhpValue.Null).IsNull);
            Assert.AreEqual(false, echo.Invoke(context, this, PhpValue.False).ToClr());
            Assert.AreEqual(true, echo.Invoke(context, this, PhpValue.True).ToClr());
            Assert.AreEqual(3, _calls);
        }

        public string EchoText(string value) => value;

        [TestMethod]
        public void StringCallbackDistinguishesNullEmptyAndBufferedText()
        {
            using var context = Context.CreateEmpty();
            var echo = RoutineInfo.CreateUserRoutine(nameof(EchoText), new[] { GetType().GetMethod(nameof(EchoText)) });

            Assert.IsTrue(echo.Invoke(context, this, PhpValue.Null).IsNull);
            Assert.AreEqual(string.Empty, echo.Invoke(context, this, PhpValue.Create(string.Empty)).ToClrValue());
            var text = new PhpString("café", " ☕");
            Assert.AreEqual("café ☕", echo.Invoke(context, this, PhpValue.Create(text)).ToClrValue());
        }

        [TestMethod]
        public void UnionValuesCanBeMatchedAndPassedBackToPhp()
        {
            var instance = new stdClass();
            var array = new PhpArray();
            Assert.IsNull(PhpValue.Null.ToClrValue());
            Assert.IsTrue(PhpValue.Create(long.MaxValue).ToClrValue() is long number && number == long.MaxValue);
            Assert.IsTrue(PhpValue.Create(0.5).ToClrValue() is double fraction && fraction == 0.5);
            Assert.IsTrue(PhpValue.False.ToClrValue() is false);
            Assert.AreEqual("text", PhpValue.Create("text").ToClrValue());
            Assert.AreSame(instance, PhpValue.FromClass(instance).ToClrValue());
            Assert.AreSame(array, PhpValue.Create(array).ToClrValue());

            byte[] bytes = { 0xff, 0, 0x80 };
            PhpValue binary = bytes;
            var roundTrip = PhpValue.FromClr(binary.ToClrValue());
            CollectionAssert.AreEqual(bytes, roundTrip.MutableString.ToBytes(Encoding.UTF8));
        }
    }
}
