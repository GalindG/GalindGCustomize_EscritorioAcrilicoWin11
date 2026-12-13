using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Instalador de " + AcrilicoEscritorio.Windows.NombrePrograma)]
[assembly: AssemblyProduct(AcrilicoEscritorio.Windows.NombrePrograma)]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace AcrilicoEscritorio
{
    internal static class Instalador
    {
        private static readonly string Carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs", Windows.NombrePrograma);
        private static readonly string Ejecutable = Path.Combine(Carpeta, Windows.NombrePrograma + ".exe");
        private const string Fondo = "FondoPantallaSinCuadro.jpg";
        private const string RecursoFondo = "GGC.Fondo";
        private static readonly bool IncluyeFondo = Assembly.GetExecutingAssembly().GetManifestResourceInfo(RecursoFondo) != null;
        private const string Vidrio = "CuadroAcrilico.png";
        private static readonly Color Marfil = Color.FromArgb(255, 241, 229);
        private static readonly Color Suave = Color.FromArgb(224, 195, 182);
        private static readonly Color Cobre = Color.FromArgb(125, 75, 59);

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var icono = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using (var ventana = new Form { Text = "Instalar " + Windows.NombrePrograma, ClientSize = new Size(545, 478),
                MinimumSize = new Size(550, 510), AutoScaleMode = AutoScaleMode.Dpi, StartPosition = FormStartPosition.CenterScreen,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                Font = new Font("Segoe UI", 10), BackColor = Color.FromArgb(36, 27, 32), ForeColor = Marfil, Icon = icono })
            {
                var contenido = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false,
                    Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 12), AutoScroll = true };
                var titulo = Texto(Windows.NombrePrograma, 23, Marfil);
                titulo.Font = new Font("Segoe UI Semibold", 23);
                contenido.Controls.Add(titulo);
                contenido.Controls.Add(Texto("Instalación para tu cuenta de Windows", 11, Suave));

                var inicio = Casilla("Abrir el panel al iniciar sesión");
                var mover = Casilla("Mover los accesos visibles del escritorio personal a Documentos");
                var papelera = Casilla("Añadir la Papelera con su icono actual de Windows");
                var ocultar = Casilla("Ocultar el icono original de la Papelera del escritorio");
                ocultar.Margin = new Padding(22, 0, 0, 6);
                papelera.CheckedChanged += delegate { ocultar.Enabled = papelera.Checked; };
                var fondo = Casilla("Aplicar el fondo incluido");
                fondo.Checked = IncluyeFondo;
                contenido.Controls.AddRange(new Control[] { inicio, mover, papelera, ocultar });
                if (IncluyeFondo) contenido.Controls.Add(fondo);

                var descripcion = Texto("El panel leerá los accesos de Documentos\\Accesos del acrílico.", 10, Suave);
                descripcion.Margin = new Padding(0, 13, 0, 6);
                descripcion.MaximumSize = new Size(475, 0);
                contenido.Controls.Add(descripcion);

                var pie = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 63, FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(19, 6, 19, 6), BackColor = Color.FromArgb(47, 34, 40) };
                var instalar = Boton("Instalar", Cobre);
                var cerrar = Boton("Cerrar", Color.FromArgb(61, 46, 53));
                cerrar.Click += delegate { ventana.Close(); };
                pie.Controls.AddRange(new Control[] { instalar, cerrar });
                ventana.Controls.Add(contenido);
                ventana.Controls.Add(pie);
                contenido.BringToFront();
                ventana.AcceptButton = instalar;

                bool listo = false;
                instalar.Click += delegate
                {
                    if (listo)
                    {
                        try { using (Process.Start(new ProcessStartInfo { FileName = Ejecutable, UseShellExecute = true })) { } }
                        catch (Exception ex) { MessageBox.Show(ventana, ex.Message, ventana.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                        ventana.Close();
                        return;
                    }

                    instalar.Enabled = cerrar.Enabled = false;
                    ventana.UseWaitCursor = true;
                    try
                    {
                        var avisos = Instalar(inicio.Checked, mover.Checked, papelera.Checked, ocultar.Checked, fondo.Checked);
                        listo = true;
                        foreach (CheckBox ajuste in new[] { inicio, mover, papelera, ocultar, fondo }) ajuste.Enabled = false;
                        instalar.Text = "Abrir " + Windows.NombrePrograma;
                        descripcion.Text = avisos.Count == 0 ? "Instalación completa." : "El panel está instalado. Algunos accesos siguen en el escritorio.";
                        if (avisos.Count > 0) MessageBox.Show(ventana, string.Join("\n", avisos), ventana.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ventana, ex.Message, "Instalación pendiente", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    finally
                    {
                        ventana.UseWaitCursor = false;
                        instalar.Enabled = cerrar.Enabled = true;
                    }
                };
                Application.Run(ventana);
            }
        }

        private static List<string> Instalar(bool inicio, bool mover, bool incluirPapelera, bool ocultarPapelera, bool fondo)
        {
            if (File.Exists(Ejecutable) && !Windows.CerrarPanel(Ejecutable))
                throw new InvalidOperationException("Cierra el acrílico desde su icono junto al reloj y vuelve a pulsar Instalar.");

            using (var bloqueo = new Mutex(false, Windows.InstanciaPanel))
            {
                bool libre;
                try { libre = bloqueo.WaitOne(0); }
                catch (AbandonedMutexException) { libre = true; }
                if (!libre) throw new InvalidOperationException("Cierra el acrílico que está abierto y vuelve a pulsar Instalar.");
                try
                {
                    string recursos = Path.Combine(Carpeta, "recursos");
                    Directory.CreateDirectory(recursos);
                    GrabarRecurso("GGC.Acrilico", Path.Combine(recursos, Vidrio));
                    if (IncluyeFondo) GrabarRecurso(RecursoFondo, Path.Combine(recursos, Fondo));
                    GrabarRecurso("GGC.Panel", Ejecutable);

                    var archivo = new ArchivoConfiguracion(Windows.RutaConfiguracion);
                    var opciones = archivo.Cargar(false);
                    if (!File.Exists(Windows.RutaConfiguracion) && !File.Exists(Windows.RutaConfiguracion + ".bak"))
                    {
                        opciones.Columnas = 3;
                        opciones.TamIcono = 96;
                    }
                    var carpeta = new CarpetaAccesos(CarpetaAccesos.EnDocumentos, opciones, archivo);
                    Directory.CreateDirectory(carpeta.Ruta);
                    var avisos = new List<string>();
                    if (mover) carpeta.Trasladar(ArchivoConfiguracion.Escritorio(false).Select(a => a.Ruta), avisos);
                    if (incluirPapelera) Papelera.Agregar(carpeta.Ruta, ocultarPapelera);
                    carpeta.RecuperarTraslado();
                    carpeta.Sincronizar();
                    archivo.Guardar(opciones);

                    var programas = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                    Directory.CreateDirectory(programas);
                    Windows.CrearAccesoDirecto(Path.Combine(programas, Windows.NombrePrograma + ".lnk"), Ejecutable, "Panel acrílico para el escritorio");
                    Windows.CambiarInicio(inicio, Ejecutable);
                    if (fondo) Windows.AplicarFondo(Path.Combine(recursos, Fondo));
                    return avisos;
                }
                finally { bloqueo.ReleaseMutex(); }
            }
        }

        private static void GrabarRecurso(string nombre, string destino)
        {
            using (var recurso = Assembly.GetExecutingAssembly().GetManifestResourceStream(nombre))
            {
                if (recurso == null) throw new IOException("El instalador no contiene uno de los archivos necesarios.");
                string temporal = destino + ".instalando";
                try
                {
                    using (var salida = File.Create(temporal)) recurso.CopyTo(salida);
                    if (File.Exists(destino)) File.Replace(temporal, destino, null);
                    else File.Move(temporal, destino);
                }
                finally { if (File.Exists(temporal)) File.Delete(temporal); }
            }
        }

        private static Label Texto(string texto, int tam, Color color)
        {
            return new Label { Text = texto, ForeColor = color, Font = new Font("Segoe UI", tam), AutoSize = true,
                Margin = new Padding(0, 0, 0, 9) };
        }

        private static CheckBox Casilla(string texto)
        {
            return new CheckBox { Text = texto, AutoSize = true, Checked = true, Margin = new Padding(0, 4, 0, 4) };
        }

        private static Button Boton(string texto, Color color)
        {
            var boton = new Button { Text = texto, AutoSize = true, MinimumSize = new Size(102, 38),
                BackColor = color, ForeColor = Marfil, FlatStyle = FlatStyle.Flat };
            boton.FlatAppearance.BorderColor = Cobre;
            return boton;
        }
    }
}
