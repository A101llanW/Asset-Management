using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using AssetManagement.Application.Helpers;

namespace AssetManagement.Web.Helpers
{
    /// <summary>
    /// 2026-12-08 asset photo column: scales a stored asset photo down to a JPEG. Phone photos are turned
    /// upright first (EXIF orientation), because the new JPEG does not keep the EXIF data.
    /// </summary>
    public static class AssetPhotoImageResizer
    {
        private const int ExifOrientationId = 0x0112;
        private const long JpegQuality = 82L;

        /// <summary>The image as a JPEG with its longest edge at most maxEdge, or null when it is not a readable image.</summary>
        public static byte[] TryResizeToJpeg(byte[] original, int maxEdge)
        {
            if (original == null || original.Length == 0 || maxEdge <= 0)
            {
                return null;
            }

            try
            {
                using (var input = new MemoryStream(original))
                using (var image = Image.FromStream(input, true, true))
                {
                    ApplyExifOrientation(image);
                    int width;
                    int height;
                    AssetPhotoRules.FitWithin(image.Width, image.Height, maxEdge, out width, out height);
                    using (var canvas = new Bitmap(width, height, PixelFormat.Format24bppRgb))
                    {
                        using (var graphics = Graphics.FromImage(canvas))
                        {
                            graphics.Clear(Color.White);
                            graphics.CompositingQuality = CompositingQuality.HighQuality;
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.SmoothingMode = SmoothingMode.HighQuality;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.DrawImage(image, 0, 0, width, height);
                        }

                        using (var output = new MemoryStream())
                        {
                            var encoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(x => x.FormatID == ImageFormat.Jpeg.Guid);
                            if (encoder == null)
                            {
                                canvas.Save(output, ImageFormat.Jpeg);
                            }
                            else
                            {
                                using (var parameters = new EncoderParameters(1))
                                {
                                    parameters.Param[0] = new EncoderParameter(Encoder.Quality, JpegQuality);
                                    canvas.Save(output, encoder, parameters);
                                }
                            }

                            return output.ToArray();
                        }
                    }
                }
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (OutOfMemoryException)
            {
                // GDI+ reports some unreadable or unsupported image files as out of memory.
                return null;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                return null;
            }
        }

        private static void ApplyExifOrientation(Image image)
        {
            if (image.PropertyIdList == null || !image.PropertyIdList.Contains(ExifOrientationId))
            {
                return;
            }

            var property = image.GetPropertyItem(ExifOrientationId);
            if (property == null || property.Value == null || property.Value.Length < 1)
            {
                return;
            }

            int orientation = property.Value[0];
            RotateFlipType flip;
            switch (orientation)
            {
                case 2: flip = RotateFlipType.RotateNoneFlipX; break;
                case 3: flip = RotateFlipType.Rotate180FlipNone; break;
                case 4: flip = RotateFlipType.Rotate180FlipX; break;
                case 5: flip = RotateFlipType.Rotate90FlipX; break;
                case 6: flip = RotateFlipType.Rotate90FlipNone; break;
                case 7: flip = RotateFlipType.Rotate270FlipX; break;
                case 8: flip = RotateFlipType.Rotate270FlipNone; break;
                default: return;
            }

            image.RotateFlip(flip);
        }
    }
}
