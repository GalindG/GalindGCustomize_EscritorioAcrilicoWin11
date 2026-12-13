using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle(AcrilicoEscritorio.Windows.NombrePrograma)]
[assembly: AssemblyProduct(AcrilicoEscritorio.Windows.NombrePrograma)]
[assembly: AssemblyFileVersion("1.3.0.0")]

namespace AcrilicoEscritorio
{
    internal static class Programa
    {
        internal static readonly string Carpeta = AppDomain.CurrentDomain.BaseDirectory;
        internal static readonly string AcrilicoOriginal = RutaImagen("CuadroAcrilico.png");
        internal static readonly string FondoOriginal = RutaImagen("FondoPantallaSinCuadro.jpg");

        private static string RutaImagen(string nombre)
        {
            string instalada = Path.Combine(Carpeta, "recursos", nombre);
            if (File.Exists(instalada)) return instalada;
            string local = Path.Combine(Carpeta, nombre);
            return File.Exists(local) ? local : Path.GetFullPath(Path.Combine(Carpeta, "..", nombre));
        }

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--cerrar-instancia")
                return Windows.CerrarPanel(Path.Combine(Carpeta, Windows.NombrePrograma + ".exe")) &&
                    Windows.CerrarPanel(Path.Combine(Carpeta, "AcrilicoEscritorio.exe")) ? 0 : 1;

            using (var instancia = new Mutex(false, Windows.InstanciaPanel))
            {
                bool disponible;
                try { disponible = instancia.WaitOne(0); }
                catch (AbandonedMutexException) { disponible = true; }
                if (!disponible) return args.Length == 0 ? 0 : 2;
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    var archivo = new ArchivoConfiguracion(Windows.RutaConfiguracion);
                    var opciones = archivo.Cargar(true);
                    if (args.Length == 1 && args[0] == "--preparar") return Preparar(archivo, opciones);
                    if (args.Length == 1 && args[0] == "--migrar-accesos") return MigrarAccesos(archivo, opciones);
                    using (var panel = new PanelAcrilico(opciones, archivo)) Application.Run(panel);
                    return 0;
                }
                finally { instancia.ReleaseMutex(); }
            }
        }

        private static int MigrarAccesos(ArchivoConfiguracion archivo, Configuracion opciones)
        {
            var carpeta = new CarpetaAccesos(CarpetaAccesos.EnDocumentos, opciones, archivo);
            var mensajes = new List<string>();
            try
            {
                var rutas = ArchivoConfiguracion.Escritorio(false).Select(item => item.Ruta);
                int movidos = carpeta.Trasladar(rutas, mensajes);
                if (movidos > 0 && opciones.Columnas == 0)
                {
                    opciones.Columnas = 3;
                    opciones.TamIcono = Math.Max(96, opciones.TamIcono);
                    archivo.Guardar(opciones);
                }
                mensajes.Insert(0, movidos + " accesos trasladados a " + carpeta.Ruta);
            }
            catch (Exception ex) { mensajes.Add(ex.Message); }
            File.WriteAllLines(Path.Combine(Carpeta, "traslado.txt"), mensajes);
            return mensajes.Count == 1 && mensajes[0].Contains(" accesos trasladados a ") ? 0 : 1;
        }

        private static int Preparar(ArchivoConfiguracion archivo, Configuracion opciones)
        {
            var mensajes = new List<string>();
            int fallos = 0;
            Action<string, Action> paso = delegate(string nombre, Action accion)
            {
                try { accion(); mensajes.Add(nombre + " correcto."); }
                catch (Exception ex) { fallos++; mensajes.Add(nombre + " pendiente. " + ex.Message); }
            };
            paso("Preferencias", delegate { archivo.Guardar(opciones); });
            paso("Inicio de sesión", delegate { Windows.CambiarInicio(true); });
            paso("Fondo de escritorio", delegate { Windows.AplicarFondo(FondoOriginal); });
            File.WriteAllLines(Path.Combine(Carpeta, "preparacion.txt"), mensajes);
            return fallos == 0 ? 0 : 1;
        }
    }
}
