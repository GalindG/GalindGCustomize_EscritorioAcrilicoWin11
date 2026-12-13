using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace AcrilicoEscritorio
{
    internal sealed partial class PanelAcrilico
    {
        private int Px(float valor) { return (int)Math.Round(valor * escala); }

        private bool VidrioClaro
        {
            get { return opciones.TinteVidrio.HasValue && opciones.Opacidad >= 55 &&
                Aspecto.Luminancia(Aspecto.ColorTinte(opciones.TinteVidrio.Value)) >= 180; }
        }

        private Color TextoPanel { get { return VidrioClaro ? Color.FromArgb(22, 18, 22) : Aspecto.Marfil; } }
        private Color TextoSecundario { get { return VidrioClaro ? Color.FromArgb(42, 35, 42) : Aspecto.Suave; } }
        private Color AcentoPanel { get { return VidrioClaro ? TextoSecundario : Aspecto.Cobre; } }

        private Cuadricula Malla
        {
            get
            {
                int margen = Px(15);
                int ancho = Math.Max(1, Width - 2 * margen);
                int alto = Math.Max(1, Height - Px(103));
                var area = new Rectangle(margen, Px(58), ancho, alto);
                int celdaAncho = Px(Math.Max(opciones.Etiquetas ? 68 : 36, opciones.TamIcono + 12) + opciones.Separacion);
                int columnas = opciones.Columnas == 0 ? Math.Max(1, ancho / celdaAncho) : opciones.Columnas;
                int celdaAlto = MedidaIcono(area, columnas) + MargenVertical;
                return new Cuadricula(area, celdaAncho, celdaAlto, columnas);
            }
        }

        private int MargenVertical { get { return Px(opciones.Separacion + (opciones.Etiquetas ? opciones.TamTexto + 16 : 12)); } }

        private int MedidaIcono(Rectangle area, int columnas)
        {
            int anchoCelda = area.Width / columnas;
            int anchoDisponible = Math.Max(anchoCelda / 2, anchoCelda - Px(12 + opciones.Separacion));
            return Math.Max(1, Math.Min(Px(opciones.TamIcono), Math.Min(anchoDisponible, area.Height - MargenVertical)));
        }

        private Rectangle BotonAgregar { get { return new Rectangle(Width - Px(85), Px(15), Px(31), Px(28)); } }
        private Rectangle BotonMenu { get { return new Rectangle(Width - Px(48), Px(15), Px(31), Px(28)); } }
        private Rectangle BotonTamano { get { return new Rectangle(Width - Px(30), Height - Px(30), Px(19), Px(19)); } }
        private Rectangle BotonAnterior { get { return new Rectangle(Width - Px(105), Height - Px(35), Px(28), Px(26)); } }
        private Rectangle BotonSiguiente { get { return new Rectangle(Width - Px(73), Height - Px(35), Px(28), Px(26)); } }
        private Rectangle Barra { get { return new Rectangle(Px(12), Px(9), Width - Px(24), Px(42)); } }

        private void Renderizar(bool presentar = true)
        {
            if (Width < Px(90) || Height < Px(130)) return;
            if (lienzo == null || lienzo.Bitmap.Size != Size)
            {
                if (lienzo != null) lienzo.Dispose();
                lienzo = new Lienzo(Size);
            }

            var malla = Malla;
            int total = opciones.Accesos.Count;
            int paginas = malla.Paginas(total);
            opciones.Pagina = Configuracion.Limitar(opciones.Pagina, 0, paginas - 1);
            int inicioPagina = opciones.Pagina * malla.Capacidad;
            int finPagina = Math.Min(total, inicioPagina + malla.Capacidad);
            int tamIcono = MedidaIcono(malla.Area, malla.Columnas);
            if (iconos.Count > Math.Max(48, (finPagina - inicioPagina) * 2))
            {
                foreach (var bitmap in iconos.Values) bitmap.Dispose();
                iconos.Clear();
            }
            using (var g = Graphics.FromImage(lienzo.Bitmap))
            {
                g.Clear(Color.Transparent);
                aspecto.Vidrio(g, new RectangleF(Px(3), Px(3), Width - Px(6), Height - Px(6)), escala, opciones.Opacidad, opciones.TinteVidrio);
                DibujarCabecera(g);
                if (total == 0) DibujarVacio(g, malla.Area);

                if (destino >= 0)
                {
                    var resaltado = malla.Celda(destino);
                    resaltado.Inflate(-Px(2), -Px(2));
                    Aspecto.RellenarRedondeado(g, Color.FromArgb(74, 255, 154, 107), resaltado, Px(11));
                    using (var borde = Aspecto.Redondear(resaltado, Px(11)))
                    using (var lapiz = new Pen(AcentoPanel, escala) { DashStyle = DashStyle.Dash }) g.DrawPath(lapiz, borde);
                }
                for (int i = inicioPagina; i < finPagina; i++)
                    DibujarIcono(g, malla.Celda(i - inicioPagina), opciones.Accesos[i], i, tamIcono);

                DibujarPie(g, total, paginas, inicioPagina, finPagina);
            }
            if (presentar && IsHandleCreated) lienzo.Presentar(Handle);
        }

        private void DibujarCabecera(Graphics g)
        {
            var agarre = new Rectangle(Px(18), Px(16), Px(25), Px(25));
            Aspecto.RellenarRedondeado(g, Color.FromArgb(37, 255, 173, 124), agarre, Px(8));
            Aspecto.Simbolo(g, opciones.Bloqueado ? "bloqueado" : "mover", Centro(agarre), escala, AcentoPanel);
            Aspecto.Texto(g, opciones.Titulo, new Rectangle(Px(51), Px(12), Width - Px(146), Px(33)),
                Px(18), FontStyle.Bold, TextoPanel, StringAlignment.Near);
            DibujarBoton(g, BotonAgregar, "sumar", true);
            DibujarBoton(g, BotonMenu, "menu", true);
            Linea(g, Px(52));
        }

        private void DibujarVacio(Graphics g, Rectangle area)
        {
            int centro = area.Top + area.Height / 2;
            var caja = new Rectangle(Width / 2 - Px(20), centro - Px(52), Px(40), Px(40));
            Aspecto.RellenarRedondeado(g, Color.FromArgb(41, 255, 172, 126), caja, Px(13));
            Aspecto.Simbolo(g, "sumar", Centro(caja), escala * 1.25f, AcentoPanel);
            Aspecto.Texto(g, "Arrastra tus iconos aquí", new Rectangle(0, centro - Px(5), Width, Px(25)),
                Px(15), FontStyle.Bold, TextoPanel, StringAlignment.Center);
            Aspecto.Texto(g, "O añádelos desde +", new Rectangle(0, centro + Px(22), Width, Px(20)),
                Px(12), FontStyle.Regular, TextoSecundario, StringAlignment.Center);
        }

        private void DibujarIcono(Graphics g, Rectangle celda, Acceso item, int indice, int tam)
        {
            bool hover = gesto == Gesto.Ninguno && celda.Contains(puntero);
            if (hover || indice == iconoPulsado)
            {
                var boton = celda;
                boton.Inflate(-Px(2), -Px(2));
                Aspecto.RellenarRedondeado(g, Color.FromArgb(45, 255, 190, 159), boton, Px(10));
            }
            IconoPanel icono;
            if (!iconos.TryGetValue(item.Ruta, out icono))
            {
                icono = new IconoPanel(Windows.IconoArchivo(item.Ruta));
                iconos.Add(item.Ruta, icono);
            }
            var bitmap = icono.ALaMedida(tam);
            int altoTotal = tam + (opciones.Etiquetas ? Px(opciones.TamTexto + 9) : 0);
            int y = celda.Top + Math.Max(0, (celda.Height - altoTotal) / 2);
            var rect = new Rectangle(celda.Left + (celda.Width - tam) / 2, y, tam, tam);
            if (gesto == Gesto.Reordenar && indice == iconoPulsado)
            {
                using (var atributos = new System.Drawing.Imaging.ImageAttributes())
                {
                    atributos.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = .44f });
                    g.DrawImage(bitmap, rect, 0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel, atributos);
                }
            }
            else g.DrawImageUnscaled(bitmap, rect);

            if (!opciones.Etiquetas) return;
            int anchoNombre = Math.Max(1, celda.Width - Px(8));
            var etiqueta = new Rectangle(celda.Left + (celda.Width - anchoNombre) / 2, rect.Bottom + Px(5),
                anchoNombre, Px(opciones.TamTexto + 4));
            Aspecto.Texto(g, item.Nombre, etiqueta, Px(opciones.TamTexto), FontStyle.Regular,
                TextoPanel, StringAlignment.Center, "Segoe UI Semibold");
        }

        private void DibujarPie(Graphics g, int total, int paginas, int inicio, int fin)
        {
            Linea(g, Height - Px(41));
            string estado = paginas > 1 ? (inicio + 1) + "–" + fin + " de " + total : total + (total == 1 ? " icono" : " iconos");
            Aspecto.Texto(g, estado, new Rectangle(Px(20), Height - Px(36), Width - Px(126), Px(29)),
                Px(11), FontStyle.Regular, TextoSecundario, StringAlignment.Near);
            if (paginas > 1)
            {
                DibujarBoton(g, BotonAnterior, "anterior", opciones.Pagina > 0);
                DibujarBoton(g, BotonSiguiente, "siguiente", opciones.Pagina + 1 < paginas);
            }
            if (!opciones.Bloqueado)
                Aspecto.Simbolo(g, "tamano", Centro(BotonTamano), escala, BotonTamano.Contains(puntero) ? TextoPanel : AcentoPanel);
        }

        private void DibujarBoton(Graphics g, Rectangle r, string simbolo, bool activo)
        {
            int alfa = activo ? (r.Contains(puntero) ? 70 : 31) : 12;
            Aspecto.RellenarRedondeado(g, Color.FromArgb(alfa, 255, 193, 163), r, Px(8));
            Aspecto.Simbolo(g, simbolo, Centro(r), escala, activo ? TextoPanel : Color.FromArgb(85, TextoSecundario));
        }

        private void Linea(Graphics g, int y)
        {
            using (var pincel = new Pen(Color.FromArgb(55, 255, 211, 184), escala))
                g.DrawLine(pincel, Px(16), y, Width - Px(16), y);
        }

        private static PointF Centro(Rectangle r) { return new PointF(r.Left + r.Width * .5f, r.Top + r.Height * .5f); }
    }
}
