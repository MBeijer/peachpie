using System;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using Pchp.Core;
using Pchp.Library.Streams;
using System.Drawing;
using ImageMagick;
using ImageMagick.Drawing;

namespace Peachpie.Library.Graphics
{
    [PhpExtension("gd")]
    public static class PhpGd2
    {
        #region GDVersionConstants

        /// <summary>
        /// The GD version PHP was compiled against.
        /// </summary>
        public const string GD_VERSION = "2.0.35";

        /// <summary>
        /// The GD major version PHP was compiled against.
        /// </summary>
        public const int GD_MAJOR_VERSION = 2;

        /// <summary>
        /// The GD minor version PHP was compiled against.
        /// </summary>
        public const int GD_MINOR_VERSION = 0;

        /// <summary>
        /// The GD release version PHP was compiled against.
        /// </summary>
        public const int GD_RELEASE_VERSION = 35;

        /// <summary>
        /// The GD "extra" version (beta/rc..) PHP was compiled against.
        /// </summary>
        public const string GD_EXTRA_VERSION = ""; //"beta";

        /// <summary>
        /// When the bundled version of GD is used, this is 1 otherwise it's set to 0.
        /// </summary>
        public const int GD_BUNDLED = 1;

        #endregion

        #region ImgType

        /// <summary>
        /// Image types enumeration, corresponds to IMGTYPE_ PHP constants.
        /// </summary>
        [Flags, PhpHidden]
        public enum ImgType
        {
            /// <summary>
            /// Used as a return value by <see cref="imagetypes"/>.
            /// </summary>
            GIF = 1,
            /// <summary>
            /// Used as a return value by <see cref="imagetypes"/>.
            /// </summary>
            JPG = JPEG,
            /// <summary>
            /// Used as a return value by <see cref="imagetypes"/>.
            /// </summary>
            JPEG = 2,
            /// <summary>
            /// Used as a return value by <see cref="imagetypes"/>.
            /// </summary>
            PNG = 4,
            /// <summary>
            /// Used as a return value by <see cref="imagetypes"/>.
            /// </summary>
            WBMP = 8,
            /// <summary>
            /// Used as a return value by <see cref="imagetypes"/>.
            /// </summary>
            XPM = 16,

            WEBP = 32,

            BMP = 64,

            TGA = 128,

            /// <summary>
            /// A combination of IMG_ constants that are supported.
            /// </summary>
            Supported = GIF | JPEG | PNG,

            /// <summary>
            /// Unknown image type.
            /// </summary>
            Unknown = -1
        }

        public const int IMG_JPEG = (int)ImgType.JPEG;
        public const int IMG_GIF = (int)ImgType.GIF;
        public const int IMG_JPG = (int)ImgType.JPG;
        public const int IMG_PNG = (int)ImgType.PNG;
        public const int IMG_WBMP = (int)ImgType.WBMP;
        public const int IMG_XPM = (int)ImgType.XPM;
        public const int IMG_WEBP = (int)ImgType.WEBP;
        public const int IMG_BMP = (int)ImgType.BMP;
        public const int IMG_TGA = (int)ImgType.TGA;

        #endregion

        #region IMG_GD2_*

        /// <summary>
        /// A type constant used by the imagegd2() function.
        /// </summary>
        public const int IMG_GD2_RAW = 1;

        /// <summary>
        /// A type constant used by the imagegd2() function.
        /// </summary>
        public const int IMG_GD2_COMPRESSED = 2;

        #endregion

        #region FilledArcStyles

        /// <summary>
        /// Filled Arc Style types enumeration
        /// </summary>
        [Flags]
        public enum FilledArcStyles
        {
            /// <summary>
            /// A style constant used by the <see cref="imagefilledarc"/> function.
            /// This constant has the same value as IMG_ARC_PIE.
            /// </summary>
            ROUNDED = PIE,

            /// <summary>
            /// A style constant used by the <see cref="imagefilledarc"/> function.
            /// </summary>
            PIE = 0,

            /// <summary>
            /// A style constant used by the <see cref="imagefilledarc"/> function.
            /// </summary>
            CHORD = 1,

            /// <summary>
            /// A style constant used by the <see cref="imagefilledarc"/> function.
            /// </summary>
            NOFILL = 2,

            /// <summary>
            /// A style constant used by the <see cref="imagefilledarc"/> function.
            /// </summary>
            EDGED = 4,
        }

        public const int IMG_ARC_ROUNDED = (int)FilledArcStyles.ROUNDED;
        public const int IMG_ARC_PIE = (int)FilledArcStyles.PIE;
        public const int IMG_ARC_CHORD = (int)FilledArcStyles.CHORD;
        public const int IMG_ARC_NOFILL = (int)FilledArcStyles.NOFILL;
        public const int IMG_ARC_EDGED = (int)FilledArcStyles.EDGED;

        #endregion

        #region ColorValues

        /// <summary>
        /// Special Image Color values enumeration.
        /// </summary>
        public enum ColorValues
        {
            /// <summary>
            /// Special color option which can be used instead of color allocated with <see cref="imagecolorallocate"/> or <see cref="imagecolorallocatealpha"/>.
            /// </summary>
            STYLED = -2,

            /// <summary>
            /// Special color option which can be used instead of color allocated with <see cref="imagecolorallocate"/> or <see cref="imagecolorallocatealpha"/>.
            /// </summary>
            BRUSHED = -3,

            /// <summary>
            /// Special color option which can be used instead of color allocated with <see cref="imagecolorallocate"/> or <see cref="imagecolorallocatealpha"/>.
            /// </summary>
            STYLEDBRUSHED = -4,

            /// <summary>
            /// Special color option which can be used in stead of color allocated with <see cref="imagecolorallocate"/> or <see cref="imagecolorallocatealpha"/>.
            /// </summary>
            TILED = -5,

            /// <summary>
            /// Special color option which can be used in stead of color allocated with <see cref="imagecolorallocate"/> or <see cref="imagecolorallocatealpha"/>.
            /// </summary>
            TRANSPARENT = -6
        }

        public const int IMG_COLOR_STYLED = (int)ColorValues.STYLED;
        public const int IMG_COLOR_BRUSHED = (int)ColorValues.BRUSHED;
        public const int IMG_COLOR_STYLEDBRUSHED = (int)ColorValues.STYLEDBRUSHED;
        public const int IMG_COLOR_TILED = (int)ColorValues.TILED;
        public const int IMG_COLOR_TRANSPARENT = (int)ColorValues.TRANSPARENT;

        #endregion

        #region FilterTypes

        /// <summary>
        /// Filled Arc Style types enumeration
        /// </summary>
        public enum FilterTypes
        {
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            NEGATE,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            GRAYSCALE,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            BRIGHTNESS,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            CONTRAST,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            COLORIZE,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            EDGEDETECT,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            EMBOSS,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            GAUSSIAN_BLUR,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            SELECTIVE_BLUR,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            MEAN_REMOVAL,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            SMOOTH,
            /// <summary>
            /// Special GD filter used by the <see cref="imagefilter"/> function.
            /// </summary>
            PIXELATE,
        }

        public const int IMG_FILTER_NEGATE = (int)FilterTypes.NEGATE;
        public const int IMG_FILTER_GRAYSCALE = (int)FilterTypes.GRAYSCALE;
        public const int IMG_FILTER_BRIGHTNESS = (int)FilterTypes.BRIGHTNESS;
        public const int IMG_FILTER_CONTRAST = (int)FilterTypes.CONTRAST;
        public const int IMG_FILTER_COLORIZE = (int)FilterTypes.COLORIZE;
        public const int IMG_FILTER_EDGEDETECT = (int)FilterTypes.EDGEDETECT;
        public const int IMG_FILTER_EMBOSS = (int)FilterTypes.EMBOSS;
        public const int IMG_FILTER_GAUSSIAN_BLUR = (int)FilterTypes.GAUSSIAN_BLUR;
        public const int IMG_FILTER_SELECTIVE_BLUR = (int)FilterTypes.SELECTIVE_BLUR;
        public const int IMG_FILTER_MEAN_REMOVAL = (int)FilterTypes.MEAN_REMOVAL;
        public const int IMG_FILTER_SMOOTH = (int)FilterTypes.SMOOTH;
        public const int IMG_FILTER_PIXELATE = (int)FilterTypes.PIXELATE;

