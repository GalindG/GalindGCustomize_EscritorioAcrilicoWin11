using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AcrilicoEscritorio
{
    internal static class Windows
    {
        public const string NombrePrograma = "GalindGCustomize";
        public const string InstanciaPanel = @"Local\GalindGCustomize.Panel";
        public const int WmActivacionRaton = 0x0021;
        public const int WmPosicionCambiando = 0x0046;
        public const int WmCambioDpi = 0x02e0;
        public const uint NoActivar = 0x0010;
        private const uint NoCambiarOrden = 0x0004;
        private static readonly IntPtr FondoDelOrden = new IntPtr(1);
        private static readonly IntPtr SobreElEscritorio = new IntPtr(-1);
        private static IntPtr shellConocido, anfitrionIconos;

        [StructLayout(LayoutKind.Sequential)]
        private struct PosicionVentana
        {
            public IntPtr Ventana, DespuesDe;
            public int Izquierda, Arriba, Ancho, Alto;
            public uint Flags;
        }

        [DllImport("user32.dll")] private static extern bool EnumWindows(Enumerar callback, IntPtr datos);
        private delegate bool Enumerar(IntPtr ventana, IntPtr datos);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr ventana, out uint proceso);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr ventana, StringBuilder texto, int capacidad);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr ventana, StringBuilder clase, int capacidad);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr padre, IntPtr despues, string clase, string titulo);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr ventana, uint relacion);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr ventana, int indice);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr ventana);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr ventana);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr ventana, uint mensaje, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr ventana, IntPtr despues, int x, int y, int ancho, int alto, uint flags);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr ventana);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr ventana, int modo);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr ventana);
        [DllImport("user32.dll")] public static extern uint GetDpiForSystem();

        public delegate void EventoVentana(IntPtr hook, uint evento, IntPtr ventana, int objeto, int hijo, uint hilo, uint hora);
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint primero, uint ultimo, IntPtr modulo,
            EventoVentana callback, uint proceso, uint hilo, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);

        public static bool CerrarPanel(string ejecutable)
        {
            int procesoActual;
            using (var actual = Process.GetCurrentProcess()) procesoActual = actual.Id;
            foreach (var proceso in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(ejecutable)))
            {
                using (proceso)
                {
                    if (proceso.Id == procesoActual || !string.Equals(proceso.MainModule.FileName, ejecutable, StringComparison.OrdinalIgnoreCase)) continue;
                    bool enviado = false;
                    EnumWindows(delegate(IntPtr ventana, IntPtr datos)
                    {
                        uint id;
                        GetWindowThreadProcessId(ventana, out id);
                        if (id != proceso.Id) return true;
                        var titulo = new StringBuilder(64);
                        GetWindowText(ventana, titulo, titulo.Capacity);
                        if (titulo.ToString() != NombrePrograma && titulo.ToString() != "Acrílico Escritorio") return true;
                        enviado = PostMessage(ventana, 0x0010, IntPtr.Zero, IntPtr.Zero);
                        return false;
                    }, IntPtr.Zero);
                    if (!enviado || !proceso.WaitForExit(8000)) return false;
                }
            }
            return true;
        }

        public static void PreservarOrden(IntPtr datos, bool colocandoEnEscritorio)
        {
            var posicion = (PosicionVentana)Marshal.PtrToStructure(datos, typeof(PosicionVentana));
            posicion.Flags |= NoActivar;
            if (!colocandoEnEscritorio) posicion.Flags |= NoCambiarOrden;
            Marshal.StructureToPtr(posicion, datos, false);
        }

        public static bool EscritorioAlFrente(IntPtr panel, IntPtr referencia, string tituloReferencia, bool menuActivo)
        {
            IntPtr escritorio = AnfitrionIconos();
            if (escritorio == IntPtr.Zero || !IsWindowVisible(escritorio) ||
                FindWindowEx(IntPtr.Zero, escritorio, null, tituloReferencia) != referencia) return false;

            IntPtr activa = GetForegroundWindow();
            if (activa == IntPtr.Zero || activa == escritorio || activa == shellConocido || activa == panel ||
                !IsWindowVisible(activa) || IsIconic(activa)) return true;

            uint procesoActivo, procesoShell, procesoPanel;
            GetWindowThreadProcessId(activa, out procesoActivo);
            GetWindowThreadProcessId(shellConocido, out procesoShell);
            GetWindowThreadProcessId(panel, out procesoPanel);
            if (menuActivo && procesoActivo == procesoPanel) return true;
            if (procesoActivo != procesoShell) return false;
            var clase = new StringBuilder(64);
            GetClassName(activa, clase, clase.Capacity);
            return clase.ToString() == "Shell_TrayWnd" || clase.ToString() == "Shell_SecondaryTrayWnd";
        }

        private static IntPtr AnfitrionIconos()
        {
            IntPtr shell = GetShellWindow();
            if (shell == shellConocido && anfitrionIconos != IntPtr.Zero && IsWindow(anfitrionIconos) &&
                FindWindowEx(anfitrionIconos, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero) return anfitrionIconos;
            shellConocido = shell;
            anfitrionIconos = IntPtr.Zero;
            if (shell == IntPtr.Zero) return IntPtr.Zero;
            if (FindWindowEx(shell, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                return anfitrionIconos = shell;

            uint pidShell;
            GetWindowThreadProcessId(shell, out pidShell);
            IntPtr ventana = IntPtr.Zero;
            while ((ventana = FindWindowEx(IntPtr.Zero, ventana, "WorkerW", null)) != IntPtr.Zero)
            {
                uint pid;
                GetWindowThreadProcessId(ventana, out pid);
                if (pid == pidShell && FindWindowEx(ventana, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                    return anfitrionIconos = ventana;
            }
            return shell;
        }

        public static bool PonerSobreEscritorio(IntPtr panel, bool escritorioAlFrente = false)
        {
            const uint soloOrden = NoActivar | 0x0001 | 0x0002;
            if (escritorioAlFrente)
            {
                // Respeta las demás ventanas que Windows ya mantiene encima del escritorio.
                IntPtr ventana = AnfitrionIconos();
                while (ventana != IntPtr.Zero && (ventana = GetWindow(ventana, 3)) != IntPtr.Zero)
                {
                    if ((GetWindowLong(ventana, -20) & 8) == 0) continue;
                    if (ventana == panel || SetWindowPos(panel, ventana, 0, 0, 0, 0, soloOrden)) return true;
                }
            }
            return SetWindowPos(panel, escritorioAlFrente ? SobreElEscritorio : FondoDelOrden, 0, 0, 0, 0,
                soloOrden);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct InfoShell
        {
            public IntPtr Icono;
            public int Indice;
            public uint Atributos;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Nombre;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Tipo;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string ruta, uint atributos, out InfoShell info, uint tam, uint flags);
        [DllImport("shell32.dll")] private static extern int SHGetImageList(int tamano, ref Guid interfaz, out IntPtr lista);
        [DllImport("comctl32.dll")] private static extern IntPtr ImageList_GetIcon(IntPtr lista, int indice, uint flags);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icono);
        [DllImport("user32.dll")] private static extern IntPtr CreateIconFromResourceEx(byte[] datos, uint longitud,
            bool esIcono, uint version, int ancho, int alto, uint flags);

        public static Bitmap IconoArchivo(string ruta)
        {
            InfoShell info;
            uint tam = (uint)Marshal.SizeOf(typeof(InfoShell));
            const uint ubicacionIcono = 0x1000;
            string origen = ruta;
            if (!ruta.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) &&
                SHGetFileInfo(ruta, 0, out info, tam, ubicacionIcono) != IntPtr.Zero && !string.IsNullOrEmpty(info.Nombre))
                origen = Environment.ExpandEnvironmentVariables(info.Nombre.Trim(' ', '"'));
            if (origen.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                var original = LeerArchivoIco(origen);
                if (original != null) return original;
            }

            const uint indiceSistema = 0x4000;
            if (SHGetFileInfo(ruta, 0, out info, tam, indiceSistema) != IntPtr.Zero)
            {
                var grande = IconoDeLista(4, info.Indice); // SHIL_JUMBO, hasta 256 × 256.
                if (grande != null)
                {
                    if (TieneImagenGrande(grande)) return grande;
                    grande.Dispose();
                }
                var mediano = IconoDeLista(2, info.Indice); // SHIL_EXTRALARGE.
                if (mediano != null) return mediano;
            }

            const uint obtenerIcono = 0x100;
            if (SHGetFileInfo(ruta, 0, out info, tam, obtenerIcono) == IntPtr.Zero || info.Icono == IntPtr.Zero)
                return SystemIcons.Application.ToBitmap();
            return ConvertirIcono(info.Icono);
        }

        private static Bitmap LeerArchivoIco(string ruta)
        {
            try
            {
                using (var archivo = File.Open(ruta, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var lector = new BinaryReader(archivo))
                {
                    if (archivo.Length < 22 || lector.ReadUInt16() != 0 || lector.ReadUInt16() != 1) return null;
                    int total = lector.ReadUInt16();
                    int finDirectorio = 6 + total * 16;
                    if (finDirectorio > archivo.Length) return null;

                    int mejor = -1, ancho = 0, alto = 0;
                    uint inicio = 0, longitud = 0;
                    for (int i = 0; i < total; i++)
                    {
                        int w = lector.ReadByte();
                        int h = lector.ReadByte();
                        if (w == 0) w = 256;
                        if (h == 0) h = 256;
                        lector.ReadUInt32(); // Paleta, reservado y planos.
                        int bits = lector.ReadUInt16();
                        uint cantidad = lector.ReadUInt32();
                        uint posicion = lector.ReadUInt32();
                        if (cantidad < 8 || cantidad > 4 * 1024 * 1024 || posicion < finDirectorio || (long)posicion + cantidad > archivo.Length)
                            continue;
                        int calidad = w * h * 64 + Math.Min(63, bits);
                        if (calidad <= mejor) continue;
                        mejor = calidad;
                        ancho = w;
                        alto = h;
                        inicio = posicion;
                        longitud = cantidad;
                    }
                    if (mejor < 0) return null;
                    archivo.Position = inicio;
                    byte[] datos = lector.ReadBytes((int)longitud);
                    if (datos.Length != longitud) return null;
                    if (BitConverter.ToUInt64(datos, 0) == 0x0a1a0a0d474e5089UL)
                    {
                        using (var flujo = new MemoryStream(datos, false))
                        using (var imagen = Image.FromStream(flujo, false, true))
                        {
                            if (imagen.Width != ancho || imagen.Height != alto) return null;
                            return ((Bitmap)imagen).Clone(new Rectangle(0, 0, ancho, alto), PixelFormat.Format32bppArgb);
                        }
                    }

                    IntPtr icono = CreateIconFromResourceEx(datos, longitud, true, 0x00030000, ancho, alto, 0);
                    return icono == IntPtr.Zero ? null : ConvertirIcono(icono);
                }
            }
            catch (ArgumentException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ExternalException) { return null; }
        }

        private static Bitmap IconoDeLista(int tamano, int indice)
        {
            var iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"); // IImageList.
            IntPtr lista;
            if (SHGetImageList(tamano, ref iid, out lista) != 0 || lista == IntPtr.Zero) return null;
            try
            {
                IntPtr icono = ImageList_GetIcon(lista, indice, 0);
                return icono == IntPtr.Zero ? null : ConvertirIcono(icono);
            }
            finally { Marshal.Release(lista); }
        }

        private static Bitmap ConvertirIcono(IntPtr icono)
        {
            try { return Icon.FromHandle(icono).ToBitmap(); }
            finally { DestroyIcon(icono); }
        }

        private static bool TieneImagenGrande(Bitmap bitmap)
        {
            // La lista jumbo puede contener un icono pequeño rodeado de espacio transparente.
            var datos = bitmap.LockBits(new Rectangle(Point.Empty, bitmap.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int izq = bitmap.Width, der = 0, arriba = bitmap.Height, abajo = 0;
                var fila = new byte[bitmap.Width * 4];
                for (int y = 0; y < bitmap.Height; y += 4)
                {
                    Marshal.Copy(IntPtr.Add(datos.Scan0, y * datos.Stride), fila, 0, fila.Length);
                    for (int x = 0; x < bitmap.Width; x += 4)
                    {
                        if (fila[4 * x + 3] < 32) continue;
                        izq = Math.Min(izq, x);
                        der = Math.Max(der, x);
                        arriba = Math.Min(arriba, y);
                        abajo = Math.Max(abajo, y);
                    }
                }
                return Math.Max(der - izq, abajo - arriba) >= 96;
            }
            finally { bitmap.UnlockBits(datos); }
        }


        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SystemParametersInfo(uint accion, uint parametro, string dato, uint flags);

        public static void AplicarFondo(string ruta)
        {
            if (!File.Exists(ruta)) throw new FileNotFoundException("No se encontró la imagen del fondo.", ruta);
            using (var clave = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
            {
                if (clave != null)
                {
                    clave.SetValue("WallpaperStyle", "10");
                    clave.SetValue("TileWallpaper", "0");
                }
            }
            if (!SystemParametersInfo(0x0014, 0, ruta, 3)) throw new Win32Exception();
        }

        public static string CarpetaDatos
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), NombrePrograma); }
        }

        public static string RutaConfiguracion
        {
            get { return Path.Combine(CarpetaDatos, "configuracion.json"); }
        }

        private static string VinculoInicio
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), NombrePrograma + ".lnk"); }
        }

        public static bool IniciaConWindows { get { return ExisteTareaInicio() || File.Exists(VinculoInicio); } }

        public static void CambiarInicio(bool activar, string ejecutable = null)
        {
            if (!activar)
            {
                EliminarTareaInicio();
                if (File.Exists(VinculoInicio)) File.Delete(VinculoInicio);
                return;
            }

            string destino = ejecutable ?? Application.ExecutablePath;
            bool tareaCreada = false;
            try { CrearTareaInicio(destino); tareaCreada = true; }
            catch { tareaCreada = false; }

            if (tareaCreada)
            {
                if (File.Exists(VinculoInicio)) File.Delete(VinculoInicio);
            }
            else
            {
                CrearAccesoDirecto(VinculoInicio, destino, "Panel acrílico para el escritorio");
                HabilitarInicioAprobado();
            }
        }

        private static object ConectarTareas()
        {
            dynamic servicio = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            servicio.Connect();
            return servicio;
        }

        private static bool ExisteTareaInicio()
        {
            try
            {
                dynamic servicio = ConectarTareas();
                try { dynamic tarea = servicio.GetFolder("\\").GetTask(NombrePrograma); return tarea != null; }
                catch { return false; }
            }
            catch { return false; }
        }

        private static void CrearTareaInicio(string ejecutable)
        {
            const int DisparadorInicioSesion = 9;
            const int AccionEjecutar = 0;
            const int CredencialInteractiva = 3;
            const int NivelUsuario = 0;
            const int InstanciasIgnorar = 2;
            const int CrearOActualizar = 6;
            string usuario = System.Security.Principal.WindowsIdentity.GetCurrent().Name;

            dynamic servicio = ConectarTareas();
            dynamic carpeta = servicio.GetFolder("\\");
            dynamic tarea = servicio.NewTask(0);
            tarea.RegistrationInfo.Description = "Abre el panel acrílico al iniciar sesión.";
            dynamic disparador = tarea.Triggers.Create(DisparadorInicioSesion);
            disparador.UserId = usuario;
            disparador.Delay = "PT8S";
            dynamic accion = tarea.Actions.Create(AccionEjecutar);
            accion.Path = ejecutable;
            accion.WorkingDirectory = Path.GetDirectoryName(ejecutable);
            tarea.Principal.UserId = usuario;
            tarea.Principal.LogonType = CredencialInteractiva;
            tarea.Principal.RunLevel = NivelUsuario;
            tarea.Settings.StartWhenAvailable = true;
            tarea.Settings.DisallowStartIfOnBatteries = false;
            tarea.Settings.StopIfGoingOnBatteries = false;
            tarea.Settings.ExecutionTimeLimit = "PT0S";
            tarea.Settings.MultipleInstances = InstanciasIgnorar;
            carpeta.RegisterTaskDefinition(NombrePrograma, tarea, CrearOActualizar, usuario, null, CredencialInteractiva, null);
        }

        private static void EliminarTareaInicio()
        {
            try
            {
                dynamic servicio = ConectarTareas();
                dynamic carpeta = servicio.GetFolder("\\");
                try { carpeta.DeleteTask(NombrePrograma, 0); }
                catch { }
            }
            catch { }
        }

        private static void HabilitarInicioAprobado()
        {
            using (var clave = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder", true))
            {
                if (clave != null) clave.DeleteValue(NombrePrograma + ".lnk", false);
            }
        }

        public static void CrearAccesoDirecto(string ruta, string destino, string descripcion,
            string argumentos = null, string icono = null)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic enlace = null;
            try
            {
                enlace = shell.CreateShortcut(ruta);
                enlace.TargetPath = destino;
                enlace.WorkingDirectory = Path.GetDirectoryName(destino);
                enlace.Description = descripcion;
                if (argumentos != null) enlace.Arguments = argumentos;
                if (icono != null) enlace.IconLocation = icono;
                enlace.Save();
                if (!File.Exists(ruta)) throw new IOException("Windows no guardó el acceso directo.");
            }
            finally
            {
                if (enlace != null) Marshal.FinalReleaseComObject(enlace);
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }

    internal sealed class Lienzo : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Cabecera
        {
            public uint Tam;
            public int Ancho, Alto;
            public ushort Planos, Bits;
            public uint Compresion, TamImagen;
            public int ResolucionX, ResolucionY;
            public uint Colores, Importantes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Mezcla { public byte Operacion, Flags, Alfa, Formato; }

        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr referencia);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref Cabecera info, uint uso, out IntPtr pixeles, IntPtr seccion, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr objeto);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr objeto);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr ventana, IntPtr pantalla, IntPtr destino,
            ref Size tam, IntPtr origen, ref Point puntoOrigen, uint clave, ref Mezcla mezcla, uint flags);

        private IntPtr dc, dib, anterior;
        public Bitmap Bitmap { get; private set; }

        public Lienzo(Size tam)
        {
            dc = CreateCompatibleDC(IntPtr.Zero);
            var info = new Cabecera { Tam = (uint)Marshal.SizeOf(typeof(Cabecera)), Ancho = tam.Width, Alto = -tam.Height, Planos = 1, Bits = 32 };
            IntPtr pixeles;
            dib = CreateDIBSection(dc, ref info, 0, out pixeles, IntPtr.Zero, 0);
            if (dc == IntPtr.Zero || dib == IntPtr.Zero || pixeles == IntPtr.Zero)
            {
                Dispose();
                throw new InvalidOperationException("Windows no pudo crear la superficie del panel.");
            }
            anterior = SelectObject(dc, dib);
            Bitmap = new Bitmap(tam.Width, tam.Height, tam.Width * 4, PixelFormat.Format32bppPArgb, pixeles);
        }

        public bool Presentar(IntPtr ventana)
        {
            var tam = Bitmap.Size;
            var origen = Point.Empty;
            var mezcla = new Mezcla { Alfa = 255, Formato = 1 };
            return UpdateLayeredWindow(ventana, IntPtr.Zero, IntPtr.Zero, ref tam, dc, ref origen, 0, ref mezcla, 2);
        }

        public void Dispose()
        {
            if (Bitmap != null) { Bitmap.Dispose(); Bitmap = null; }
            if (anterior != IntPtr.Zero) { SelectObject(dc, anterior); anterior = IntPtr.Zero; }
            if (dib != IntPtr.Zero) { DeleteObject(dib); dib = IntPtr.Zero; }
            if (dc != IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; }
        }
    }
}
