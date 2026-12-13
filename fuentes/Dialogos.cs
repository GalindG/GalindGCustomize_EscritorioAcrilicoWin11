using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace AcrilicoEscritorio
{
    internal static class Dialogos
    {
        private static readonly Color Fondo = Color.FromArgb(33, 26, 31);
        private static readonly Color ControlFondo = Color.FromArgb(54, 43, 50);

        public static Form Crear(string titulo, Size tam)
        {
            return new Form { Text = titulo, Width = tam.Width, Height = tam.Height, BackColor = Fondo,
                ForeColor = Aspecto.Marfil, Font = new Font("Segoe UI", 10), StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog, AutoScaleMode = AutoScaleMode.Dpi,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = true };
        }

        public static Button Boton(string texto, EventHandler click)
        {
            var boton = new Button { Text = texto, AutoSize = true, MinimumSize = new Size(80, 31),
                FlatStyle = FlatStyle.Flat, Margin = new Padding(5), BackColor = ControlFondo, ForeColor = Aspecto.Marfil };
            boton.FlatAppearance.BorderColor = Color.FromArgb(113, 79, 70);
            if (click != null) boton.Click += click;
            return boton;
        }

        public static FlowLayoutPanel Pie(Form forma, string confirmar)
        {
            var pie = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(8, 4, 8, 4) };
            var aceptar = Boton(confirmar, null);
            aceptar.DialogResult = DialogResult.OK;
            aceptar.BackColor = Color.FromArgb(119, 66, 52);
            var cancelar = Boton("Cancelar", null);
            cancelar.DialogResult = DialogResult.Cancel;
            pie.Controls.AddRange(new Control[] { aceptar, cancelar });
            forma.AcceptButton = aceptar;
            forma.CancelButton = cancelar;
            forma.Controls.Add(pie);
            return pie;
        }

        private static TextBox Campo(string texto, int maximo)
        {
            return new TextBox { Text = texto, MaxLength = maximo, Dock = DockStyle.Fill,
                BackColor = ControlFondo, ForeColor = Aspecto.Marfil, BorderStyle = BorderStyle.FixedSingle };
        }

        private static Label Etiqueta(string texto)
        {
            return new Label { Text = texto, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 8, 4) };
        }

        private static TrackBar Deslizador(int min, int max, int valor)
        {
            return new TrackBar { Minimum = min, Maximum = max, Value = valor, Dock = DockStyle.Fill,
                TickStyle = TickStyle.None, AutoSize = false, Height = 28, BackColor = Fondo };
        }

        public static bool Personalizar(Configuracion opciones)
        {
            using (var forma = Crear("Personalizar acrílico", new Size(510, 480)))
            {
                var tabla = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(19, 14, 19, 4), ColumnCount = 3,
                    RowCount = 9 };
                tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
                tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                tabla.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
                for (int fila = 0; fila < tabla.RowCount; fila++) tabla.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));

                var titulo = Campo(opciones.Titulo, 36);
                var iconos = Deslizador(22, 256, opciones.TamIcono);
                iconos.LargeChange = 16;
                var texto = Deslizador(11, 22, opciones.TamTexto);
                var columnas = new NumericUpDown { Minimum = 0, Maximum = 12, Value = opciones.Columnas, Width = 55,
                    AccessibleName = "Columnas", BackColor = ControlFondo, ForeColor = Aspecto.Marfil };
                var distancia = Deslizador(0, 28, opciones.Separacion);
                var opacidad = Deslizador(22, 100, opciones.Opacidad);
                var etiquetas = new CheckBox { Text = "Mostrar nombres", AutoSize = true, Checked = opciones.Etiquetas, Anchor = AnchorStyles.Left };
                var bloqueado = new CheckBox { Text = "Fijar posición y tamaño", AutoSize = true, Checked = opciones.Bloqueado, Anchor = AnchorStyles.Left };
                string imagen = opciones.Imagen;
                int[] recorte = opciones.Recorte;

                tabla.Controls.Add(Etiqueta("Título"), 0, 0);
                tabla.Controls.Add(titulo, 1, 0);
                tabla.SetColumnSpan(titulo, 2);
                var valores = new[] { iconos, texto, distancia, opacidad };
                var nombres = new[] { "Tamaño de iconos", "Tamaño de nombres", "Separación", "Opacidad del vidrio" };
                for (int i = 0; i < valores.Length; i++)
                {
                    var control = valores[i];
                    string unidad = control == opacidad ? "%" : " px";
                    var valor = Etiqueta(control.Value + unidad);
                    control.AccessibleName = nombres[i];
                    control.ValueChanged += delegate { valor.Text = control.Value + unidad; };
                    tabla.Controls.Add(Etiqueta(nombres[i]), 0, i + 1);
                    tabla.Controls.Add(control, 1, i + 1);
                    tabla.Controls.Add(valor, 2, i + 1);
                }
                var filaColumnas = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
                filaColumnas.Controls.Add(columnas);
                filaColumnas.Controls.Add(Etiqueta("0 = automático"));
                tabla.Controls.Add(Etiqueta("Columnas"), 0, 5);
                tabla.Controls.Add(filaColumnas, 1, 5);
                tabla.SetColumnSpan(filaColumnas, 2);
                tabla.Controls.Add(etiquetas, 1, 6);
                tabla.SetColumnSpan(etiquetas, 2);
                tabla.Controls.Add(bloqueado, 1, 7);
                tabla.SetColumnSpan(bloqueado, 2);
                var aspecto = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
                var original = Boton("Original", null);
                original.Enabled = imagen != null;
                original.Click += delegate { imagen = null; recorte = null; original.Enabled = false; };
                aspecto.Controls.Add(Boton("Elegir imagen…", delegate
                {
                    using (var archivo = new OpenFileDialog { Filter = "Imágenes|*.png;*.jpg;*.jpeg;*.bmp;*.gif", Title = "Elegir imagen del acrílico" })
                    {
                        if (archivo.ShowDialog(forma) != DialogResult.OK) return;
                        Bitmap bitmap;
                        if (!Aspecto.AbrirImagen(archivo.FileName, out bitmap))
                        {
                            Avisar("No se pudo abrir la imagen seleccionada.", forma);
                            return;
                        }
                        using (bitmap)
                        {
                            Rectangle zona;
                            if (!Recortar(bitmap, forma, out zona)) return;
                            imagen = archivo.FileName;
                            recorte = new[] { zona.X, zona.Y, zona.Width, zona.Height };
                            original.Enabled = true;
                        }
                    }
                }));
                aspecto.Controls.Add(original);
                tabla.Controls.Add(Etiqueta("Imagen del vidrio"), 0, 8);
                tabla.Controls.Add(aspecto, 1, 8);
                tabla.SetColumnSpan(aspecto, 2);
                forma.Controls.Add(tabla);
                Pie(forma, "Guardar");
                tabla.BringToFront();

                if (forma.ShowDialog() != DialogResult.OK) return false;
                opciones.Titulo = titulo.Text;
                opciones.TamIcono = iconos.Value;
                opciones.TamTexto = texto.Value;
                opciones.Columnas = (int)columnas.Value;
                opciones.Separacion = distancia.Value;
                opciones.Opacidad = opacidad.Value;
                opciones.Etiquetas = etiquetas.Checked;
                opciones.Bloqueado = bloqueado.Checked;
                opciones.Imagen = imagen;
                opciones.Recorte = recorte;
                opciones.Validar();
                return true;
            }
        }

        private static bool Recortar(Bitmap imagen, IWin32Window propietario, out Rectangle zona)
        {
            using (var forma = Crear("Seleccionar rectángulo", new Size(780, 590)))
            using (var visor = new SelectorRectangulo(imagen))
            {
                var instrucciones = Etiqueta("Arrastra desde una esquina a la otra para seleccionar el rectángulo.");
                instrucciones.Dock = DockStyle.Top;
                instrucciones.Padding = new Padding(14, 8, 8, 6);
                visor.Dock = DockStyle.Fill;
                forma.Controls.Add(visor);
                forma.Controls.Add(instrucciones);
                var pie = Pie(forma, "Usar selección");
                pie.Controls.Add(Boton("Imagen completa", delegate { visor.SeleccionarTodo(); }));
                bool aprobado = forma.ShowDialog(propietario) == DialogResult.OK;
                zona = visor.Zona;
                return aprobado;
            }
        }

        public static string CambiarNombre(string nombre)
        {
            using (var forma = Crear("Renombrar icono", new Size(408, 155)))
            {
                var area = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 15, 14, 8) };
                var campo = Campo(nombre, 100);
                area.Controls.Add(campo);
                forma.Controls.Add(area);
                Pie(forma, "Guardar");
                area.BringToFront();
                campo.SelectAll();
                return forma.ShowDialog() == DialogResult.OK ? campo.Text.Trim() : null;
            }
        }

        public static IEnumerable<string> ElegirEscritorio(List<Acceso> existentes)
        {
            var agregados = new HashSet<string>(existentes.Select(a => a.Ruta), StringComparer.OrdinalIgnoreCase);
            var accesos = ArchivoConfiguracion.Escritorio(true).Where(a => !agregados.Contains(a.Ruta)).ToList();
            using (var forma = Crear("Añadir del escritorio", new Size(545, 510)))
            {
                var lista = new CheckedListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle,
                    BackColor = ControlFondo, ForeColor = Aspecto.Marfil, CheckOnClick = true, DisplayMember = "Nombre" };
                lista.Items.AddRange(accesos.ToArray());
                var area = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14) };
                area.Controls.Add(lista);
                forma.Controls.Add(area);
                var pie = Pie(forma, "Añadir selección");
                pie.Controls.Add(Boton("Marcar todos", delegate
                {
                    for (int i = 0; i < lista.Items.Count; i++) lista.SetItemChecked(i, true);
                }));
                area.BringToFront();
                return forma.ShowDialog() == DialogResult.OK
                    ? lista.CheckedItems.Cast<Acceso>().Select(a => a.Ruta).ToArray() : new string[0];
            }
        }

        public static void Avisar(string mensaje, IWin32Window propietario = null)
        {
            MessageBox.Show(propietario, mensaje, Windows.NombrePrograma, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    internal sealed class SelectorRectangulo : Control
    {
        private readonly Bitmap imagen;
        private Point inicio;
        private bool seleccionando;
        public Rectangle Zona { get; private set; }

        public SelectorRectangulo(Bitmap imagen)
        {
            this.imagen = imagen;
            DoubleBuffered = true;
            ResizeRedraw = true;
            Cursor = Cursors.Cross;
            SeleccionarTodo();
        }

        public void SeleccionarTodo() { Zona = new Rectangle(Point.Empty, imagen.Size); Invalidate(); }

        private Rectangle AreaImagen()
        {
            float escala = Math.Min((Width - 24f) / imagen.Width, (Height - 12f) / imagen.Height);
            int ancho = Math.Max(1, (int)(imagen.Width * escala));
            int alto = Math.Max(1, (int)(imagen.Height * escala));
            return new Rectangle((Width - ancho) / 2, (Height - alto) / 2, ancho, alto);
        }

        private Point EnImagen(Point punto)
        {
            var area = AreaImagen();
            return new Point(Configuracion.Limitar((punto.X - area.Left) * imagen.Width / area.Width, 0, imagen.Width),
                Configuracion.Limitar((punto.Y - area.Top) * imagen.Height / area.Height, 0, imagen.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var area = AreaImagen();
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(imagen, area);
            var seleccion = Rectangle.FromLTRB(area.Left + Zona.Left * area.Width / imagen.Width,
                area.Top + Zona.Top * area.Height / imagen.Height, area.Left + Zona.Right * area.Width / imagen.Width,
                area.Top + Zona.Bottom * area.Height / imagen.Height);
            using (var sombra = new Region(area))
            using (var pincel = new SolidBrush(Color.FromArgb(140, 19, 13, 18)))
            using (var linea = new Pen(Aspecto.Cobre, 2))
            {
                sombra.Exclude(seleccion);
                e.Graphics.FillRegion(pincel, sombra);
                e.Graphics.DrawRectangle(linea, seleccion);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !AreaImagen().Contains(e.Location)) return;
            inicio = EnImagen(e.Location);
            seleccionando = true;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!seleccionando) return;
            Point fin = EnImagen(e.Location);
            Zona = Rectangle.FromLTRB(Math.Min(inicio.X, fin.X), Math.Min(inicio.Y, fin.Y),
                Math.Max(inicio.X, fin.X), Math.Max(inicio.Y, fin.Y));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!seleccionando || e.Button != MouseButtons.Left) return;
            OnMouseMove(e);
            seleccionando = false;
            Capture = false;
            if (Zona.Width < 4 || Zona.Height < 4) SeleccionarTodo();
        }
    }
}