        #endregion

        /// <summary>
        /// Retrieve information about the currently installed GD library
        /// </summary>
        /// <returns></returns>
        public static PhpArray gd_info()
        {
            var array = new PhpArray(13);

            array.Add("GD Version", "bundled (2.0 compatible)");
            array.Add("FreeType Support", true);
            array.Add("FreeType Linkage", "with TTF library");
            array.Add("T1Lib Support", false);
            array.Add("GIF Read Support", true);
            array.Add("GIF Create Support", true);
            array.Add("JPEG Support", true);
            array.Add("JPG Support", true);
            array.Add("PNG Support", true);
            array.Add("WBMP Support", false);
            array.Add("XPM Support", false);
            array.Add("XBM Support", false);
            array.Add("JIS-mapped Japanese Font Support", false); // Maybe is true because of .net unicode strings?

            return array;
        }

        /// <summary>
        /// Return the types of images supported in a bitfield of <c>IMG_*</c> constants.
        /// </summary> 
        public static int imagetypes()
        {
            return (int)ImgType.Supported;
        }

        #region imagecopyresampled, imagecopyresized

        /// <summary>
        /// Copy and resize part of an image using resampling to help ensure clarity.
        /// </summary> 
        public static bool imagecopyresampled(PhpResource dst_im, PhpResource src_im,
            int dst_x, int dst_y, int src_x, int src_y, int dst_w, int dst_h, int src_w, int src_h)
        {
            return ImageCopyAndResize(dst_im, src_im,
                dst_x, dst_y, src_x, src_y,
                dst_w, dst_h, src_w, src_h,
                FilterType.Cubic);
        }

        /// <summary>
        /// Copy and resize part of an image.
        /// </summary> 
        public static bool imagecopyresized(PhpResource dst_im, PhpResource src_im,
            int dst_x, int dst_y, int src_x, int src_y, int dst_w, int dst_h, int src_w, int src_h)
        {
            return ImageCopyAndResize(dst_im, src_im,
                dst_x, dst_y, src_x, src_y,
                dst_w, dst_h, src_w, src_h,
                FilterType.Point);
        }

        static bool ImageCopyAndResize(PhpResource dst_im, PhpResource src_im,
            int dst_x, int dst_y, int src_x, int src_y, int dst_w, int dst_h,
            int src_w, int src_h, FilterType resampler)
        {
            var dst_img = PhpGdImageResource.ValidImage(dst_im);
            var src_img = PhpGdImageResource.ValidImage(src_im);

            if (dst_img == null || src_img == null)
            {
                return false;
            }

            if (dst_w == 0 || dst_h == 0)
            {
                return true;
            }

            bool flip_w = false;
            bool flip_h = false;

            // normalize position
            if (dst_w < 0)
            {
                dst_x += dst_w + 1;
                dst_w = -dst_w;
                flip_w = !flip_w;
            }

            if (dst_h < 0)
            {
                dst_y += dst_h + 1;
                dst_h = -dst_h;
                flip_h = !flip_h;
            }

            if (src_w < 0)
            {
                src_x += src_w + 1;
                src_w = -src_w;
                flip_w = !flip_w;
            }

            if (src_h < 0)
            {
                src_y += src_h + 1;
                src_h = -src_h;
                flip_h = !flip_h;
            }

            //
            if (src_w <= 0 || src_h <= 0) return false;
            using var cropped = src_img.Crop(src_x, src_y, src_w, src_h);
            Resize(cropped, dst_w, dst_h, resampler);
            if (flip_w) cropped.Flop();
            if (flip_h) cropped.Flip();
            dst_img.Image.Composite(cropped, dst_x, dst_y, CompositeOperator.Over);

            return true;
        }

        #endregion

        #region imagecreate*

        /// <summary>
        /// Create a new image
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreate(int x_size, int y_size)
        {
            return imagecreatecommon(x_size, y_size, MagickColors.White, MagickFormat.Bmp);
        }

        /// <summary>
        /// Create a new true color image
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatetruecolor(int x_size, int y_size)
        {
            return imagecreatecommon(x_size, y_size, MagickColors.Black, MagickFormat.Png);
        }

        static PhpGdImageResource imagecreatecommon(int x_size, int y_size, MagickColor background, MagickFormat format)
        {
            if (x_size <= 0 || y_size <= 0)
            {
                PhpException.Throw(PhpError.Warning, string.Format(Resources.invalid_image_dimensions));
                return null;
            }

            var image = new MagickImage(background, (uint)x_size, (uint)y_size)
            {
                ColorType = ColorType.TrueColorAlpha,
                Density = new Density(96)
            };
            return new PhpGdImageResource(image, format) { AlphaBlending = true };
        }

        /// <summary>
        /// Create a new image from the image stream in the string
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromstring(byte[] image)
        {
            if (image == null || image.Length == 0)
            {
                PhpException.Throw(PhpError.Warning, Resources.empty_string_or_invalid_image);
                return null;
            }

            try
            {
                return PhpGdImageResource.Decode(image);
            }
            catch
            {
                PhpException.Throw(PhpError.Warning, Resources.empty_string_or_invalid_image);
                return null;
            }
        }

        /// <summary>
        /// Create a new image from GD file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromgd(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename);
        }

