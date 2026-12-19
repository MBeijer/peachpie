using System;
using System.IO;
using ImageMagick;
using ImageMagick.Drawing;
using Pchp.Core;

namespace Peachpie.Library.Graphics
{
    internal sealed class PhpGdImageResource : PhpResource
    {
        internal MagickImage Image { get; private set; }
        internal MagickFormat Format { get; }
        internal bool IsIndexed => Format is MagickFormat.Gif or MagickFormat.Bmp;
        internal bool AlphaBlending;
        internal bool SaveAlpha;
        internal bool AntiAlias;
        internal MagickColor transparentColor;
        internal bool IsTransparentColSet;
        internal MagickImage Tile { get; private set; }

        internal PhpGdImageResource(MagickImage image, MagickFormat format) : base("gd")
        {
            Image = image;
            Format = format;
        }

        internal static PhpGdImageResource Decode(byte[] data, MagickFormat? expected = null)
        {
            var settings = RasterSettings(data);
            if (expected.HasValue && settings.Format != expected)
                throw new InvalidDataException();

            var image = new MagickImage(data, settings);
            try
            {
                // GD pixel access expects four channels, including for grayscale and indexed inputs.
                image.ColorSpace = ColorSpace.sRGB;
                image.ColorType = ColorType.TrueColorAlpha;
                image.ResetPage();
                return new PhpGdImageResource(image, settings.Format);
            }
            catch
            {
                image.Dispose();
                throw;
            }
        }

        // Restrict untrusted image input to raster codecs. Do not dispatch documents or scripts.
        internal static MagickReadSettings RasterSettings(byte[] data)
        {
            var format = MagickFormatInfo.Create(data)?.Format;
            if (format is not (MagickFormat.Bmp or MagickFormat.Gif or MagickFormat.Jpeg or
                MagickFormat.Png or MagickFormat.WebP or MagickFormat.Tiff or MagickFormat.Ico or
                MagickFormat.Pbm or MagickFormat.Pgm or MagickFormat.Ppm or MagickFormat.Qoi or MagickFormat.Tga))
                throw new InvalidDataException();

            return new MagickReadSettings { Format = format.Value, FrameIndex = 0, FrameCount = 1 };
        }

        internal void SetTile(PhpGdImageResource tile)
        {
            var copy = new MagickImage(tile.Image);
            Tile?.Dispose();
            Tile = copy;
        }

        internal IDrawables<byte> Stroke(MagickColor color)
        {
            var drawing = new Drawables().FillColor(MagickColors.None).StrokeColor(color).StrokeWidth(1);
            return AntiAlias ? drawing : drawing.DisableStrokeAntialias();
        }

        internal IDrawables<byte> Fill(MagickColor color, bool tiled)
        {
            var drawing = new Drawables().StrokeColor(MagickColors.None);
            if (!AntiAlias) drawing.DisableStrokeAntialias();
            if (!tiled || Tile == null) return drawing.FillColor(color);

            return drawing.PushPattern("tile", 0, 0, Tile.Width, Tile.Height)
                .Composite(0, 0, CompositeOperator.Over, Tile).PopPattern().FillPatternUrl("#tile");
        }

        internal MagickImage Crop(int x, int y, int width, int height)
        {
            var copy = new MagickImage(Image);
            try
            {
                copy.Extent(new MagickGeometry(x, y, checked((uint)width), checked((uint)height)), MagickColors.Transparent);
                copy.ResetPage();
                return copy;
            }
            catch
            {
                copy.Dispose();
                throw;
            }
        }

        protected override void FreeManaged()
        {
            Tile?.Dispose();
            Tile = null;
            Image?.Dispose();
            Image = null;
            base.FreeManaged();
        }

        internal static PhpGdImageResource ValidImage(PhpResource handle)
        {
            if (handle is PhpGdImageResource { IsValid: true, Image: not null } image)
                return image;

            PhpException.Throw(PhpError.Warning, Resources.image_resource_not_valid);
            return null;
        }
    }
}
