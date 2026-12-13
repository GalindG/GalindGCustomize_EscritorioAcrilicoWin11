using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;

namespace AcrilicoEscritorio
{
    internal sealed class Aspecto : IDisposable
    {
        public static readonly Color Marfil = Color.FromArgb(255, 241, 229);
        public static readonly Color Cobre = Color.FromArgb(255, 170, 124);
        public static readonly Color Suave = Color.FromArgb(214, 183, 169);
        private Bitmap textura;

        public static bool AbrirImagen(string ruta, out Bitmap imagen)
        {
            imagen = null;
            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta)) return false;
            try
            {
                using (var fuente = Image.FromFile(ruta)) imagen = new Bitmap(fuente);
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (ExternalException) { return false; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public void Cargar(Configuracion opciones)
        {
            Dispose();
            Bitmap imagen;
            bool personalizada = AbrirImagen(opciones.Imagen, out imagen);
            if (!personalizada && !AbrirImagen(Programa.AcrilicoOriginal, out imagen)) return;
            using (imagen)
            {
                var completa = new Rectangle(Point.Empty, imagen.Size);
                Rectangle recorte = completa;
                if (personalizada && opciones.Recorte != null && opciones.Recorte.Length == 4)
                {
                    var r = opciones.Recorte;
                    recorte = Rectangle.Intersect(completa, new Rectangle(r[0], r[1], r[2], r[3]));
                }
                else if (!personalizada)
                    recorte = Rectangle.Intersect(completa, new Rectangle(74, 74, 751, 1381));

                if (recorte.Width < 2 || recorte.Height < 2) recorte = completa;
                float escala = Math.Min(1f, 900f / Math.Max(recorte.Width, recorte.Height));
                textura = new Bitmap(Math.Max(1, (int)(recorte.Width * escala)), Math.Max(1, (int)(recorte.Height * escala)), PixelFormat.Format32bppPArgb);
                using (var g = Graphics.FromImage(textura))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(imagen, new Rectangle(Point.Empty, textura.Size), recorte, GraphicsUnit.Pixel);
                }
            }
        }

        public static GraphicsPath Redondear(RectangleF r, float radio)
        {
            var forma = new GraphicsPath();
            float d = Math.Min(radio * 2, Math.Min(r.Width, r.Height));
            if (d <= 1)
            {
                forma.AddRectangle(r);
                return forma;
            }
            forma.AddArc(r.Left, r.Top, d, d, 180, 90);
            forma.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            forma.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            forma.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            forma.CloseFigure();
            return forma;
        }

        public static void RellenarRedondeado(Graphics g, Color color, RectangleF r, float radio)
        {
            using (var forma = Redondear(r, radio))
            using (var pincel = new SolidBrush(color)) g.FillPath(pincel, forma);
        }

        private const float ContrasteTinte = .52f;
        private const float IntensidadTinte = .58f;

        public static Color ColorTinte(int rgb)
        {
            return Color.FromArgb(unchecked((int)0xff000000) | rgb);
        }

        public static float Luminancia(Color color)
        {
            return .2126f * color.R + .7152f * color.G + .0722f * color.B;
        }

        private static Color Colorear(Color origen, Color? tono)
        {
            if (!tono.HasValue) return origen;
            float luz = ContrasteTinte * Luminancia(origen);
            Color color = tono.Value;
            return Color.FromArgb(origen.A,
                Math.Min(255, (int)(luz + IntensidadTinte * color.R)),
                Math.Min(255, (int)(luz + IntensidadTinte * color.G)),
                Math.Min(255, (int)(luz + IntensidadTinte * color.B)));
        }

        private static ColorMatrix MatrizVidrio(Color? tono, float alfa)
        {
            if (!tono.HasValue) return new ColorMatrix { Matrix33 = alfa };
            Color color = tono.Value;
            float rojo = .2126f * ContrasteTinte, verde = .7152f * ContrasteTinte, azul = .0722f * ContrasteTinte;
            const float sesgo = IntensidadTinte / 255f;
            return new ColorMatrix(new[] {
                new[] { rojo, rojo, rojo, 0f, 0f },
                new[] { verde, verde, verde, 0f, 0f },
                new[] { azul, azul, azul, 0f, 0f },
                new[] { 0f, 0f, 0f, alfa, 0f },
                new[] { color.R * sesgo, color.G * sesgo, color.B * sesgo, 0f, 1f }
            });
        }

        public void Vidrio(Graphics g, RectangleF r, float escala, int opacidad, int? tinte = null)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            float radio = 23 * escala;
            int alfa = opacidad * 255 / 100;
            Color? tono = tinte.HasValue ? ColorTinte(tinte.Value) : (Color?)null;

            using (var forma = Redondear(r, radio))
            using (var fondo = new LinearGradientBrush(r, Colorear(Color.FromArgb(alfa / 2, 31, 18, 24), tono),
                Colorear(Color.FromArgb(alfa * 3 / 4, 21, 15, 20), tono), LinearGradientMode.Vertical))
            {
                g.FillPath(fondo, forma);
                if (textura != null)
                {
                    using (var atributos = new ImageAttributes())
                    {
                        atributos.SetColorMatrix(MatrizVidrio(tono, opacidad / 140f));
                        using (var texturaAjustada = new TextureBrush(textura, new Rectangle(Point.Empty, textura.Size), atributos))
                        {
                            texturaAjustada.WrapMode = WrapMode.Clamp;
                            texturaAjustada.ScaleTransform(r.Width / textura.Width, r.Height / textura.Height);
                            texturaAjustada.TranslateTransform(r.X, r.Y, MatrixOrder.Append);
                            g.FillPath(texturaAjustada, forma);
                        }
                    }
                }

                using (var velo = new LinearGradientBrush(r, Colorear(Color.FromArgb(alfa / 2, 41, 23, 27), tono),
                    Colorear(Color.FromArgb(alfa / 3, 24, 18, 24), tono), LinearGradientMode.Vertical))
                    g.FillPath(velo, forma);

                using (var marco = new LinearGradientBrush(r, Colorear(Color.FromArgb(244, 255, 190, 152), tono),
                    Colorear(Color.FromArgb(169, 235, 132, 87), tono), LinearGradientMode.ForwardDiagonal))
                using (var borde = new Pen(marco, 1.5f * escala)) g.DrawPath(borde, forma);
            }

            var dentro = r;
            dentro.Inflate(-3 * escala, -3 * escala);
            using (var forma = Redondear(dentro, radio - 2 * escala))
            using (var luz = new Pen(Colorear(Color.FromArgb(55, 255, 221, 198), tono), escala)) g.DrawPath(luz, forma);
        }

