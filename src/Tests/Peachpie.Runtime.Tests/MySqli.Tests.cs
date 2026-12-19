using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using Pchp.Core;
using Peachpie.Library.MySql.MySqli;
using ConnectFlags = Peachpie.Library.MySql.MySql.ConnectFlags;
using static Peachpie.Library.MySql.MySqli.Functions;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class MySqliTests
    {
        [TestMethod]
        public void PooledConnectionsResetSessionVariablesBetweenRequests()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            var settings = new MySqlConnectionStringBuilder(connectionString);
            var flags = ConnectFlags.Pooling;
            if (settings.SslMode != MySqlSslMode.None) flags |= ConnectFlags.SSL;

            mysqli Open(Context ctx) => mysqli_connect(ctx, settings.Server, settings.UserID,
                settings.Password, settings.Database, (int)settings.Port, flags: (int)flags);

            int thread;
            using (var ctx = Context.CreateConsole(string.Empty))
            {
                var link = Open(ctx);
                Assert.IsNotNull(link);
                thread = link.thread_id;
                Assert.IsTrue(link.real_query("SET @peachpie_session_probe = 42"), link.error);
            }

            using (var ctx = Context.CreateConsole(string.Empty))
            {
                var link = Open(ctx);
                Assert.IsNotNull(link);
                Assert.AreEqual(thread, link.thread_id);
                var result = (mysqli_result)link.query("SELECT @peachpie_session_probe").AsObject();
                Assert.IsTrue(result.fetch_row()[0].IsNull);
            }
        }

        [TestMethod]
        public void RealQueryTransfersItsResultOnce()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            using var ctx = Context.CreateConsole(string.Empty);
            using var connection = new MySqlConnection(connectionString);
            connection.Open();
            var link = mysqli_connect(ctx, connection);
            mysqli_report(ctx, ReportMode.Off);

            Assert.IsTrue(mysqli_store_result(link).IsFalse);
            Assert.IsTrue(mysqli_real_query(link, "SELECT 42 AS answer"));
            Assert.AreEqual(1, link.field_count);
            Assert.IsFalse(link.real_query("SELECT 1"));
            Assert.AreEqual(2014, link.errno);
            var result = (mysqli_result)mysqli_store_result(link).AsObject();
            Assert.AreEqual(42L, result.fetch_assoc()["answer"].ToLong());
            result.close();
            Assert.IsTrue(link.store_result().IsFalse);

            Assert.IsTrue(link.real_query("SELECT 1 WHERE FALSE"));
            Assert.AreEqual(0, ((mysqli_result)link.store_result().AsObject()).num_rows);
            Assert.IsTrue(link.real_query("DO 1"), link.error);
            Assert.IsTrue(link.store_result().IsFalse);
            Assert.AreEqual(0, link.errno);

            mysqli_report(ctx, ReportMode.Error | ReportMode.Strict);
            Assert.IsTrue(link.real_query("SELECT 1"));
            var error = Assert.ThrowsException<mysqli_sql_exception>(() => link.query("SELECT 2"));
            Assert.AreEqual(2014, error.getCode());
            Assert.IsInstanceOfType(link.store_result().AsObject(), typeof(mysqli_result));
            mysqli_report(ctx, ReportMode.Off);

            Assert.IsFalse(link.real_query("SELECT FROM"));
            Assert.AreNotEqual(0, link.errno);
            Assert.IsTrue(link.store_result().IsFalse);
            Assert.IsInstanceOfType(link.query("SELECT 1").AsObject(), typeof(mysqli_result));
            Assert.IsTrue(link.store_result().IsFalse);
            link.close();
        }
    }
}
