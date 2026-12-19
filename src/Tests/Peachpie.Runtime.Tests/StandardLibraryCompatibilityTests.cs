using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Pchp.Library;
using Peachpie.Library.Graphics;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class StandardLibraryCompatibilityTests
    {
        sealed class FragmentedStream(byte[] data) : MemoryStream(data)
        {
            public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 1)]);
            public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, 1));
        }

        [TestMethod]
        public void ImageHeadersCanArriveOneByteAtATime()
        {
            using var stream = new FragmentedStream([0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10]);
            Assert.AreEqual(PhpImage.ImageType.PNG, PhpImage.DetectImageType(stream));
        }

        [TestMethod]
        public void TruncatedImageFieldsAreNotZeroPadded()
        {
            Assert.IsNull(PhpImage.getimagesizefromstring([0xff, 0x4f, 0xff, 0x51, 0, 0, 0, 0, 1]));
            Assert.IsNull(PhpImage.getimagesizefromstring([0xff, 0xd8, 0xff, 0xc0, 0]));
            Assert.IsNull(PhpImage.getimagesizefromstring([0xff, 0xd8, 0xff, 0xe0, 0, 5, 1], PhpAlias.Create(PhpValue.Null)));
        }

        [TestMethod]
        public void FileStatReportsTheActualFileSize()
        {
            using var ctx = Context.CreateEmpty();
            var path = typeof(StandardLibraryCompatibilityTests).Assembly.Location;
            Assert.AreEqual(new FileInfo(path).Length, PhpPath.stat(ctx, path)["size"].ToLong());
        }

        [TestMethod]
        public void CertificateTextExportHandlesRsaAndEcKeys()
        {
            using var ctx = Context.CreateEmpty();
            using var rsa = RSA.Create(2048);
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var now = DateTimeOffset.UtcNow;
            foreach (var (request, isRsa) in new[]
            {
                (new CertificateRequest("CN=test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1), true),
                (new CertificateRequest("CN=test", ec, HashAlgorithmName.SHA256), false)
            })
            {
                using var cert = request.CreateSelfSigned(now, now.AddMinutes(1));
                string output = null;
                Assert.IsTrue(OpenSSL.openssl_x509_export(ctx, cert.ExportCertificatePem(), ref output, notext: false));
                StringAssert.Contains(output, "-----BEGIN CERTIFICATE-----");
                Assert.AreEqual(isRsa, output.Contains("RSA Public-Key: (2048 bit)"));
            }
        }
    }
}
