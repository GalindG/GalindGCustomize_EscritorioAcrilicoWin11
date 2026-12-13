using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace AcrilicoEscritorio
{
    public sealed class Acceso
    {
        public string Ruta { get; set; }
        public string Nombre { get; set; }

        public static Acceso DesdeRuta(string ruta)
        {
            string nombre = Path.GetFileName(ruta.TrimEnd(Path.DirectorySeparatorChar));
            if (nombre.Length == 0) nombre = ruta;
            string extension = Path.GetExtension(nombre);
            if (extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                extension.Equals(".url", StringComparison.OrdinalIgnoreCase))
                nombre = Path.GetFileNameWithoutExtension(nombre);
            return new Acceso { Ruta = ruta, Nombre = nombre };
        }
    }

    public sealed class Configuracion
    {
        public string Titulo { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Ancho { get; set; }
        public int Alto { get; set; }
        public int TamIcono { get; set; }
        public int TamTexto { get; set; }
        public int Columnas { get; set; }
        public int Separacion { get; set; }
        public int Opacidad { get; set; }
        public int? TinteVidrio { get; set; }
        public bool Etiquetas { get; set; }
        public bool Bloqueado { get; set; }
        public string Imagen { get; set; }
        public int[] Recorte { get; set; }
        public int Pagina { get; set; }
        public List<Acceso> Accesos { get; set; }
        public TrasladoAcceso TrasladoPendiente { get; set; }

        public Configuracion()
        {
            Titulo = "Accesos";
            TamIcono = 36;
            TamTexto = 14;
            Separacion = 10;
            Opacidad = 75;
            Etiquetas = true;
            Accesos = new List<Acceso>();
        }

        public static int Limitar(int valor, int min, int max)
        {
            return Math.Max(min, Math.Min(max, valor));
        }

        public void Validar()
        {
            Titulo = string.IsNullOrWhiteSpace(Titulo) ? "Accesos" : Titulo.Trim();
            if (Titulo.Length > 36) Titulo = Titulo.Substring(0, 36);
            TamIcono = Limitar(TamIcono, 22, 256);
            TamTexto = Limitar(TamTexto, 11, 22);
            Columnas = Limitar(Columnas, 0, 12);
            Separacion = Limitar(Separacion, 0, 28);
            Opacidad = Limitar(Opacidad, 22, 100);
            if (TinteVidrio < 0 || TinteVidrio > 0xffffff) TinteVidrio = null;
            Pagina = Math.Max(0, Pagina);
            if (Accesos == null) Accesos = new List<Acceso>();
            var rutas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Accesos = Accesos.Where(a => a != null && !string.IsNullOrWhiteSpace(a.Ruta) && rutas.Add(a.Ruta)).ToList();
            foreach (var acceso in Accesos)
                if (string.IsNullOrWhiteSpace(acceso.Nombre)) acceso.Nombre = Acceso.DesdeRuta(acceso.Ruta).Nombre;
        }

        public Rectangle AjustarPantalla()
        {
            Rectangle rect = new Rectangle(X, Y, Limitar(Ancho, 225, 1600), Limitar(Alto, 270, 1700));
            if (Ancho == 0 || Alto == 0)
            {
                var inicial = Screen.PrimaryScreen.WorkingArea;
                return new Rectangle(inicial.Left + (int)(inicial.Width * .026), inicial.Top + (int)(inicial.Height * .048),
                    Limitar((int)(inicial.Width * .278), 225, 760), Limitar((int)(inicial.Height * .895), 270, 1350));
            }
            var area = Screen.FromRectangle(rect).WorkingArea;
            rect.Width = Math.Min(area.Width, rect.Width);
            rect.Height = Math.Min(area.Height, rect.Height);
            rect.X = Limitar(rect.X, area.Left, area.Right - rect.Width);
            rect.Y = Limitar(rect.Y, area.Top, area.Bottom - rect.Height);
            return rect;
        }
    }

    internal sealed class ArchivoConfiguracion
    {
        private readonly string ruta;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();

        public ArchivoConfiguracion(string ruta) { this.ruta = ruta; }

        public Configuracion Cargar(bool importar)
        {
            foreach (string candidato in new[] { ruta, ruta + ".bak" })
            {
                if (!File.Exists(candidato)) continue;
                try
                {
                    var opciones = json.Deserialize<Configuracion>(File.ReadAllText(candidato));
                    opciones.Validar();
                    return opciones;
                }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                catch (IOException) { }
            }

            foreach (string legado in RutasAnteriores())
            {
                if (string.Equals(Path.GetFullPath(legado), Path.GetFullPath(ruta), StringComparison.OrdinalIgnoreCase)) continue;
                foreach (string candidato in new[] { legado, legado + ".bak" })
                {
                    if (!File.Exists(candidato)) continue;
                    try
                    {
                        var opciones = json.Deserialize<Configuracion>(File.ReadAllText(candidato));
                        opciones.Validar();
                        Adoptar(candidato);
                        return opciones;
                    }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                    catch (IOException) { }
                }
            }

            var nueva = new Configuracion();
            if (importar)
                nueva.Accesos.AddRange(Escritorio(false).Where(a =>
                    a.Ruta.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ||
                    a.Ruta.EndsWith(".url", StringComparison.OrdinalIgnoreCase)));
            return nueva;
        }

        private static IEnumerable<string> RutasAnteriores()
        {
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", Windows.NombrePrograma, "configuracion.json");
            yield return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "configuracion.json");
        }

        private void Adoptar(string origen)
        {
            try
            {
                string carpeta = Path.GetDirectoryName(ruta);
                if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
                File.Copy(origen, ruta, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Guardar(Configuracion opciones)
        {
            string carpeta = Path.GetDirectoryName(ruta);
            if (!string.IsNullOrEmpty(carpeta)) Directory.CreateDirectory(carpeta);
            string temporal = ruta + ".tmp";
            File.WriteAllText(temporal, json.Serialize(opciones));
            if (File.Exists(ruta)) File.Replace(temporal, ruta, ruta + ".bak");
            else File.Move(temporal, ruta);
        }

        public static List<Acceso> Escritorio(bool incluirPublico)
        {
            var carpetas = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
            if (incluirPublico) carpetas.Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory));
            var items = new List<Acceso>();
            foreach (var carpeta in carpetas.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!Directory.Exists(carpeta)) continue;
                try
                {
                    foreach (var ruta in Directory.GetFileSystemEntries(carpeta))
                    {
                        if ((File.GetAttributes(ruta) & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                            items.Add(Acceso.DesdeRuta(ruta));
                    }
                }
                catch (UnauthorizedAccessException) { }
                catch (IOException) { }
            }
            return items.OrderBy(a => a.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }

    internal struct Cuadricula
    {
        public readonly Rectangle Area;
        public readonly int Columnas;
        private readonly int filas;

        public int Capacidad { get { return Columnas * filas; } }

        public Cuadricula(Rectangle area, int anchoMinimo, int altoMinimo, int columnasFijas = 0)
        {
            Columnas = columnasFijas == 0 ? Math.Max(1, area.Width / anchoMinimo) : columnasFijas;
            filas = Math.Max(1, area.Height / altoMinimo);
            Area = area;
        }

        public int Paginas(int total) { return Math.Max(1, (int)Math.Ceiling(total / (double)Capacidad)); }

        public Rectangle Celda(int indice)
        {
            int x = indice % Columnas;
            int y = indice / Columnas;
            return Rectangle.FromLTRB(Area.Left + x * Area.Width / Columnas, Area.Top + y * Area.Height / filas,
                Area.Left + (x + 1) * Area.Width / Columnas, Area.Top + (y + 1) * Area.Height / filas);
        }

        public int CeldaEn(Point punto)
        {
            if (!Area.Contains(punto)) return -1;
            int x = ((punto.X - Area.X + 1) * Columnas - 1) / Area.Width;
            int y = ((punto.Y - Area.Y + 1) * filas - 1) / Area.Height;
            return y * Columnas + x;
        }
    }
}