        public static void Texto(Graphics g, string texto, RectangleF caja, float tam, FontStyle estilo, Color color,
            StringAlignment alineacion, string familia = "Segoe UI")
        {
            using (var fuente = new Font(familia, tam, estilo, GraphicsUnit.Pixel))
            using (var pincel = new SolidBrush(color))
            using (var formato = new StringFormat { Alignment = alineacion, LineAlignment = StringAlignment.Center,
                Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(texto, fuente, pincel, caja, formato);
        }

        public static void Simbolo(Graphics g, string nombre, PointF centro, float escala, Color color)
        {
            var estado = g.Save();
            g.TranslateTransform(centro.X, centro.Y);
            g.ScaleTransform(escala, escala);
            using (var trazo = new Pen(color, 1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var punto = new SolidBrush(color))
            {
                switch (nombre)
                {
                    case "sumar":
                        g.DrawLine(trazo, -5, 0, 5, 0);
                        g.DrawLine(trazo, 0, -5, 0, 5);
                        break;
                    case "menu":
                        for (int x = -5; x <= 5; x += 5) g.FillEllipse(punto, x - 1.15f, -1.15f, 2.3f, 2.3f);
                        break;
                    case "mover":
                        for (int y = -4; y <= 4; y += 4)
                            for (int x = -2; x <= 2; x += 4) g.FillEllipse(punto, x - .9f, y - .9f, 1.8f, 1.8f);
                        break;
                    case "bloqueado":
                        g.DrawRectangle(trazo, -4, -1, 8, 7);
                        g.DrawArc(trazo, -2.5f, -5.5f, 5, 7, 180, 180);
                        break;
                    case "anterior":
                    case "siguiente":
                        int direccion = nombre == "anterior" ? -1 : 1;
                        g.DrawLines(trazo, new[] { new Point(-3 * direccion, -4), new Point(2 * direccion, 0), new Point(-3 * direccion, 4) });
                        break;
                    case "tamano":
                        g.DrawLine(trazo, -4, 4, 4, -4);
                        g.DrawLine(trazo, 0, 4, 4, 0);
                        break;
                }
            }
            g.Restore(estado);
        }

        public void Dispose()
        {
            if (textura != null) { textura.Dispose(); textura = null; }
        }
    }
}
