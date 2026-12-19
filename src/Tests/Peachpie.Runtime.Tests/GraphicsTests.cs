using System;
using System.IO;
using ImageMagick;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Pchp.Core;
using Peachpie.Library.Graphics;
using static Peachpie.Library.Graphics.PhpGd2;

namespace Peachpie.Runtime.Tests
{
    [TestClass]
    public class GraphicsTests
    {
        [TestMethod]
        public void PixelsPreservePhpChannelOrderAndAlpha()
        {
            using var image = imagecreatetruecolor(5, 3);
            imagealphablending(image, false);
            var color = imagecolorallocatealpha(image, 240, 16, 8, 41);
            Assert.AreEqual(0x29f01008L, color);
            Assert.IsTrue(imagesetpixel(image, 2, 1, color));
            Assert.AreEqual(color, imagecolorat(image, 2, 1));
            Assert.AreEqual(0L, imagecolorat(image, 0, 0));
            Assert.AreEqual(-1L, imagecolorat(image, 5, 3));
            Assert.IsTrue(imageresolution(image, 144, 120));
            Assert.AreEqual(144L, imageresolution(image)[0].ToLong());
            Assert.AreEqual(120L, imageresolution(image)[1].ToLong());
        }

        [TestMethod]
        public void DrawFillCropResizeAndFlip()
        {
            using var image = imagecreatetruecolor(20, 10);
            Assert.IsTrue(imagerectangle(image, 1, 1, 8, 8, 0xff0000));
            Assert.IsTrue(imagefilltoborder(image, 4, 4, 0xff0000, 0x0080ff));
            Assert.AreEqual(0x0080ffL, imagecolorat(image, 5, 5));
            Assert.AreEqual(0L, imagecolorat(image, 10, 4));
            using var crop = imagecrop(image, new PhpArray { { "x", 4 }, { "y", 4 }, { "width", 8 }, { "height", 4 } });
            Assert.AreEqual(0x0080ffL, imagecolorat(crop, 0, 0));
            using var scaled = imagescale(crop, 16);
            Assert.AreEqual(8, imagesy(scaled));
            Assert.IsTrue(imageflip(scaled, IMG_FLIP_HORIZONTAL));
            Assert.AreEqual(0x0080ffL, imagecolorat(scaled, 15, 0));
            using var rotated = imagerotate(scaled, 90, 0);
            Assert.AreEqual(8, imagesx(rotated));
            Assert.AreEqual(16, imagesy(rotated));
            Assert.IsTrue(imagecopyresized(image, rotated, 0, 0, 0, 0, 4, 8, 8, 16));
            Assert.IsTrue(imagefilter(image, FilterTypes.GRAYSCALE));
            Assert.IsTrue(imagesetpixel(image, 0, 0, 0x123456));
            Assert.AreEqual(0x123456L, imagecolorat(image, 0, 0));
        }

        [TestMethod]
        public void TileAndShapeDrawing()
        {
            using var image = imagecreatetruecolor(24, 24);
            using var tile = imagecreatetruecolor(2, 2);
            Assert.IsTrue(imagefill(tile, 0, 0, 0xff0000));
            Assert.IsTrue(imagesettile(image, tile));
            Assert.IsTrue(imagefilledrectangle(image, 1, 1, 10, 10, IMG_COLOR_TILED));
            Assert.AreEqual(0xff0000L, imagecolorat(image, 5, 5));
            Assert.IsTrue(imagefilledellipse(image, 6, 6, 6, 6, 0x00ff00));
            Assert.AreEqual(0x00ff00L, imagecolorat(image, 6, 6));
            Assert.IsTrue(imagefilledpolygon(image, new PhpArray { 12, 12, 20, 12, 20, 20 }, 3, 0x0000ff));
            Assert.AreEqual(0x0000ffL, imagecolorat(image, 18, 14));
            Assert.IsTrue(imagearc(image, 10, 10, 8, 8, 0, 180, 0xffffff));
        }

        [TestMethod]
        public void IdentityTransformKeepsCanvas()
        {
            using var image = imagecreatetruecolor(8, 6);
            imagefill(image, 0, 0, 0x123456);
            using var result = imageaffine(image, new PhpArray { 1, 0, 0, 1, 0, 0 });
            Assert.AreEqual(8, imagesx(result));
            Assert.AreEqual(6, imagesy(result));
            Assert.AreEqual(0x123456L, imagecolorat(result, 3, 3));
        }

        [TestMethod]
        public void RenderText()
        {
            using var image = imagecreatetruecolor(100, 40);
            Assert.IsTrue(imagefontwidth(3) > 0);
            Assert.IsTrue(imagestring(image, 3, 0, 0, "Test", 0xffffff));
        }

        [TestMethod]
        public void PngPreservesAlpha()
        {
            using var ctx = Context.CreateEmpty();
            using var image = imagecreatetruecolor(4, 4);
            imagealphablending(image, false);
            imagesavealpha(image, true);
            imagesetpixel(image, 2, 1, 0x40123456);
            var path = Path.GetTempFileName();
            try
            {
                Assert.IsTrue(imagepng(ctx, image, path));
                using var decoded = imagecreatefrompng(ctx, path);
                Assert.AreEqual(0x40123456L, imagecolorat(decoded, 2, 1));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [DataTestMethod]
        [DataRow("png")]
        [DataRow("gif")]
        [DataRow("jpeg")]
        public void EncodeAndDecode(string format)
        {
            using var ctx = Context.CreateEmpty();
            using var image = imagecreatetruecolor(8, 5);
            imagefilledrectangle(image, 0, 0, 7, 4, 0xff0000);
            var path = Path.GetTempFileName();
            try
            {
                Assert.IsTrue(format switch
                {
                    "png" => imagepng(ctx, image, path),
                    "gif" => imagegif(ctx, image, path),
                    _ => imagejpeg(ctx, image, path)
                });
                using var decoded = imagecreatefromstring(File.ReadAllBytes(path));
                Assert.IsNotNull(decoded);
                Assert.AreEqual(8, imagesx(decoded));
                Assert.AreEqual(5, imagesy(decoded));
                Assert.IsTrue((imagecolorat(decoded, 1, 1) >> 16) >= 250);
                using var png = imagecreatefrompng(ctx, path);
                Assert.AreEqual(format == "png", png != null);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void ReadExifWithoutDecodingPixels()
        {
            using var ctx = Context.CreateEmpty();
            using var image = new MagickImage(MagickColors.White, 4, 4);
            var profile = new ExifProfile();
            profile.SetValue(ExifTag.Make, "Example Camera");
            profile.SetValue(ExifTag.Orientation, (ushort)6);
            image.SetProfile(profile);
            image.Orientation = Orientation.RightTop;
            var path = Path.GetTempFileName();
            try
            {
                image.Write(path, MagickFormat.Jpeg);
                Assert.AreEqual("Make", Exif.exif_tagname(0x010f));
                var data = Exif.exif_read_data(ctx, path);
                Assert.AreEqual("Example Camera", data["Make"].String);
                Assert.AreEqual(6L, data["Orientation"].ToLong());
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
