using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace AcrilicoEscritorio
{
    internal sealed class IconoPanel : IDisposable
    {
        private readonly Bitmap original;
        private Bitmap ajustado;

        public IconoPanel(Bitmap original) { this.original = original; }

        public Bitmap ALaMedida(int lado)
        {
            if (original.Width == lado && original.Height == lado) return original;
            if (ajustado != null && ajustado.Width == lado) return ajustado;
            if (ajustado != null) ajustado.Dispose();

            ajustado = new Bitmap(lado, lado, PixelFormat.Format32bppPArgb);
            double escala = (double)lado / Math.Max(original.Width, original.Height);
            int ancho = Math.Max(1, (int)Math.Round(original.Width * escala));
            int alto = Math.Max(1, (int)Math.Round(original.Height * escala));
            var destino = new Rectangle((lado - ancho) / 2, (lado - alto) / 2, ancho, alto);
            using (var g = Graphics.FromImage(ajustado))
            using (var atributos = new ImageAttributes())
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                atributos.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(original, destino, 0, 0, original.Width, original.Height, GraphicsUnit.Pixel, atributos);
            }
            return ajustado;
        }

        public void Dispose()
        {
            if (ajustado != null) ajustado.Dispose();
            original.Dispose();
        }
    }
}
