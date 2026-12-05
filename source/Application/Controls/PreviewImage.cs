using System.Drawing;
using System.IO;

namespace RpgmvpConverterWinForms
{
    internal sealed class PreviewImage
    {
        public readonly Image Image;
        public readonly MemoryStream Stream;
        public readonly int Width;
        public readonly int Height;

        public PreviewImage(Image image, MemoryStream stream)
            : this(image, stream, image == null ? 0 : image.Width, image == null ? 0 : image.Height)
        {
        }

        public PreviewImage(Image image, MemoryStream stream, int width, int height)
        {
            Image = image;
            Stream = stream;
            Width = width;
            Height = height;
        }
    }
}