        /// <summary>
        /// Create a new image from GD2 file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromgd2(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename);
        }

        /// <summary>
        /// Create a new image from a given part of GD2 file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromgd2part(Context ctx, string filename, int srcX, int srcY, int width, int height)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Create a new image from GIF file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromgif(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename, MagickFormat.Gif);
        }

        /// <summary>
        /// Create a new image from JPEG file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromjpeg(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename, MagickFormat.Jpeg);
        }

        /// <summary>
        /// Create a new image from PNG file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefrompng(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename, MagickFormat.Png);
        }

        /// <summary>
        /// Create a new image from WBMP file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromwbmp(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename);
        }

        /// <summary>
        /// Create a new image from XBM file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromxbm(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename);
        }

        /// <summary>
        /// Create a new image from XPM file or URL.
        /// </summary> 
        [return: CastToFalse]
        public static PhpResource imagecreatefromxpm(Context ctx, string filename)
        {
            return imagercreatefromfile(ctx, filename);
        }

        static PhpGdImageResource imagercreatefromfile(Context ctx, string filename, MagickFormat? formatOpt = null)
        {
            if (string.IsNullOrEmpty(filename))
            {
                PhpException.Throw(PhpError.Warning, Resources.filename_cannot_be_empty);
                return null;
            }

            var data = Utils.ReadPhpBytes(ctx, filename);
            if (data == null || data.Length == 0) return null;
            try
            {
                return PhpGdImageResource.Decode(data, formatOpt);
            }
            catch (Exception ex) when (ex is MagickException or InvalidDataException)
            {
                return null;
            }
        }

        #endregion

        /// <summary>
        /// Destroy an image
        /// </summary> 
        public static bool imagedestroy(PhpResource im)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return false;
            }
            else
            {
                img.Dispose();
                return true;
            }
        }

        /// <summary>
        /// Gets image width.
        /// </summary> 
        [return: CastToFalse]
        public static int imagesx(PhpResource im)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return -1;

            return (int)img.Image.Width;
        }

        /// <summary>
        /// Gets image height.
        /// </summary> 
        [return: CastToFalse]
        public static int imagesy(PhpResource im)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return -1;

            return (int)img.Image.Height;
        }

        /// <summary>
        /// Turn alpha blending mode on or off for the given image
        /// </summary> 
        public static bool imagealphablending(PhpResource im, bool blendmode)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null || img.IsIndexed)
            {
                return false;
            }

            // In PHP AlphaBlending is supported only in True color images
            if (!img.IsIndexed)
            {
                img.AlphaBlending = blendmode;
            }

            return true;
        }

        /// <summary>
        /// return true if the image uses truecolor
        /// </summary> 
        public static bool imageistruecolor(PhpResource im)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            return !img.IsIndexed;
        }

        #region imagecolorallocate, imagecolorallocatealpha

        /// <summary>
        /// Allocate a color for an image
        /// </summary> 
        public static long imagecolorallocate(PhpResource im, int red, int green, int blue)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return -1; // TODO: false

            //TODO: In non-truecolor images allocate the color
            return RGBA(red, green, blue);
        }

        /// <summary>
        /// Allocate a color with an alpha level.  Works for true color and palette based images.
        /// </summary>
        public static long imagecolorallocatealpha(PhpResource im, int red, int green, int blue, int alpha)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return -1;// TODO: false

            //TODO: In non-truecolor images allocate the color
            return RGBA(red, green, blue, alpha);
        }

        #endregion

        #region Helpers

        /// <summary>
        /// RGBA values to PHP Color format.
        /// </summary>
        static long RGBA(long red, long green, long blue, long transparency = 0)
        {
            return (transparency << 24)
                | ((red & 0x0000FF) << 16)
                | ((green & 0x0000FF) << 8)
                | (blue & 0x0000FF);
        }

        // PHP packs ARGB with 0 for opaque and 127 for transparent.
        static MagickColor FromRGBA(long color)
        {
            if (color == (long)ColorValues.TRANSPARENT) return MagickColors.Transparent;
            var transparency = (int)(color >> 24) & 127;
            byte alpha = transparency == 127 ? (byte)0 : (byte)(255 - transparency * 2);
            return new MagickColor((byte)(color >> 16), (byte)(color >> 8), (byte)color, alpha);
        }

        static long RgbaToPHPColor(this IMagickColor<byte> color) =>
            RGBA(color.R, color.G, color.B, color.GetPhpTransparency());

        static int GetPhpTransparency(this IMagickColor<byte> color) => (255 - color.A) / 2;

        static void Resize(MagickImage image, int width, int height, FilterType filter)
        {
            image.FilterType = filter;
            image.Resize(new MagickGeometry((uint)width, (uint)height) { IgnoreAspectRatio = true });
        }

        static IDrawables<byte> BuiltInFont(int id)
        {
            var file = id == 3 || id >= 5 ? "IBMPlexMono-Bold.ttf" : "IBMPlexMono-Regular.ttf";
            return new Drawables().Font(Path.Combine(AppContext.BaseDirectory, "Peachpie.GD", file))
                .FontPointSize(id <= 1 ? 8 : id <= 3 ? 12 : 16);
        }

        #endregion

        /// <summary>
        /// Draws a pixel at the specified coordinate.
        /// </summary>
        public static bool imagesetpixel(PhpResource im, int x, int y, long color)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return false;
            }

            var image = img.Image;

            if (x < 0 || y < 0 || x >= image.Width || y >= image.Height)
            {
                return false;
            }

            var pixel = FromRGBA(color);
            using var pixels = image.GetPixels();
            pixels.SetPixel(x, y, new byte[] { pixel.R, pixel.G, pixel.B, pixel.A });

            return true;
        }

        /// <summary>
        /// Returns the index of the color of the pixel at the specified location in the image specified by image.
        /// </summary>
        public static long imagecolorat(PhpResource im, int x, int y)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return -1;
            }

            var image = img.Image;
            if (x < 0 || y < 0 || x >= image.Width || y >= image.Height) return -1;
            using var pixels = image.GetPixels();
            return pixels.GetPixel(x, y).ToColor().RgbaToPHPColor();
        }

        /// <summary>
        /// Enable or disable interlace.
        /// </summary>
        public static int imageinterlace(PhpResource image, bool interlace = false)
        {
            PhpException.FunctionNotSupported("imageinterlace");
            return 0; // false
        }

        /// <summary>
        /// Should antialias functions be used or not.
        /// </summary>
        /// <remarks>Always enabled.</remarks>
        public static bool imageantialias(PhpResource image, bool enabled)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img != null)
            {
                img.AntiAlias = enabled;
                return true;
            }

            //
            return false;
        }

        #region imagefilter

        /// <summary>
        /// Applies a filter to an image.
        /// </summary>
        public static bool imagefilter(PhpResource image, FilterTypes filtertype, int arg1 = 0, int arg2 = 0, int arg3 = 0, int arg4 = 0)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img != null)
            {
                switch (filtertype)
                {
                    case FilterTypes.GRAYSCALE:
                        img.Image.Grayscale();
                        img.Image.ColorSpace = ColorSpace.sRGB;
                        img.Image.ColorType = ColorType.TrueColorAlpha;
                        return true;

                    case FilterTypes.CONTRAST:
                        // -100 = max contrast, 0 = no change, +100 = min contrast (note the direction!)
                        img.Image.BrightnessContrast(new Percentage(0), new Percentage(-Math.Clamp(arg1, -100, 100)), Channels.RGB);
                        return true;

                    case FilterTypes.BRIGHTNESS:
                        // -255 = min brightness, 0 = no change, +255 = max brightness
                        img.Image.Evaluate(Channels.RGB, EvaluateOperator.Add, Math.Clamp(arg1, -255, 255));
                        return true;

                    case FilterTypes.NEGATE:
                        img.Image.Negate(Channels.RGB);
                        return true;

                    case FilterTypes.GAUSSIAN_BLUR:
                        img.Image.GaussianBlur(0, Math.Max(1, arg1));
                        return true;

                    case FilterTypes.COLORIZE:
                        // Adds(subtracts) specified RGB values to each pixel.
                        // The valid range for each color is -255...+ 255, not 0...255.The correct order is red, green, blue.
                        // -255 = min, 0 = no change, +255 = max
                        return false;

                    case FilterTypes.SMOOTH:
                        // Applies a 9 - cell convolution matrix where center pixel has the weight arg1 and others weight of 1.0.
                        // The result is normalized by dividing the sum with arg1 + 8.0(sum of the matrix).
                        // Any float is accepted, large value(in practice: 2048 or more) = no change
                        return false;

                    default:
                        // argument exception
                        Debug.Fail("Not Implemented: imagefilter(" + filtertype.ToString() + ")");
                        break;
                }
            }

            return false;
        }

        #endregion

        #region imagesavealpha

        /// <summary>
        /// Include alpha channel to a saved image
        /// </summary> 
        public static bool imagesavealpha(PhpResource im, bool on)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            img.SaveAlpha = on;

            return true;
        }

        #endregion

        #region imagerotate

        /// <summary>
        /// Rotates the image image using the given angle in degrees.
        /// The center of rotation is the center of the image, and the rotated image may have different dimensions than the original image.
        /// </summary>
        [return: CastToFalse]
        public static PhpResource imagerotate(PhpResource im, double angle, int bgcolor, bool ignore_transparent = false)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return null;
            }

            //
            var rotated = new MagickImage(img.Image) { BackgroundColor = FromRGBA(bgcolor) };
            rotated.Rotate(-angle);
            rotated.ResetPage();
            return new PhpGdImageResource(rotated, img.Format);
        }

        #endregion

        #region imagerectangle, imagefilledrectangle

        /// <summary>
        /// Draw a rectangle
        /// </summary> 
        public static bool imagerectangle(PhpResource im, int x1, int y1, int x2, int y2, long col)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return false;
            }

            img.Stroke(FromRGBA(col)).Rectangle(x1, y1, x2, y2).Draw(img.Image);

            return true;
        }

        /// <summary>
        /// Draw a filled rectangle
        /// </summary> 
        public static bool imagefilledrectangle(PhpResource im, int x1, int y1, int x2, int y2, long col)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return false;
            }

            img.Fill(FromRGBA(col), col == IMG_COLOR_TILED).Rectangle(x1, y1, x2, y2).Draw(img.Image);

            return true;
        }

        #endregion

        #region imagesettile

        /// <summary>
        /// Set the tile image to $tile when filling $image with the "IMG_COLOR_TILED" color
        /// </summary> 
        public static bool imagesettile(PhpResource image, PhpResource tile)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return false;
            }

            var imgTile = PhpGdImageResource.ValidImage(tile);
            if (imgTile == null)
            {
                return false;
            }

            img.SetTile(imgTile);
            return true;
        }

        #endregion

        #region imagettftext

        static PhpArray/*[8]*/imagettf(Context ctx, PhpGdImageResource img, double size, double angle, int x, int y, long color, string font_file, string text)
        {
            if (string.IsNullOrEmpty(font_file))
            {
                PhpException.Throw(PhpError.Warning, Resources.filename_cannot_be_empty);
                return null;
            }

            var path = Path.GetFullPath(font_file, ctx.WorkingDirectory);
            if (!File.Exists(path))
            {
                PhpException.Throw(PhpError.Warning, Resources.invalid_font_filename, font_file);
                return null;
            }

            var matrix = Matrix3x2.CreateRotation((float)(-angle * Math.PI / 180));
            matrix.Translation = new Vector2(x, y);
            float width, height;
            try
            {
                var drawing = new Drawables().Font(path).FontPointSize(size);
                var metrics = drawing.FontTypeMetrics(text);
                width = (float)metrics.TextWidth;
                height = (float)metrics.TextHeight;
                if (img != null)
                {
                    if (color < 0) drawing.DisableTextAntialias();
                    drawing.FillColor(FromRGBA(Math.Abs(color))).Translation(x, y)
                        .Rotation(-angle).Text(0, 0, text).Draw(img.Image);
                }
            }
            catch (MagickException)
            {
                PhpException.Throw(PhpError.Warning, Resources.invalid_font_filename, font_file);
                return null;
            }

            // calculate drawn text boundaries:
            var pts = new Vector2[]
            {
                new Vector2(0, 0),
                new Vector2(width, 0),
                new Vector2(width, -height),
                new Vector2(0, -height),
            };

            for (int i = 0; i < pts.Length; i++)
            {
                pts[i] = Vector2.Transform(pts[i], matrix);
            }

            return new PhpArray(8)
            {
                pts[0].X,
                pts[0].Y,

                pts[1].X,
                pts[1].Y,

                pts[2].X,
                pts[2].Y,

                pts[3].X,
                pts[3].Y,
            };
        }

        /// <summary>
        /// Write text to the image using a TrueType font
        /// </summary> 
        [return: CastToFalse]
        public static PhpArray imagettftext(Context ctx, PhpResource im, double size, double angle, int x, int y, long color, string font_file, string text)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img != null)
            {
                return imagettf(ctx, img, size, angle, x, y, color, font_file, text);
            }
            else
            {
                return null;
            }
        }

        /// <summary>
        /// Give the bounding box of a markerName using fonts via freetype2
        /// </summary>
        public static PhpArray imageftbbox(Context ctx, double size, double angle, string font_file, string text, PhpArray extrainfo = null)
        {
            if (extrainfo != null && extrainfo.TryGetValue("linespacing", out var linespacing))
            {
                PhpException.ArgumentValueNotSupported(nameof(extrainfo), "linespacing");
            }

            return imagettf(ctx, null, size, angle, 0, 0, 0, font_file, text) ?? throw new ArgumentException();
        }

        /// <summary>
        /// Give the bounding box of a markerName using fonts via freetype2
        /// </summary>
        public static PhpArray imagettfbbox(Context ctx, double size, double angle, string font_file, string text)
        {
            return imagettf(ctx, null, size, angle, 0, 0, 0, font_file, text) ?? throw new ArgumentException();
        }

        #endregion

        /// <summary>
        /// Draws a line between the two given points.
        /// </summary>
        public static bool imageline(PhpResource im, int x1, int y1, int x2, int y2, int color)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img != null)
            {
                img.Stroke(FromRGBA(color)).Line(x1, y1, x2, y2).Draw(img.Image);

                return true;
            }
            else
            {
                return false;
            }
        }

        #region imagecopy, imagecopymerge

        /// <summary>
        /// Copy a part of <paramref name="src_im"/> onto <paramref name="dst_im"/> starting at the x,y coordinates src_x, src_y with a width of src_w and a height of src_h.
        /// The portion defined will be copied onto the x,y coordinates, dst_x and dst_y.
        /// </summary>
        public static bool imagecopy(PhpResource dst_im, PhpResource src_im, int dst_x, int dst_y, int src_x, int src_y, int src_w, int src_h)
        {
            return imagecopy(dst_im, src_im, dst_x, dst_y, src_x, src_y, src_w, src_h, 1.0f);
        }

        /// <summary>
        /// Merge one part of an image with another.
        /// </summary> 
        public static bool imagecopymerge(PhpResource dst_im, PhpResource src_im, int dst_x, int dst_y, int src_x, int src_y, int src_w, int src_h, int pct)
        {
            return imagecopy(dst_im, src_im, dst_x, dst_y, src_x, src_y, src_w, src_h, pct * 0.01f);
        }

        static bool imagecopy(PhpResource dst_im, PhpResource src_im, int dst_x, int dst_y, int src_x, int src_y, int src_w, int src_h, float opacity = 1.0f)
        {
            var dst = PhpGdImageResource.ValidImage(dst_im);
            var src = PhpGdImageResource.ValidImage(src_im);

            if (src == null || dst == null)
            {
                return false;
            }

            if (src_w <= 0 || src_h <= 0 || opacity <= 0)
            {
                // nothing to do
                return true;
            }

            try
            {
                using var cropped = src.Crop(src_x, src_y, src_w, src_h);
                if (opacity < 1)
                    cropped.Evaluate(Channels.Alpha, EvaluateOperator.Multiply, opacity);
                dst.Image.Composite(cropped, dst_x, dst_y, CompositeOperator.Over);
            }
            catch (Exception ex)
            {
                PhpException.Throw(PhpError.Warning, ex.Message);
                return false;
            }

            return true;
        }

        #endregion

        /// <summary>
        /// Output WBMP image to browser or file
        /// </summary> 
        public static bool image2wbmp(Context ctx, PhpResource im, PhpValue to = default(PhpValue), int threshold = 0)
        {
            throw new NotImplementedException();
            //return imagesave(ctx, im, filename, (img, stream) => img.SaveAsWirelessBmp(stream));
        }

        /// <summary>
        /// Output JPEG image to browser or a file.
        /// </summary> 
        public static bool imagejpeg(Context ctx, PhpResource im, PhpValue to = default(PhpValue), int quality = 75)
        {
            return imagesave(ctx, im, to, (img, stream) =>
            {
                img.Quality = (uint)Math.Clamp(quality, 1, 100);
                img.Write(stream, MagickFormat.Jpeg);
            });
        }

        /// <summary>
        /// Output GD image to browser or file
        /// </summary> 
        public static bool imagegd(PhpResource im)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Output GD2 image to browser or file
        /// </summary> 
        public static bool imagegd2(Context ctx, PhpResource im, PhpValue to = default(PhpValue), int chunk_size = 128, int type = IMG_GD2_RAW)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Output GIF image to browser or file
        /// </summary> 
        public static bool imagegif(Context ctx, PhpResource im, PhpValue to = default(PhpValue))
        {
            return imagesave(ctx, im, to, (img, stream) => img.Write(stream, MagickFormat.Gif));
        }

        /// <summary>
        /// Output PNG image to browser or file or a stream.
        /// </summary> 
        public static bool imagepng(Context ctx, PhpResource im, PhpValue to = default(PhpValue), int quality = 6, int filters = 0)
        {
            return imagesave(ctx, im, to, (img, stream) =>
            {
                img.Settings.SetDefine(MagickFormat.Png, "compression-level", Math.Clamp(quality, 0, 9).ToString());
                img.Write(stream, MagickFormat.Png);
            });
        }

        /// <summary>
        /// Internal image save.
        /// </summary>
        /// <param name="ctx">Runtime context.</param>
        /// <param name="im">Image resource.</param>
        /// <param name="to">Optional. Filename or stream. If not specified, the function saves the image to output stream.</param>
        /// <param name="saveaction">Callback that actually saves the image to given stream. Called when all checks pass.</param>
        /// <returns>True if save succeeded.</returns>
        static bool imagesave(Context ctx, PhpResource im, PhpValue to/* = null*/, Action<MagickImage, Stream> saveaction)
        {
            Debug.Assert(saveaction != null);

            // check the gd2 resource
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return false;
            }

            try
            {
                using var output = new MagickImage(img.Image);
                // not specified stream or filename -> save to the output stream
                if (Operators.IsEmpty(to)) // ~ is default or empty
                {
                    using (var ms = new MemoryStream())
                    {
                        saveaction(output, ms);

                        // use WriteAsync() always
                        ms.Position = 0;
                        ms.CopyToAsync(ctx.OutputStream).GetAwaiter().GetResult();
                    }
                    return true;
                }

                // filename specified?
                var filename = to.ToStringOrNull();
                if (filename != null)
                {
                    using (var stream = File.Create(System.IO.Path.Combine(ctx.WorkingDirectory, filename)))
                    {
                        saveaction(output, stream);
                    }

                    return true;
                }

                // to a PHP stream ?
                // validate the stream resource, outputs warning in case of invalid resource
                var phpstream = PhpStream.GetValid(to.AsObject() as PhpResource, FileAccess.Write);
                if (phpstream == null)
                {
                    return false;
                }

                // save image to byte[] and pass it to php stream

                using (var ms = new MemoryStream())
                {
                    saveaction(output, ms);

                    phpstream.WriteBytes(ms.ToArray());
                    phpstream.Flush();
                }

                // stream is closed after the operation
                phpstream.Dispose();
            }
            catch
            {
                return false;
            }

            return true;
        }

        #region imageconvolution

        /// <summary>
        /// Apply a 3x3 convolution matrix, using coefficient div and offset
        /// </summary>
        public static PhpResource imageconvolution(PhpResource src_im, PhpArray matrix3x3, double div, double offset)
        {
            PhpException.FunctionNotSupported("imageconvolution");
            return null;
        }

        #endregion

        #region imagecolortransparent

        /// <summary>
        /// Define a color as transparent
        /// </summary>
        public static long imagecolortransparent(PhpResource im)
        {
            PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return -1;

            if (img.IsTransparentColSet == false)
            {
                return -1;
            }

            return img.transparentColor.RgbaToPHPColor();
        }

        /// <summary>
        /// Define a color as transparent
        /// </summary>
        public static long imagecolortransparent(PhpResource im, long col)
        {
            PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return -1;

            img.transparentColor = FromRGBA(col);
            img.IsTransparentColSet = true;

            return col;
        }

        #endregion

        #region imagecolorsforindex

        /// <summary>
        /// Get the colors for an index
        /// </summary>
        public static PhpArray imagecolorsforindex(PhpResource im, long col)
        {
            var rgba = FromRGBA(col);

            return new PhpArray(4)
            {
                { "red", rgba.R },
                { "green", rgba.G },
                { "blue", rgba.B },
                { "alpha", rgba.GetPhpTransparency() },
            };
        }

        #endregion

        #region imagecolorset

        /// <summary>
        /// Set the color for the specified palette index
        /// </summary>
        public static void imagecolorset(PhpResource im, long col, int red, int green, int blue)
        {
            PhpException.FunctionNotSupported("imagecolorset");
        }

        #endregion

        #region imageellipse, imagefilledellipse

        /// <summary>
        /// Draw an ellipse
        /// </summary>
        /// <remarks>
        /// <see cref="imageellipse"/> ignores imagesetthickness().
        /// </remarks>
        public static bool imageellipse(PhpResource im, int cx, int cy, int w, int h, long col)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            img.Stroke(FromRGBA(col)).Ellipse(cx, cy, w / 2.0, h / 2.0, 0, 360).Draw(img.Image);

            return true;
        }

        /// <summary>
        /// Draw filled ellipse
        /// </summary>
        public static bool imagefilledellipse(PhpResource im, int cx, int cy, int w, int h, long col)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            img.Fill(FromRGBA(col), col == IMG_COLOR_TILED).Ellipse(cx, cy, w / 2.0, h / 2.0, 0, 360).Draw(img.Image);

            return true;
        }

        #endregion

        #region imagecolorexact

        /// <summary>
        /// Get the index of the specified color
        /// </summary>
        public static int imagecolorexact(PhpResource im, int red, int green, int blue)
        {
            PhpException.FunctionNotSupported("imagecolorexact");
            return -1;
        }

        #endregion

        #region imagecolorexactalpha

        /// <summary>
        /// Find exact match for colour with transparency
        /// </summary>
        public static int imagecolorexactalpha(PhpResource im, int red, int green, int blue, int alpha)
        {
            PhpException.FunctionNotSupported("imagecolorexactalpha");
            return -1;
        }

        #endregion

        #region imagecolormatch

        /// <summary>
        /// Makes the colors of the palette version of an image more closely match the true color version
        /// </summary>
        public static bool imagecolormatch(PhpResource im1, PhpResource im2)
        {
            PhpException.FunctionNotSupported("imagecolormatch");
            return false;
        }

        #endregion

        #region imagecolorresolve

        /// <summary>
        /// Get the index of the specified color or its closest possible alternative
        /// </summary>
        public static int imagecolorresolve(PhpResource im, int red, int green, int blue)
        {
            PhpException.FunctionNotSupported("imagecolorresolve");
            return -1;
        }

        #endregion

        #region imagecolorresolvealpha

        /// <summary>
        /// Resolve/Allocate a colour with an alpha level.  Works for true colour and palette based images
        /// </summary>
        public static int imagecolorresolvealpha(PhpResource im, int red, int green, int blue, int alpha)
        {
            PhpException.FunctionNotSupported("imagecolorresolvealpha");
            return -1;
        }

        #endregion

        #region imagestring, imagestringup, imagechar, imagecharup

        /// <summary>
        /// Draw a character horizontally
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="font">Can be 1, 2, 3, 4, 5 for built-in fonts in latin2 encoding (where higher numbers corresponding to larger fonts) or any of your own font identifiers registered with imageloadfont().</param>
        /// <param name="x">x-coordinate of the start.</param>
        /// <param name="y">y-coordinate of the start.</param>
        /// <param name="c">The character to draw.</param>
        /// <param name="color">A color identifier created with imagecolorallocate().</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        public static bool imagechar(PhpResource image, int font, int x, int y, string c, long color) => DrawText(image, font, x, y, c[0].ToString(), color);

        /// <summary>
        /// Draw a character vertically
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="font">Can be 1, 2, 3, 4, 5 for built-in fonts in latin2 encoding (where higher numbers corresponding to larger fonts) or any of your own font identifiers registered with imageloadfont().</param>
        /// <param name="x">x-coordinate of the start.</param>
        /// <param name="y">y-coordinate of the start.</param>
        /// <param name="c">The character to draw.</param>
        /// <param name="color">A color identifier created with imagecolorallocate().</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        public static bool imagecharup(PhpResource image, int font, int x, int y, string c, long color) => DrawText(image, font, x, y, c[0].ToString(), color, true);

        /// <summary>
        /// A function to write simple text to a gd2 image. 
        /// 
        /// NOTICE: Only system font are supported (indexes 1-5).
        ///         Loading custom fonts with loadfont is currently not supported.
        /// </summary>
        /// <param name="im"></param>
        /// <param name="fontInd">Font index - Only system fonts are supported currently, numbered 1-5. Anything higher than 5 will work as 5.</param>
        /// <param name="x"></param>
        /// <param name="y"></param>
        /// <param name="text"></param>
        /// <param name="col">Packed color number</param>
        /// <returns></returns>
        public static bool imagestring(PhpResource im, int fontInd, int x, int y, string text, long col) => DrawText(im, fontInd, x, y, text, col);

        /// <summary>
        /// Draw a string vertically
        /// </summary>
        /// <param name="im">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="fontInd">Can be 1, 2, 3, 4, 5 for built-in fonts in latin2 encoding (where higher numbers corresponding to larger fonts) or any of your own font identifiers registered with imageloadfont().</param>
        /// <param name="x">x-coordinate of the bottom left corner.</param>
        /// <param name="y">y-coordinate of the bottom left corner.</param>
        /// <param name="text">The string to be written.</param>
        /// <param name="col">A color identifier created with imagecolorallocate().</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        public static bool imagestringup(PhpResource im, int fontInd, int x, int y, string text, long col) => DrawText(im, fontInd, x, y, text, col, true);

        static bool DrawText(PhpResource im, int fontInd, int x, int y, string text, long col, bool up = false)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null)
            {
                return false;
            }

            if (x < 0 || y < 0) return true;
            if (x >= img.Image.Width || y >= img.Image.Height) return true;

            var font = BuiltInFont(fontInd);
            if (!img.AntiAlias) font.DisableTextAntialias();
            var baseline = font.FontTypeMetrics(text).Ascent;
            font.FillColor(FromRGBA(col)).Translation(x, y).Rotation(up ? -90 : 0)
                .Text(0, baseline, text).Draw(img.Image);

            return true;
        }

        /// <summary>
        /// Returns the pixel width of a character in the specified font.
        /// </summary>
        public static int imagefontwidth(int fontInd)
        {
            return (int)imagefontsize(fontInd).Width;
        }

        /// <summary>
        /// Returns the pixel height of a character in the specified font.
        /// </summary>
        public static int imagefontheight(int fontInd)
        {
            return (int)imagefontsize(fontInd).Height;
        }

        /// <summary>
        /// Returns the pixel size of a character in the specified font.
        /// </summary>
        static SizeF imagefontsize(int fontInd)
        {
            if (fontInd <= 0) return SizeF.Empty;
            var metrics = BuiltInFont(fontInd).FontTypeMetrics("X");
            return new SizeF((float)metrics.TextWidth, (float)metrics.TextHeight);
        }

        #endregion

        #region imagefill, image filltoborder

        /// <summary>
        /// Flood fill
        /// </summary>
        public static bool imagefill(PhpResource im, int x, int y, long col)
        {
            PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            if (x < 0 || y < 0) return true;
            if (x >= img.Image.Width || y >= img.Image.Height) return true;

            img.Image.FloodFill(FromRGBA(col), x, y);

            return true;
        }

        /// <summary>
        /// Flood fill
        /// </summary>
        public static bool imagefilltoborder(PhpResource im, int x, int y, long border, long col)
        {
            PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            if (x < 0 || y < 0) return true;
            if (x >= img.Image.Width || y >= img.Image.Height) return true;

            img.Image.InverseFloodFill(FromRGBA(col), x, y, FromRGBA(border));

            return true;
        }

        #endregion

        #region imagearc, imagefilledarc

        /// <summary>
        /// Draws an arc of circle centered at the given coordinates.
        /// </summary>
        public static bool imagearc(PhpResource image, long cx, long cy, long width, long height, int start, int end, long color)
        {
            return imagefilledarc(image, cx, cy, width, height, start, end, color, FilledArcStyles.PIE | FilledArcStyles.NOFILL);
        }

        /// <summary>
        /// Draw a filled partial ellipse.
        /// </summary>
        public static bool imagefilledarc(PhpResource im, long cx, long cy, long w, long h, int s, long e, long col, FilledArcStyles style)
        {
            PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            if (img == null)
                return false;

            var image = img.Image;

            if (cx < 0 || cy < 0) return true;
            if (cx > image.Width || cy > image.Height) return true;

            long range = 0;
            AdjustAnglesAndSize(ref w, ref h, ref s, ref e, ref range);

            var points = new System.Collections.Generic.List<PointD>();
            var sweep = (int)((range % 360 + 360) % 360);
            if (sweep == 0) sweep = 360;
            var step = style.HasFlag(FilledArcStyles.CHORD) ? sweep : 1;
            for (int i = 0; i <= sweep; i += step)
            {
                var angle = (s + i) * Math.PI / 180.0;
                points.Add(new PointD(cx + Math.Cos(angle) * w / 2.0, cy + Math.Sin(angle) * h / 2.0));
            }

            if (!style.HasFlag(FilledArcStyles.NOFILL))
            {
                points.Add(new PointD(cx, cy));
                img.Fill(FromRGBA(col), col == IMG_COLOR_TILED).Polygon(points).Draw(image);
            }
            else
            {
                if (style.HasFlag(FilledArcStyles.EDGED))
                {
                    points.Add(new PointD(cx, cy));
                    points.Add(points[0]);
                }
                img.Stroke(FromRGBA(col)).Polyline(points).Draw(image);
            }
            return true;
        }

        #endregion

        /// <summary>
        /// Adjust angles and size for same behavior as in PHP
        /// </summary>
        /// <param name="w"></param>
        /// <param name="h"></param>
        /// <param name="s"></param>
        /// <param name="e"></param>
        /// <param name="range"></param>
        private static void AdjustAnglesAndSize(ref long w, ref long h, ref int s, ref long e, ref long range)
        {
            if (w < 0) w = 0;
            if (h < 0) h = 0;

            if (w > 1 && w <= 4) w -= 1;
            if (h > 1 && h <= 4) h -= 1;
            if (w > 4) w -= 2;
            if (h > 4) h -= 2;

            range = e - s;
            if (range < 360) range = range + (range / 360) * 360;
            if (range > 360) range = range - (range / 360) * 360;

            if (s < 360) s = s + (s / 360) * 360;
            if (e < 360) e = e + (e / 360) * 360;

            if (s < 0) s = 360 + s;
            if (e < 0) e = 360 + e;

            if (e > 360) e = e - (e / 360) * 360;
            if (s > 360) s = s - (s / 360) * 360;
        }

        #region Palette functions

        #region imagecolorstotal

        /// <summary>
        /// Find out the number of colors in an image's palette
        /// </summary>
        public static int imagecolorstotal(PhpResource im)
        {
            throw new NotImplementedException();

            //PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            //if (img == null)
            //    return 0;

            //var format = img.Image.PixelFormat;

            //if ((format & PixelFormat.Format1bppIndexed) != 0)
            //    return 2;
            //if ((format & PixelFormat.Format4bppIndexed) != 0)
            //    return 16;
            //if ((format & PixelFormat.Format8bppIndexed) != 0)
            //    return 256;

            //if ((format & PixelFormat.Indexed) != 0)
            //{
            //    // count the palette
            //    try
            //    {
            //        return img.Image.Palette.Entries.Length;
            //    }
            //    catch
            //    {
            //        // ignored, some error during SafeNativeMethods.Gdip.GdipGetImagePalette
            //    }
            //}

            //// non indexed image
            //return 0;
        }

        #endregion

        #region imagetruecolortopalette

        /// <summary>
        /// Convert a true colour image to a palette based image with a number of colours, optionally using dithering.
        /// </summary>
        public static bool imagetruecolortopalette(PhpResource im, bool ditherFlag, int colorsWanted)
        {
            throw new NotImplementedException();

            //if (colorsWanted <= 0)
            //    return false;

            //PhpGdImageResource img = PhpGdImageResource.ValidImage(im);
            //if (img == null)
            //    return false;

            //if (img.IsIndexed)
            //    return true;     // already indexed

            //// determine new pixel format:
            //PixelFormat newformat;
            //if (colorsWanted <= 2)
            //    newformat = PixelFormat.Format1bppIndexed;
            //else if (colorsWanted <= 16)
            //    newformat = PixelFormat.Format4bppIndexed;
            //else if (colorsWanted <= 256)
            //    newformat = PixelFormat.Format8bppIndexed;
            //else
            //    newformat = PixelFormat.Indexed;

            //// clone the image as indexed:
            //var image = img.Image;
            //var newimage = image.Clone(new Rectangle(0, 0, image.Width, image.Height), newformat);

            //if (newimage == null)
            //    return false;

            //img.Image = newimage;
            //return true;
        }

        #endregion

        #region imagefilledpolygon, imagepolygon 

        /// <summary>
        /// Draws a polygon.
        /// </summary>
        public static bool imagepolygon(PhpResource im, PhpArray point, int num_points, long col)
            => Polygon(im, point, num_points, col, filled: false);

        /// <summary>
        /// Draw a filled polygon
        /// </summary>
        public static bool imagefilledpolygon(PhpResource im, PhpArray point, int num_points, long col)
            => Polygon(im, point, num_points, col, filled: true);

        /// <summary>
        /// Draws an open polygon on the given image. Contrary to imagepolygon(), no line is drawn between the last and the first point.
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions.</param>
        /// <param name="points">An array containing the polygon's vertices.</param>
        /// <param name="num_points">Total number of points (vertices), which must be at least 3.</param>
        /// <param name="color">A color identifier created with imagecolorallocate().</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        public static bool imageopenpolygon(PhpResource image, PhpArray points, int num_points, long color)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return false;
            }

            if (points == null)
            {
                PhpException.Throw(PhpError.Warning, Pchp.Library.Resources.Resources.unexpected_arg_given, nameof(points), PhpArray.PhpTypeName, PhpVariable.TypeNameNull);
                return false;
            }

            if (points.Count < num_points * 2)
            {
                return false;
            }

            if (num_points <= 0)
            {
                PhpException.Throw(PhpError.Warning, Resources.must_be_positive_number_of_points);
                return false;
            }

            var pointsF = GetPointDsFromArray(points, num_points);

            img.Stroke(FromRGBA(color)).Polyline(pointsF).Draw(img.Image);

            return true;
        }

        static bool Polygon(PhpResource im, PhpArray point, int num_points, long col, bool filled)
        {
            var img = PhpGdImageResource.ValidImage(im);
            if (img == null || point == null)
            {
                return false;
            }

            if (point == null)
            {
                PhpException.Throw(PhpError.Warning, Pchp.Library.Resources.Resources.unexpected_arg_given, nameof(point), PhpArray.PhpTypeName, PhpVariable.TypeNameNull);
                return false;
            }

            if (point.Count < num_points * 2)
            {
                return false;
            }

            if (num_points <= 0)
            {
                PhpException.Throw(PhpError.Warning, Resources.must_be_positive_number_of_points);
                return false;
            }

            var points = GetPointDsFromArray(point, num_points);

            var drawing = filled ? img.Fill(FromRGBA(col), col == IMG_COLOR_TILED) : img.Stroke(FromRGBA(col));
            drawing.Polygon(points).Draw(img.Image);

            return true;
        }

        /// <summary>
        /// Read the polygon coordinates from a PHP array.
        /// </summary>
        private static PointD[] GetPointDsFromArray(PhpArray point, int num_points)
        {
            var enumerator = point.GetFastEnumerator();
            var points = new PointD[num_points];
            for (int i = 0; i < points.Length; i++)
            {
                enumerator.MoveNext();
                var x = (float)enumerator.CurrentValue.ToDouble();
                enumerator.MoveNext();
                var y = (float)enumerator.CurrentValue.ToDouble();

                points[i] = new PointD(x, y);
            }
            return points;
        }

        #endregion

        #endregion

        //imagegrabscreen is only available on Windows.

        #region imageflip, imagecrop, imagescale, imageaffine, imageaffinematrixget, imageaffinematrixconcat, imageresolution

        public const int IMG_FLIP_HORIZONTAL = 1;
        public const int IMG_FLIP_VERTICAL = 2;
        public const int IMG_FLIP_BOTH = 3;
        public const int IMG_NEAREST_NEIGHBOUR = 16;
        public const int IMG_BILINEAR_FIXED = 3;
        public const int IMG_BICUBIC = 4;
        public const int IMG_BICUBIC_FIXED = 5;

        public const int IMG_AFFINE_TRANSLATE = 0;
        public const int IMG_AFFINE_SCALE = 1;
        public const int IMG_AFFINE_ROTATE = 2;
        public const int IMG_AFFINE_SHEAR_HORIZONTAL = 3;
        public const int IMG_AFFINE_SHEAR_VERTICAL = 4;

        /// <summary>
        /// Flips an image using a given mode
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="mode">Flip mode, this can be one of the IMG_FLIP_* constants:</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        public static bool imageflip(PhpResource image, int mode)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return false;
            }

            switch (mode)
            {
                case IMG_FLIP_HORIZONTAL:
                    img.Image.Flop();
                    break;
                case IMG_FLIP_VERTICAL:
                    img.Image.Flip();
                    break;
                case IMG_FLIP_BOTH:
                    img.Image.Flop();
                    img.Image.Flip();
                    break;
                default:
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Crops an image to the given rectangular area and returns the resulting image. The given image is not modified.
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="rect">The cropping rectangle as array with keys x, y, width and height.</param>
        /// <returns>Return cropped image resource on success or FALSE on failure.</returns>
        [return: CastToFalse]
        public static PhpResource imagecrop(PhpResource image, PhpArray rect)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return null;
            }

            if (!TryGetRectangle(rect, out Rectangle rectangle))
            {
                PhpException.Throw(PhpError.Warning, Resources.array_expected, "rect");
                return null;
            }

            if (rectangle.Width <= 0 || rectangle.Height <= 0) return null;
            return new PhpGdImageResource(img.Crop(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height), img.Format);
        }

        /// <summary>
        /// Scale an image using the given new width and height
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="new_width">The width to scale the image to.</param>
        /// <param name="new_height">The height to scale the image to.If omitted or negative, the aspect ratio will be preserved.</param>
        /// <param name="mode"></param>
        /// <returns>Return the scaled image resource on success or FALSE on failure.</returns>
        [return: CastToFalse]
        public static PhpResource imagescale(PhpResource image, int new_width, int new_height = -1, int mode = IMG_BILINEAR_FIXED)
        {
            // TODO: Description mode
            // TODO: modes fixed
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return null;
            }

            if (new_height < 0 && new_width < 0)
            {
                return null;
            }

            if (new_height < 0) new_height = (int)Math.Round((double)img.Image.Height * new_width / img.Image.Width);
            if (new_width < 0) new_width = (int)Math.Round((double)img.Image.Width * new_height / img.Image.Height);
            if (new_width <= 0 || new_height <= 0) return null;

            FilterType res;
            switch (mode)
            {
                case IMG_NEAREST_NEIGHBOUR:
                    res = FilterType.Point;
                    break;
                case IMG_BICUBIC:
                    res = FilterType.Cubic;
                    break;
                case IMG_BILINEAR_FIXED:
                    res = FilterType.Triangle;
                    break;
                case IMG_BICUBIC_FIXED:
                    throw new NotSupportedException();
                default:
                    return null;
            }

            var scaled = new MagickImage(img.Image);
            Resize(scaled, new_width, new_height, res);
            return new PhpGdImageResource(scaled, img.Format);
        }

        /// <summary>
        /// Return an image containing the affine transformed src image, using an optional clipping area
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions, such as imagecreatetruecolor().</param>
        /// <param name="affine">Array with keys 0 to 5.</param>
        /// <param name="clip">Array with keys "x", "y", "width" and "height".</param>
        /// <returns>Return affined image resource on success or FALSE on failure.</returns>
        [return: CastToFalse]
        public static PhpResource imageaffine(PhpResource image, PhpArray affine, PhpArray clip = null)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return null;
            }

            // Check Arguments and get Matrix
            if (!TryGetTransformMatrix(affine, out Matrix3x2 affineMatrix))
            {
                PhpException.Throw(PhpError.Warning, Resources.array_expected, "affine");
                return null;
            }


            // Check Arguments if clip exists
            if (!TryGetRectangle(clip, out Rectangle sourceBox))
                sourceBox = new Rectangle(0, 0, (int)img.Image.Width, (int)img.Image.Height);
            if (sourceBox.Width <= 0 || sourceBox.Height <= 0 || affineMatrix.GetDeterminant() == 0) return null;

            // Supply the exact transformed canvas. Bestfit adds a one-pixel border on each side.
            var horizontal = Vector2.TransformNormal(new Vector2(sourceBox.Width, 0), affineMatrix);
            var vertical = Vector2.TransformNormal(new Vector2(0, sourceBox.Height), affineMatrix);
            var min = Vector2.Min(horizontal, Vector2.Zero) + Vector2.Min(vertical, Vector2.Zero);
            var size = Vector2.Abs(horizontal) + Vector2.Abs(vertical);
            var viewport = new MagickGeometry(0, 0, (uint)Math.Ceiling(size.X), (uint)Math.Ceiling(size.Y));
            var transformed = img.Crop(sourceBox.X, sourceBox.Y, sourceBox.Width, sourceBox.Height);
            transformed.VirtualPixelMethod = VirtualPixelMethod.Transparent;
            transformed.Distort(new DistortSettings(DistortMethod.AffineProjection) { Viewport = viewport },
                affineMatrix.M11, affineMatrix.M12, affineMatrix.M21, affineMatrix.M22, -min.X, -min.Y);
            transformed.ResetPage();
            return new PhpGdImageResource(transformed, img.Format);
        }

        static bool TryGetFloat(PhpValue value, out float number)
        {
            switch (value.TypeCode)
            {
                case PhpTypeCode.Boolean: number = value.Boolean ? 1 : 0; return true;
                case PhpTypeCode.Long: number = value.Long; return true;
                case PhpTypeCode.Double: number = (float)value.Double; return true;
                //PhpTypeCode.Null : 0,
                //PhpTypeCode.String
                case PhpTypeCode.Alias: return TryGetFloat(value.Alias.Value, out number);
                default:
                    PhpException.Throw(PhpError.Warning, Resources.wrong_type);
                    number = default;
                    return false;
            }
        }

        /// <summary>
        /// Get an affine transformation matrix
        /// </summary>
        /// <param name="type">One of the IMG_AFFINE_* constants.</param>
        /// <param name="options">If type is IMG_AFFINE_TRANSLATE or IMG_AFFINE_SCALE, options has to be an array with keys x and y, both having float values.
        /// If type is IMG_AFFINE_ROTATE, IMG_AFFINE_SHEAR_HORIZONTAL or IMG_AFFINE_SHEAR_VERTICAL, options has to be a float specifying the angle.</param>
        /// <returns>Returns an affine transformation matrix.</returns>
        [return: CastToFalse]
        public static PhpArray imageaffinematrixget(int type, PhpValue options)
        {
            switch (type)
            {
                case IMG_AFFINE_TRANSLATE:
                case IMG_AFFINE_SCALE:
                    if (options.IsArray)
                    {
                        var arr = options.AsArray();
                        if (!arr.TryGetItemValue("x", out PhpValue xVal))
                        {
                            PhpException.Throw(PhpError.Warning, Resources.missing_param, "x");
                            break;
                        }

                        if (!arr.TryGetItemValue("y", out PhpValue yVal))
                        {
                            PhpException.Throw(PhpError.Warning, Resources.missing_param, "y");
                            break;
                        }

                        //double x = 0;
                        //double y = 0;

                        // If there is another type, coordinates are zero.
                        TryGetFloat(xVal, out float x);
                        TryGetFloat(yVal, out float y);


                        return (type == IMG_AFFINE_TRANSLATE) ? GetPhpMatrix(m00: 1, m11: 1, m20: x, m21: y) : GetPhpMatrix(m00: x, m11: y);
                    }

                    PhpException.Throw(PhpError.Warning, Resources.array_expected, "options");
                    break;
                case IMG_AFFINE_ROTATE:
                case IMG_AFFINE_SHEAR_HORIZONTAL:
                case IMG_AFFINE_SHEAR_VERTICAL:
                    double angle = 0;

                    // If there is another type, coordinates are zero.
                    if (TryGetFloat(options, out float res))
                        angle = Math.PI * res / 180.0;

                    if (type == IMG_AFFINE_ROTATE)
                    {
                        double cos = Math.Cos(angle);
                        double sin = Math.Sin(angle);
                        return GetPhpMatrix(m00: cos, m01: sin, m10: -sin, m11: cos);
                    }
                    else
                    {
                        double tan = Math.Tan(angle);
                        return (type == IMG_AFFINE_SHEAR_HORIZONTAL) ? GetPhpMatrix(m00: 1, m10: tan, m11: 1) : GetPhpMatrix(m00: 1, m01: tan, m11: 1);
                    }
                default:
                    PhpException.Throw(PhpError.Warning, Resources.invalid_type, type.ToString());
                    break;
            }

            return null;
        }

        private static PhpArray GetPhpMatrix(double m00 = 0, double m01 = 0, double m10 = 0, double m11 = 0, double m20 = 0, double m21 = 0)
            => new PhpArray(6) { m00, m01, m10, m11, m20, m21 };

        /// <summary>
        /// Get Matrix 3x2 from a PhpArray. Entries are indexed with integer numbers in range of 0..5.
        /// </summary>
        /// <param name="matrix">Php matrix representation.</param>
        /// <param name="result">Resulting matrix.</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        private static bool TryGetTransformMatrix(PhpArray matrix, out Matrix3x2 result)
        {
            result = default;

            if (matrix == null)
            {
                return false;
            }

            if (matrix.TryGetValue(0, out var n_11) & matrix.TryGetValue(1, out var n_12) |
                matrix.TryGetValue(2, out var n_21) & matrix.TryGetValue(3, out var n_22) |
                matrix.TryGetValue(4, out var n_31) & matrix.TryGetValue(5, out var n_32))
            {
                if (TryGetFloat(n_11, out result.M11) &
                    TryGetFloat(n_12, out result.M12) &
                    TryGetFloat(n_21, out result.M21) &
                    TryGetFloat(n_22, out result.M22) &
                    TryGetFloat(n_31, out result.M31) &
                    TryGetFloat(n_32, out result.M32))
                {
                    return true;
                }
                else
                {
                    PhpException.Throw(PhpError.Warning, Resources.wrong_type);
                    return false;
                }
            }
            else
            {
                PhpException.Throw(PhpError.Warning, Resources.affine_array_number_of_params);
                return false;
            }
        }

        /// <summary>
        /// Get Rectangle from a PhpArray.
        /// </summary>
        /// <param name="rectangle">Php rectangle representation.</param>
        /// <param name="result">Rectangle.</param>
        /// <returns>Returns TRUE on success or FALSE on failure.</returns>
        private static bool TryGetRectangle(PhpArray rectangle, out Rectangle result)
        {
            result = default;

            if (rectangle == null)
            {
                return false;
            }

            if (rectangle.TryGetValue("x", out var x) &
                rectangle.TryGetValue("y", out var y) &
                rectangle.TryGetValue("width", out var width) &
                rectangle.TryGetValue("height", out var height))
            {
                try
                {
                    result = new Rectangle()
                    {
                        X = (int)StrictConvert.ToLong(x),
                        Y = (int)StrictConvert.ToLong(y),
                        Width = (int)StrictConvert.ToLong(width),
                        Height = (int)StrictConvert.ToLong(height)
                    };

                    return true;
                }
                catch // (Pchp.Library.Spl.TypeError)
                {
                    PhpException.Throw(PhpError.Warning, Resources.wrong_type);
                    return false;
                }
            }
            else
            {
                PhpException.Throw(PhpError.Warning, Resources.missing_params);
                return false;
            }
        }

        /// <summary>
        /// Concatenate two affine transformation matrices
        /// </summary>
        /// <param name="m1">An affine transformation matrix (an array with keys 0 to 5 and float values).</param>
        /// <param name="m2">An affine transformation matrix (an array with keys 0 to 5 and float values).</param>
        /// <returns>An affine transformation matrix (an array with keys 0 to 5 and float values) or FALSE on failure.</returns>
        [return: CastToFalse]
        public static PhpArray imageaffinematrixconcat(PhpArray m1, PhpArray m2)
        {
            if (!TryGetTransformMatrix(m1, out Matrix3x2 matrix1))
            {
                PhpException.Throw(PhpError.Warning, Resources.array_expected, "m1");
                return null;
            }

            if (!TryGetTransformMatrix(m2, out Matrix3x2 matrix2))
            {
                PhpException.Throw(PhpError.Warning, Resources.array_expected, "m2");
                return null;
            }

            PhpArray result = new PhpArray(6) {
            matrix1.M11 * matrix2.M11 + matrix1.M21 * matrix2.M12, // 0
            matrix1.M11 * matrix2.M12 + matrix1.M12 * matrix2.M22, // 1
            matrix1.M21 * matrix2.M11 + matrix1.M22 * matrix2.M21, // 2
            matrix1.M12 * matrix2.M21 + matrix1.M22 * matrix2.M22, // 3
            matrix1.M31 * matrix2.M11 + matrix1.M32 * matrix2.M12 + matrix2.M31, // 4
            matrix1.M31 * matrix2.M21 + matrix1.M32 * matrix2.M22 + matrix2.M32 // 5
            };

            return result;
        }

        /// <summary>
        /// Allows to get the resolution of an image in DPI. The resolution is only used as meta information. It does not affect any drawing operations.
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions.</param>
        /// <returns>It returns an indexed array of the horizontal and vertical resolution on success, or FALSE on failure. </returns>
        [return: CastToFalse]
        public static PhpArray imageresolution(PhpResource image)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
            {
                return null;
            }

            return new PhpArray(2) { img.Image.Density.X, img.Image.Density.Y };
        }

        /// <summary>
        ///  Allows to set the resolution of an image in DPI. The resolution is only used as meta information. It does not affect any drawing operations.
        /// </summary>
        /// <param name="image">An image resource, returned by one of the image creation functions.</param>
        /// <param name="res_x">The horizontal resolution in DPI.</param>
        /// <param name="res_y">The vertical resolution in DPI.</param>
        /// <returns>It returns TRUE on success, or FALSE on failure.</returns>
        public static bool imageresolution(PhpResource image, int res_x, int res_y)
        {
            var img = PhpGdImageResource.ValidImage(image);
            if (img == null)
                return false;

            if (res_x < 0 || res_y < 0)
                return false;

            var density = img.Image.Density;
            img.Image.Density = new Density(res_x == 0 ? density.X : res_x, res_y == 0 ? density.Y : res_y);

            return true;
        }

        public static bool imageresolution(PhpResource image, int res_x) => imageresolution(image, res_x, res_x);

        #endregion
    }
}
