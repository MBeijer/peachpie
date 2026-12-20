using System;
using System.Diagnostics;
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
        public void InitialCharsetUsesTheHandshakeOnlyUntilTheFirstCommand()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            var settings = new MySqlConnectionStringBuilder(connectionString);
            var flags = ConnectFlags.Pooling;
            if (settings.SslMode != MySqlSslMode.None) flags |= ConnectFlags.SSL;

            using var scope = new Activity("charset test").Start();
            int commands = 0;
            using var listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "MySqlConnector",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStarted = activity =>
                {
                    if (activity.Parent == scope && activity.OperationName == "Execute") commands++;
                }
            };
            ActivitySource.AddActivityListener(listener);

            for (int i = 0; i < 2; i++)
            {
                using var ctx = Context.CreateConsole(string.Empty);
                var link = mysqli_connect(ctx, settings.Server, settings.UserID,
                    settings.Password, null, (int)settings.Port, flags: (int)flags);
                Assert.IsNotNull(link);
                commands = 0;
                Assert.IsTrue(mysqli_set_charset(link, "UTF8MB4"));
                Assert.AreEqual(0, commands);
                Assert.IsTrue(link.set_charset("utf8mb4"));
                Assert.AreEqual(1, commands);
                var expected = Charset(link);
                Assert.AreEqual("utf8mb4", expected[0].String);
                Assert.IsTrue(link.set_charset("latin1"));
                Assert.AreEqual("latin1", Charset(link)[0].String);
                Assert.IsTrue(link.set_charset("utf8mb4"));
                Assert.AreEqual(expected[1].String, Charset(link)[1].String);
                Assert.IsTrue(link.set_charset("latin1"));
                link.close();
            }

            static PhpArray Charset(mysqli link) =>
                ((mysqli_result)link.query("SELECT @@character_set_connection, @@collation_connection").AsObject()).fetch_row();
        }

        [TestMethod]
        public void ChangedOrBorrowedSessionsAlwaysApplyRequestedCharset()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            using var ctx = Context.CreateConsole(string.Empty);
            var settings = new MySqlConnectionStringBuilder(connectionString);
            var flags = settings.SslMode != MySqlSslMode.None ? ConnectFlags.SSL : ConnectFlags.None;
            var owned = mysqli_connect(ctx, settings.Server, settings.UserID,
                settings.Password, settings.Database, (int)settings.Port, flags: (int)flags);
            Assert.IsTrue(owned.real_query("SET NAMES latin1"));
            Assert.IsTrue(owned.set_charset("utf8mb4"));
            Assert.AreEqual("utf8mb4", ((mysqli_result)owned.query("SELECT @@character_set_client").AsObject()).fetch_row()[0].String);
            owned.close();

            using var host = new MySqlConnection(connectionString);
            host.Open();
            using var change = new MySqlCommand("SET NAMES latin1", host);
            using var check = new MySqlCommand("SELECT @@character_set_results", host);
            change.ExecuteNonQuery();
            var borrowed = mysqli_connect(ctx, host);
            Assert.IsTrue(borrowed.set_charset("utf8mb4"));
            Assert.AreEqual("utf8mb4", check.ExecuteScalar());
            borrowed.close();

            change.ExecuteNonQuery();
            var legacy = Peachpie.Library.MySql.MySql.mysql_connect(ctx, host);
            Assert.IsTrue(Peachpie.Library.MySql.MySql.mysql_set_charset(ctx, "utf8mb4", legacy));
            Assert.AreEqual("utf8mb4", check.ExecuteScalar());
        }

        [TestMethod]
        public void ConnectSelectsRequestedDatabaseAndReportsFailures()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            var settings = new MySqlConnectionStringBuilder(connectionString);
            var flags = ConnectFlags.Pooling;
            if (settings.SslMode != MySqlSslMode.None) flags |= ConnectFlags.SSL;

            using var ctx = Context.CreateConsole(string.Empty);
            mysqli_report(ctx, ReportMode.Off);
            var link = mysqli_init();
            bool Connect(string database) => link.real_connect(ctx, settings.Server, settings.UserID,
                settings.Password, database, (int)settings.Port, flags: (int)flags);

            Assert.IsFalse(Connect("missing_" + Guid.NewGuid().ToString("N")));
            Assert.AreNotEqual(0, link.connect_errno);
            Assert.IsFalse(string.IsNullOrEmpty(link.connect_error));

            Assert.IsTrue(Connect("information_schema"), link.connect_error);
            Assert.AreEqual(0, link.connect_errno);
            Assert.IsNull(link.connect_error);
            var row = ((mysqli_result)link.query("SELECT DATABASE()").AsObject()).fetch_row();
            Assert.AreEqual("information_schema", row[0].String);
            link.close();

            Assert.IsTrue(Connect(null), link.connect_error);
            Assert.IsTrue(((mysqli_result)link.query("SELECT DATABASE()").AsObject()).fetch_row()[0].IsNull);
            Assert.IsTrue(link.select_db("information_schema"));
            link.close();
        }

        [TestMethod]
        public void BufferedResultReleasesBorrowedConnectionBeforeFetch()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            using var ctx = Context.CreateConsole(string.Empty);
            using var connection = new MySqlConnection(connectionString);
            connection.Open();
            var link = mysqli_connect(ctx, connection);
            var result = (mysqli_result)link.query("SELECT 17 AS n UNION ALL SELECT 23").AsObject();

            // The host can run its own command while PHP holds the buffered rows.
            using (var command = new MySqlCommand("SELECT 42", connection))
            using (var reader = command.ExecuteReader())
            {
                Assert.AreEqual(2, result.num_rows);
                Assert.AreEqual(1, result.fetch_fields().Count);
                Assert.AreEqual(17L, result.fetch_assoc()["n"].ToLong());
                Assert.AreEqual(23L, result.fetch_column().ToLong());
                Assert.IsTrue(result.data_seek(0));
                Assert.AreEqual(17L, result.fetch_row()[0].ToLong());
                result.close();

                Assert.IsTrue(reader.Read());
                Assert.AreEqual(42, reader.GetInt32(0));
            }

            link.close();
            Assert.AreEqual(System.Data.ConnectionState.Open, connection.State);
        }

        [TestMethod]
        public void BufferedRowsKeepColumnKeysAcrossFetchModesAndSeeks()
        {
            var connectionString = Environment.GetEnvironmentVariable("PEACHPIE_TEST_MYSQL");
            if (string.IsNullOrEmpty(connectionString))
                Assert.Inconclusive("Set PEACHPIE_TEST_MYSQL to a test connection string.");

            using var ctx = Context.CreateConsole(string.Empty);
            using var connection = new MySqlConnection(connectionString);
            connection.Open();
            var link = mysqli_connect(ctx, connection);
            var result = (mysqli_result)link.query(
                "SELECT 1 AS col, 2 AS col, 3 AS `7`, NULL AS nullable_col UNION ALL SELECT 4, 5, 6, 'value'").AsObject();
            var first = result.fetch_assoc();
            Assert.AreEqual(3, first.Count);
            Assert.AreEqual(2L, first["col"].ToLong());
            Assert.AreEqual(3L, first[7].ToLong());
            Assert.IsTrue(first["nullable_col"].IsNull);

            var second = result.fetch_array();
            Assert.AreEqual(7, second.Count);
            Assert.AreEqual(4L, second[0].ToLong());
            Assert.AreEqual(5L, second["col"].ToLong());
            Assert.AreEqual(6L, second[7].ToLong());
            Assert.AreEqual("value", second["nullable_col"].ToString());
            Assert.IsNull(result.fetch_assoc());
            Assert.IsTrue(result.data_seek(0));
            var numeric = result.fetch_row();
            Assert.AreEqual(4, numeric.Count);
            Assert.AreEqual(1L, numeric[0].ToLong());
            Assert.AreEqual(2L, numeric[1].ToLong());
            Assert.IsTrue(numeric[3].IsNull);
            numeric.Add("appended");
            Assert.AreEqual("appended", numeric[4].String);
            Assert.AreEqual(5L, result.fetch_assoc()["col"].ToLong());
            result.close();

            var overlap = (mysqli_result)link.query("SELECT 7 AS `1`, 8 AS `0`, 9 AS label").AsObject();
            var both = overlap.fetch_array();
            Assert.AreEqual(4, both.Count);
            Assert.AreEqual(8L, both[0].ToLong());
            Assert.AreEqual(8L, both[1].ToLong());
            Assert.AreEqual(9L, both[2].ToLong());
            Assert.AreEqual(9L, both["label"].ToLong());
            both["label"] = "changed";
            Assert.IsTrue(overlap.data_seek(0));
            Assert.AreEqual(9L, overlap.fetch_assoc()["label"].ToLong());
            overlap.close();
            link.close();
        }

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
