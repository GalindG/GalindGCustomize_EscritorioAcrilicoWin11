using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AcrilicoEscritorio
{
    internal static class Papelera
    {
        private const string Id = "{645FF040-5081-101B-9F08-00AA002F954E}";
        private const string Explorer = @"Software\Microsoft\Windows\CurrentVersion\Explorer\";
        private const string Destino = "shell:RecycleBinFolder";

        [StructLayout(LayoutKind.Sequential, Pack = 8)]
        private struct DatosPapelera
        {
            public uint Tam;
            public long Bytes;
            public long Elementos;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHQueryRecycleBin(string raiz, ref DatosPapelera datos);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void SHChangeNotify(uint evento, uint flags, string ruta, IntPtr reservado);

        public static void Agregar(string carpeta, bool ocultarIcono)
        {
            Directory.CreateDirectory(carpeta);
            string explorador = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            string ruta = RutaAcceso(carpeta, explorador);
            Windows.CrearAccesoDirecto(ruta, explorador, "Abrir la Papelera de reciclaje de Windows", Destino, IconoActual());
            if (ocultarIcono)
            {
                using (var clave = Registry.CurrentUser.CreateSubKey(Explorer + @"HideDesktopIcons\NewStartPanel"))
                    clave.SetValue(Id, 1, RegistryValueKind.DWord);
                SHChangeNotify(0x1000, 0x1005, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), IntPtr.Zero);
            }
        }

        private static string RutaAcceso(string carpeta, string explorador)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            try
            {
                for (int numero = 1; ; numero++)
                {
                    string nombre = numero == 1 ? "Papelera.lnk" : "Papelera de reciclaje (" + numero + ").lnk";
                    string ruta = Path.Combine(carpeta, nombre);
                    if (Directory.Exists(ruta)) continue;
                    if (!File.Exists(ruta)) return ruta;
                    dynamic acceso = shell.CreateShortcut(ruta);
                    try
                    {
                        if (string.Equals((string)acceso.TargetPath, explorador, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals((string)acceso.Arguments, Destino, StringComparison.OrdinalIgnoreCase)) return ruta;
                    }
                    finally { Marshal.FinalReleaseComObject(acceso); }
                }
            }
            finally { Marshal.FinalReleaseComObject(shell); }
        }

        private static string IconoActual()
        {
            var datos = new DatosPapelera { Tam = (uint)Marshal.SizeOf(typeof(DatosPapelera)) };
            bool consultarEstado = SHQueryRecycleBin(null, ref datos) == 0;
            string estado = consultarEstado ? (datos.Elementos == 0 ? "empty" : "full") : string.Empty;
            string ruta = @"CLSID\" + Id + @"\DefaultIcon";
            return LeerIcono(Registry.CurrentUser, Explorer + ruta, estado)
                ?? LeerIcono(Registry.CurrentUser, @"Software\Classes\" + ruta, estado)
                ?? LeerIcono(Registry.ClassesRoot, ruta, estado)
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "imageres.dll") + ",-55";
        }

        private static string LeerIcono(RegistryKey raiz, string ruta, string estado)
        {
            using (var clave = raiz.OpenSubKey(ruta))
            {
                if (clave == null) return null;
                return Ubicacion(clave.GetValue(estado) as string) ?? Ubicacion(clave.GetValue(string.Empty) as string);
            }
        }

        private static string Ubicacion(string valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return null;
            string expandido = Environment.ExpandEnvironmentVariables(valor);
            int coma = expandido.LastIndexOf(',');
            int indice = 0;
            string archivo = expandido;
            if (coma >= 0 && int.TryParse(expandido.Substring(coma + 1), out indice)) archivo = expandido.Substring(0, coma);
            archivo = archivo.Trim(' ', '"', '@');
            if (!Path.IsPathRooted(archivo)) archivo = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), archivo);
            return File.Exists(archivo) ? archivo + "," + indice : null;
        }
    }
}
