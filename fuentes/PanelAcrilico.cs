using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AcrilicoEscritorio
{
    internal sealed partial class PanelAcrilico : Form
    {
        private const string TituloReferencia = "GalindGCustomize - referencia de escritorio";
        private enum Gesto { Ninguno, Mover, Redimensionar, ElegirIcono, Reordenar }
        private readonly Configuracion opciones;
        private readonly ArchivoConfiguracion archivo;
        private readonly Aspecto aspecto = new Aspecto();
        private readonly Dictionary<string, IconoPanel> iconos = new Dictionary<string, IconoPanel>(StringComparer.OrdinalIgnoreCase);
        private readonly ToolTip ayudas = new ToolTip { InitialDelay = 600, ReshowDelay = 300 };
        private readonly Timer arrastre = new Timer { Interval = 16 };
        private readonly Timer seguimientoEscritorio = new Timer { Interval = 200 };
        private NativeWindow referenciaEscritorio;
        private readonly NotifyIcon bandeja;
        private readonly Icon iconoPrograma;
        private readonly Windows.EventoVentana eventoEscritorio;
        private IntPtr hook;
        private Lienzo lienzo;
        private float escala = 1;
        private Gesto gesto;
        private Point puntero = new Point(-1, -1);
        private Point puntoInicial;
        private Point ultimoPunto;
        private Rectangle marcoInicial;
        private int iconoPulsado = -1;
        private int destino = -1;
        private bool inicializado;
        private bool cerrado;
        private bool ordenPendiente;
        private bool colocandoEnEscritorio;
        private bool escritorioAlFrente;
        private bool preparandoMenu;

        public PanelAcrilico(Configuracion opciones, ArchivoConfiguracion archivo, bool soloPrueba = false)
        {
            this.opciones = opciones;
            this.archivo = archivo;
            carpetaAccesos = new CarpetaAccesos(CarpetaAccesos.EnDocumentos, opciones, archivo);
            sincronizacion.Tick += delegate { Intentar(ActualizarCarpeta); };
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Text = Windows.NombrePrograma;
            AllowDrop = true;
            Bounds = opciones.AjustarPantalla();
            aspecto.Cargar(opciones);
            arrastre.Tick += delegate
            {
                Point punto = Cursor.Position;
                if ((MouseButtons & MouseButtons.Left) == 0) TerminarGesto(punto);
                else ActualizarGesto(punto);
            };

            eventoEscritorio = delegate { ActualizarOrden(false); };
            seguimientoEscritorio.Tick += delegate { ActualizarOrden(false); };
            if (!soloPrueba)
            {
                iconoPrograma = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();
                bandeja = new NotifyIcon { Text = Text, Icon = iconoPrograma, Visible = true };
                bandeja.MouseUp += delegate(object sender, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Right) AbrirMenu(Cursor.Position, true);
                    if (e.Button == MouseButtons.Left) MostrarPanel();
                };
                SystemEvents.DisplaySettingsChanged += PantallaCambiada;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var p = base.CreateParams;
                // ShowInTaskbar = false creates a hidden owner that can keep this window above other apps.
                p.ExStyle &= ~0x00040000; // WS_EX_APPWINDOW.
                p.ExStyle |= 0x80000 | 0x00000080 | 0x08000000; // Layered, tool window, no activate.
                return p;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            escala = Math.Max(1, Windows.GetDpiForWindow(Handle) / 96f);
            inicializado = true;
            Renderizar();
            if (bandeja != null)
            {
                CrearReferenciaEscritorio();
                ColocarEnEscritorio(false);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (bandeja != null)
            {
                hook = Windows.SetWinEventHook(3, 3, IntPtr.Zero, eventoEscritorio, 0, 0, 0);
                seguimientoEscritorio.Start();
                ProgramarOrden();
                Intentar(delegate
                {
                    carpetaAccesos.RecuperarTraslado();
                    ActualizarCarpeta();
                });
                Guardar();
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Windows.WmPosicionCambiando)
            {
                base.WndProc(ref m);
                Windows.PreservarOrden(m.LParam, colocandoEnEscritorio);
                return;
            }
            if (m.Msg == Windows.WmActivacionRaton)
            {
                m.Result = new IntPtr(3); // MA_NOACTIVATE: entrega el clic sin robar foco.
                return;
            }
            if (m.Msg == Windows.WmCambioDpi && inicializado)
            {
                escala = Math.Max(1, (m.WParam.ToInt32() & 0xffff) / 96f);
                Renderizar();
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        private void PantallaCambiada(object sender, EventArgs e)
        {
            if (!IsHandleCreated || cerrado) return;
            BeginInvoke(new Action(delegate
            {
                Bounds = opciones.AjustarPantalla();
                Renderizar();
                ProgramarOrden();
            }));
        }

        private void ProgramarOrden()
        {
            if (cerrado || ordenPendiente || !IsHandleCreated) return;
            ordenPendiente = true;
            BeginInvoke(new Action(delegate
            {
                ordenPendiente = false;
                ActualizarOrden(true);
            }));
        }

        private void CrearReferenciaEscritorio()
        {
            // El escritorio adelantado cruza esta ventana oculta, que siempre permanece al fondo.
            referenciaEscritorio = new NativeWindow();
            referenciaEscritorio.CreateHandle(new CreateParams { Caption = TituloReferencia,
                Style = unchecked((int)0x88000000), ExStyle = 0x08000080 }); // Popup deshabilitado, sin activación.
            Windows.PonerSobreEscritorio(referenciaEscritorio.Handle);
        }

        private void ActualizarOrden(bool forzar)
        {
            if (cerrado || !IsHandleCreated || referenciaEscritorio == null) return;
            bool mostrar = Windows.EscritorioAlFrente(Handle, referenciaEscritorio.Handle, TituloReferencia, preparandoMenu);
            bool restaurar = Windows.IsIconic(Handle) || (mostrar && !Windows.IsWindowVisible(Handle));
            if (restaurar) Windows.ShowWindow(Handle, 4); // SW_SHOWNOACTIVATE.
            if (forzar || restaurar || mostrar != escritorioAlFrente) ColocarEnEscritorio(mostrar);
        }

        private void ColocarEnEscritorio(bool mostrar)
        {
            colocandoEnEscritorio = true;
            try
            {
                if (Windows.PonerSobreEscritorio(Handle, mostrar)) escritorioAlFrente = mostrar;
            }
            finally { colocandoEnEscritorio = false; }
        }

        private void MostrarPanel()
        {
            if (!Visible) Show();
            Windows.ShowWindow(Handle, 4);
            ProgramarOrden();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (inicializado && WindowState == FormWindowState.Normal) Renderizar();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || preparandoMenu) return;
            if (BotonAgregar.Contains(e.Location)) { AbrirMenuAgregar(); return; }
            if (BotonMenu.Contains(e.Location)) { AbrirMenu(PointToScreen(new Point(BotonMenu.Left, BotonMenu.Bottom)), false); return; }
            if (Malla.Paginas(opciones.Accesos.Count) > 1)
            {
                if (BotonAnterior.Contains(e.Location)) { CambiarPagina(-1); return; }
                if (BotonSiguiente.Contains(e.Location)) { CambiarPagina(1); return; }
            }
            if (!opciones.Bloqueado && Barra.Contains(e.Location)) EmpezarGesto(Gesto.Mover, PointToScreen(e.Location));
            else if (!opciones.Bloqueado && BotonTamano.Contains(e.Location)) EmpezarGesto(Gesto.Redimensionar, PointToScreen(e.Location));
            else if (e.Clicks < 2)
            {
                iconoPulsado = IndiceEn(e.Location);
                if (iconoPulsado >= 0) EmpezarGesto(Gesto.ElegirIcono, PointToScreen(e.Location));
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            int indice = IndiceEn(e.Location);
            if (e.Button == MouseButtons.Left && indice >= 0 && gesto != Gesto.Reordenar) AbrirAcceso(opciones.Accesos[indice]);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && gesto != Gesto.Ninguno) TerminarGesto(PointToScreen(e.Location));
            if (e.Button != MouseButtons.Right) return;
            int indice = IndiceEn(e.Location);
            if (indice >= 0) AbrirMenuIcono(opciones.Accesos[indice], PointToScreen(e.Location));
            else AbrirMenu(PointToScreen(e.Location), false);
        }

        private void EmpezarGesto(Gesto tipo, Point punto)
        {
            gesto = tipo;
            puntoInicial = ultimoPunto = punto;
            marcoInicial = Bounds;
            Capture = true;
            ayudas.Hide(this);
            arrastre.Start();
        }

        private void ActualizarGesto(Point punto)
        {
            if (gesto == Gesto.Ninguno || punto == ultimoPunto) return;
            ultimoPunto = punto;
            int dx = punto.X - puntoInicial.X;
            int dy = punto.Y - puntoInicial.Y;
            if (gesto == Gesto.Mover)
            {
                Windows.SetWindowPos(Handle, IntPtr.Zero, marcoInicial.Left + dx, marcoInicial.Top + dy, 0, 0,
                    Windows.NoActivar | 0x0001 | 0x0004);
            }
            if (gesto == Gesto.Redimensionar)
            {
                var area = Screen.FromPoint(Location).WorkingArea;
                int ancho = Configuracion.Limitar(marcoInicial.Width + dx, Px(225), Math.Max(Px(225), Math.Min(1600, area.Right - Left)));
                int alto = Configuracion.Limitar(marcoInicial.Height + dy, Px(270), Math.Max(Px(270), Math.Min(1700, area.Bottom - Top)));
                Windows.SetWindowPos(Handle, IntPtr.Zero, 0, 0, ancho, alto, Windows.NoActivar | 0x0002 | 0x0004);
            }
            if (gesto == Gesto.ElegirIcono && (Math.Abs(dx) > Px(6) || Math.Abs(dy) > Px(6))) gesto = Gesto.Reordenar;
            if (gesto == Gesto.Reordenar) MarcarDestino(Malla.CeldaEn(PointToClient(punto)));
        }

        private void TerminarGesto(Point punto)
        {
            if (gesto == Gesto.Ninguno) return;
            ActualizarGesto(punto);
            var modo = gesto;
            int origen = iconoPulsado;
            int celda = destino;
            gesto = Gesto.Ninguno;
            iconoPulsado = destino = -1;
            arrastre.Stop();
            Capture = false;
            if (modo == Gesto.Reordenar && celda >= 0 && origen >= 0)
            {
                int indice = Math.Min(opciones.Accesos.Count - 1, opciones.Pagina * Malla.Capacidad + celda);
                if (indice != origen)
                {
                    var item = opciones.Accesos[origen];
                    opciones.Accesos.RemoveAt(origen);
                    opciones.Accesos.Insert(indice, item);
                    Guardar();
                }
            }
            if (modo == Gesto.Mover || modo == Gesto.Redimensionar)
            {
                Guardar();
                Bounds = opciones.AjustarPantalla();
                Guardar();
            }
            ActualizarPuntero(PointToClient(punto), true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (gesto != Gesto.Ninguno) ActualizarGesto(PointToScreen(e.Location));
            else ActualizarPuntero(e.Location, false);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (gesto == Gesto.Ninguno) ActualizarPuntero(new Point(-1, -1), false);
        }

        private void ActualizarPuntero(Point punto, bool forzar)
        {
            int previo = IndiceEn(puntero);
            int actual = IndiceEn(punto);
            bool repintar = forzar || previo != actual || CambioHover(punto, BotonAgregar) || CambioHover(punto, BotonMenu) ||
                CambioHover(punto, BotonAnterior) || CambioHover(punto, BotonSiguiente) || CambioHover(punto, BotonTamano);
            puntero = punto;
            Cursor = !opciones.Bloqueado && BotonTamano.Contains(punto) ? Cursors.SizeNWSE :
                !opciones.Bloqueado && Barra.Contains(punto) && !BotonAgregar.Contains(punto) && !BotonMenu.Contains(punto) ? Cursors.SizeAll :
                actual >= 0 || BotonAgregar.Contains(punto) || BotonMenu.Contains(punto) ? Cursors.Hand : Cursors.Default;
            if (repintar)
            {
                string ayuda = actual >= 0 ? opciones.Accesos[actual].Nombre :
                    BotonAgregar.Contains(punto) ? "Añadir iconos" : BotonMenu.Contains(punto) ? "Opciones del panel" :
                    BotonTamano.Contains(punto) && !opciones.Bloqueado ? "Cambiar tamaño" : null;
                ayudas.SetToolTip(this, ayuda);
                Renderizar();
            }
        }

        private bool CambioHover(Point punto, Rectangle zona) { return zona.Contains(punto) != zona.Contains(puntero); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e.Delta != 0) CambiarPagina(e.Delta < 0 ? 1 : -1);
        }

        private void CambiarPagina(int paso)
        {
            int pagina = Configuracion.Limitar(opciones.Pagina + paso, 0, Malla.Paginas(opciones.Accesos.Count) - 1);
            if (pagina == opciones.Pagina) return;
            destino = gesto == Gesto.Reordenar ? Malla.CeldaEn(PointToClient(Cursor.Position)) : -1;
            opciones.Pagina = pagina;
            Renderizar();
            Guardar();
        }

        private int IndiceEn(Point punto)
        {
            var malla = Malla;
            int celda = malla.CeldaEn(punto);
            int indice = opciones.Pagina * malla.Capacidad + celda;
            return celda >= 0 && indice >= 0 && indice < opciones.Accesos.Count ? indice : -1;
        }

        protected override void OnDragEnter(DragEventArgs e) { OnDragOver(e); }

        protected override void OnDragOver(DragEventArgs e)
        {
            bool permitido = e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop);
            var efecto = (e.AllowedEffect & DragDropEffects.Link) != 0 ? DragDropEffects.Link :
                (e.AllowedEffect & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;
            e.Effect = permitido ? efecto : DragDropEffects.None;
            MarcarDestino(e.Effect == DragDropEffects.None ? -1 : Malla.CeldaEn(PointToClient(new Point(e.X, e.Y))));
        }

        protected override void OnDragLeave(EventArgs e) { MarcarDestino(-1); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            if (e.Data != null && e.Effect != DragDropEffects.None)
            {
                var rutas = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (rutas != null) Agregar(rutas, destino);
            }
            MarcarDestino(-1);
        }

        private void MarcarDestino(int celda)
        {
            if (destino == celda) return;
            destino = celda;
            Renderizar();
        }

        private void Agregar(IEnumerable<string> rutas, int celda = -1)
        {
            var conocidas = new HashSet<string>(opciones.Accesos.Select(i => i.Ruta), StringComparer.OrdinalIgnoreCase);
            var nuevos = rutas.Where(r => (File.Exists(r) || Directory.Exists(r)) && conocidas.Add(r)).Select(Acceso.DesdeRuta).ToArray();
            if (nuevos.Length == 0) return;
            int indice = celda < 0 ? opciones.Accesos.Count : Math.Min(opciones.Accesos.Count, opciones.Pagina * Malla.Capacidad + celda);
            opciones.Accesos.InsertRange(indice, nuevos);
            opciones.Pagina = indice / Malla.Capacidad;
            Renderizar();
            Guardar();
        }

        private static void AbrirAcceso(Acceso item)
        {
            try { using (Process.Start(new ProcessStartInfo { FileName = item.Ruta, UseShellExecute = true })) { } }
            catch (Win32Exception ex) { Dialogos.Avisar("No se pudo abrir «" + item.Nombre + "».\n" + ex.Message); }
        }

        private void AbrirMenuAgregar()
        {
            var menu = NuevoMenu();
            OpcionesAgregar(menu);
            MostrarMenu(menu, PointToScreen(new Point(BotonAgregar.Left, BotonAgregar.Bottom)));
        }

        private void OpcionesAgregar(ContextMenuStrip menu)
        {
            menu.Items.Add("Abrir carpeta de accesos", null, delegate { AbrirCarpetaAccesos(); });
            menu.Items.Add("Del escritorio…", null, delegate { Agregar(Dialogos.ElegirEscritorio(opciones.Accesos)); });
            menu.Items.Add("Archivos o accesos…", null, delegate
            {
                using (var elegir = new OpenFileDialog { Multiselect = true, Title = "Añadir archivos o accesos al acrílico" })
                    if (elegir.ShowDialog() == DialogResult.OK) Agregar(elegir.FileNames);
            });
            menu.Items.Add("Carpeta…", null, delegate
            {
                using (var elegir = new FolderBrowserDialog { Description = "Elige una carpeta para añadir", ShowNewFolderButton = false })
                    if (elegir.ShowDialog() == DialogResult.OK) Agregar(new[] { elegir.SelectedPath });
            });
        }

        private void AbrirMenu(Point punto, bool desdeBandeja)
        {
            var menu = NuevoMenu();
            if (desdeBandeja) menu.Items.Add("Mostrar panel", null, delegate { MostrarPanel(); });
            var agregar = new ToolStripMenuItem("Añadir iconos");
            OpcionesAgregar((ContextMenuStrip)(agregar.DropDown = NuevoMenu()));
            menu.Items.Add(agregar);
            menu.Items.Add("Personalizar…", null, delegate
            {
                if (!Dialogos.Personalizar(opciones)) return;
                aspecto.Cargar(opciones);
                Renderizar();
                Guardar();
            });
            menu.Items.Add(MenuColorVidrio());
            menu.Items.Add(opciones.Bloqueado ? "Desbloquear panel" : "Fijar panel", null, delegate
            {
                opciones.Bloqueado = !opciones.Bloqueado;
                Renderizar();
                Guardar();
            });
            menu.Items.Add("Restablecer posición y tamaño", null, delegate
            {
                opciones.Ancho = opciones.Alto = 0;
                Bounds = opciones.AjustarPantalla();
                Renderizar();
                Guardar();
            });
            menu.Items.Add(new ToolStripSeparator());
            if (File.Exists(Programa.FondoOriginal))
                menu.Items.Add("Aplicar fondo sin cuadro", null, delegate { Intentar(delegate { Windows.AplicarFondo(Programa.FondoOriginal); }); });
            var inicio = new ToolStripMenuItem("Abrir al iniciar sesión") { Checked = Windows.IniciaConWindows };
            inicio.Click += delegate { Intentar(delegate { Windows.CambiarInicio(!Windows.IniciaConWindows); }); };
            menu.Items.Add(inicio);
            menu.Items.Add("Cerrar " + Windows.NombrePrograma, null, delegate { Close(); });
            MostrarMenu(menu, punto);
        }

        private ToolStripMenuItem MenuColorVidrio()
        {
            var color = new ToolStripMenuItem("Color del vidrio");
            var paleta = NuevoMenu();
            paleta.ShowCheckMargin = true;
            color.DropDown = paleta;
            AgregarTono(paleta, "Original", null);
            AgregarTono(paleta, "Azul", 0x2d6df3);
            AgregarTono(paleta, "Blanco", 0xffffff);
            AgregarTono(paleta, "Negro", 0x000000);
            paleta.Items.Add(new ToolStripSeparator());
            paleta.Items.Add("Elegir color…", null, delegate
            {
                using (var elegir = new ColorDialog { FullOpen = true,
                    Color = opciones.TinteVidrio.HasValue ? Aspecto.ColorTinte(opciones.TinteVidrio.Value) : Aspecto.Cobre })
                {
                    if (elegir.ShowDialog() == DialogResult.OK) CambiarTinte(elegir.Color.ToArgb() & 0xffffff);
                }
            });
            return color;
        }

        private void AgregarTono(ContextMenuStrip menu, string nombre, int? tinte)
        {
            var opcion = new ToolStripMenuItem(nombre) { Checked = opciones.TinteVidrio == tinte };
            opcion.Click += delegate { CambiarTinte(tinte); };
            menu.Items.Add(opcion);
        }

        private void CambiarTinte(int? tinte)
        {
            opciones.TinteVidrio = tinte;
            Renderizar();
            Guardar();
        }

        private void AbrirMenuIcono(Acceso item, Point punto)
        {
            var menu = NuevoMenu();
            menu.Items.Add("Abrir", null, delegate { AbrirAcceso(item); });
            menu.Items.Add("Cambiar nombre en el panel…", null, delegate
            {
                string nombre = Dialogos.CambiarNombre(item.Nombre);
                if (string.IsNullOrWhiteSpace(nombre)) return;
                item.Nombre = nombre;
                Renderizar();
                Guardar();
            });
            if (carpetaAccesos.Contiene(item.Ruta)) menu.Items.Add("Abrir carpeta de accesos", null, delegate { AbrirCarpetaAccesos(); });
            else menu.Items.Add("Quitar del panel", null, delegate
            {
                opciones.Accesos.Remove(item);
                IconoPanel bitmap;
                if (iconos.TryGetValue(item.Ruta, out bitmap)) { bitmap.Dispose(); iconos.Remove(item.Ruta); }
                Renderizar();
                Guardar();
            });
            MostrarMenu(menu, punto);
        }

        private static ContextMenuStrip NuevoMenu()
        {
            return new ContextMenuStrip { ShowImageMargin = false, Renderer = new ToolStripProfessionalRenderer(new ColoresMenu()),
                ForeColor = Aspecto.Marfil };
        }

        private void MostrarMenu(ContextMenuStrip menu, Point punto)
        {
            if (preparandoMenu) { menu.Dispose(); return; }
            preparandoMenu = true;
            ayudas.Hide(this);
            menu.Closed += delegate
            {
                preparandoMenu = false;
                if (!cerrado) BeginInvoke(new Action(menu.Dispose));
            };
            menu.Show(punto);
        }

        private void Guardar()
        {
            if (WindowState != FormWindowState.Normal || Width < 225 || Height < 270) return;
            opciones.X = Left;
            opciones.Y = Top;
            opciones.Ancho = Width;
            opciones.Alto = Height;
            Intentar(delegate { archivo.Guardar(opciones); });
        }

        private static void Intentar(Action accion)
        {
            try { accion(); }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception || ex is System.Runtime.InteropServices.COMException)) throw;
                Dialogos.Avisar(ex.Message);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (bandeja != null) Guardar();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !cerrado)
            {
                cerrado = true;
                SystemEvents.DisplaySettingsChanged -= PantallaCambiada;
                if (hook != IntPtr.Zero) Windows.UnhookWinEvent(hook);
                if (bandeja != null) bandeja.Dispose();
                if (iconoPrograma != null) iconoPrograma.Dispose();
                ayudas.Dispose();
                arrastre.Dispose();
                seguimientoEscritorio.Dispose();
                if (referenciaEscritorio != null) referenciaEscritorio.DestroyHandle();
                sincronizacion.Dispose();
                if (observador != null) observador.Dispose();
                if (lienzo != null) lienzo.Dispose();
                foreach (var bitmap in iconos.Values) bitmap.Dispose();
                aspecto.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class ColoresMenu : ProfessionalColorTable
        {
            private static readonly Color baseMenu = Color.FromArgb(42, 31, 36);
            private static readonly Color seleccionado = Color.FromArgb(102, 62, 54);
            public override Color ToolStripDropDownBackground { get { return baseMenu; } }
            public override Color MenuBorder { get { return Color.FromArgb(140, 92, 76); } }
            public override Color MenuItemSelected { get { return seleccionado; } }
            public override Color MenuItemBorder { get { return seleccionado; } }
            public override Color MenuItemSelectedGradientBegin { get { return seleccionado; } }
            public override Color MenuItemSelectedGradientEnd { get { return seleccionado; } }
            public override Color SeparatorDark { get { return Color.FromArgb(105, 75, 68); } }
            public override Color SeparatorLight { get { return baseMenu; } }
            public override Color CheckBackground { get { return seleccionado; } }
        }
    }
}
