using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AcrilicoEscritorio
{
    public sealed class TrasladoAcceso
    {
        public string Origen { get; set; }
        public string Destino { get; set; }
    }

    internal sealed class CarpetaAccesos
    {
        public static string EnDocumentos
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Accesos del acrílico"); }
        }

        public readonly string Ruta;
        private readonly Configuracion opciones;
        private readonly ArchivoConfiguracion archivo;

        public CarpetaAccesos(string ruta, Configuracion opciones, ArchivoConfiguracion archivo)
        {
            Ruta = ruta;
            this.opciones = opciones;
            this.archivo = archivo;
        }

        public static bool EsAccesoDirecto(string ruta)
        {
            string extension = Path.GetExtension(ruta);
            return string.Equals(extension, ".lnk", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(extension, ".url", StringComparison.OrdinalIgnoreCase);
        }

        public bool Contiene(string ruta)
        {
            return EsAccesoDirecto(ruta) && string.Equals(Path.GetDirectoryName(ruta), Ruta, StringComparison.OrdinalIgnoreCase);
        }

        public bool Sincronizar()
        {
            var rutas = Directory.EnumerateFiles(Ruta).Where(EsAccesoDirecto)
                .OrderBy(ruta => Path.GetFileName(ruta), StringComparer.CurrentCultureIgnoreCase).ToArray();
            var presentes = new HashSet<string>(rutas, StringComparer.OrdinalIgnoreCase);
            bool cambio = opciones.Accesos.RemoveAll(item => Contiene(item.Ruta) && !presentes.Contains(item.Ruta)) > 0;
            var existentes = new HashSet<string>(opciones.Accesos.Select(item => item.Ruta), StringComparer.OrdinalIgnoreCase);
            foreach (string ruta in rutas)
            {
                if (!existentes.Add(ruta)) continue;
                opciones.Accesos.Add(Acceso.DesdeRuta(ruta));
                cambio = true;
            }
            return cambio;
        }

        public bool ActualizarRuta(string anterior, string nueva)
        {
            var item = opciones.Accesos.Find(a => string.Equals(a.Ruta, anterior, StringComparison.OrdinalIgnoreCase));
            if (item == null) return false;
            var repetido = opciones.Accesos.Find(a => a != item && string.Equals(a.Ruta, nueva, StringComparison.OrdinalIgnoreCase));
            if (repetido != null) opciones.Accesos.Remove(repetido);
            if (item.Nombre == Acceso.DesdeRuta(anterior).Nombre) item.Nombre = Acceso.DesdeRuta(nueva).Nombre;
            item.Ruta = nueva;
            return true;
        }

        public void RecuperarTraslado()
        {
            var traslado = opciones.TrasladoPendiente;
            if (traslado == null) return;
            if (!File.Exists(traslado.Origen) && File.Exists(traslado.Destino))
                ActualizarRuta(traslado.Origen, traslado.Destino);
            opciones.TrasladoPendiente = null;
            archivo.Guardar(opciones);
        }

        public int Trasladar(IEnumerable<string> rutas, List<string> errores)
        {
            Directory.CreateDirectory(Ruta);
            RecuperarTraslado();
            int cantidad = 0;
            foreach (string origen in rutas)
            {
                if (!EsAccesoDirecto(origen) || !File.Exists(origen) || Contiene(origen)) continue;
                string destino = DestinoLibre(origen);
                opciones.TrasladoPendiente = new TrasladoAcceso { Origen = origen, Destino = destino };
                archivo.Guardar(opciones);
                try
                {
                    File.Move(origen, destino);
                    ActualizarRuta(origen, destino);
                    cantidad++;
                }
                catch (IOException ex) { errores.Add(Path.GetFileName(origen) + " · " + ex.Message); }
                catch (UnauthorizedAccessException ex) { errores.Add(Path.GetFileName(origen) + " · " + ex.Message); }
                opciones.TrasladoPendiente = null;
                archivo.Guardar(opciones);
            }
            if (Sincronizar()) archivo.Guardar(opciones);
            return cantidad;
        }

        private string DestinoLibre(string origen)
        {
            string nombre = Path.GetFileNameWithoutExtension(origen);
            string extension = Path.GetExtension(origen);
            string ruta = Path.Combine(Ruta, Path.GetFileName(origen));
            for (int numero = 2; File.Exists(ruta) || Directory.Exists(ruta); numero++)
                ruta = Path.Combine(Ruta, nombre + " (" + numero + ")" + extension);
            return ruta;
        }
    }
}
