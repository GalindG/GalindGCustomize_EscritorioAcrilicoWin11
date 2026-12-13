using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace AcrilicoEscritorio
{
    internal sealed partial class PanelAcrilico
    {
        private readonly CarpetaAccesos carpetaAccesos;
        private readonly Timer sincronizacion = new Timer { Interval = 260 };
        private readonly HashSet<string> rutasModificadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<RenamedEventArgs> renombres = new List<RenamedEventArgs>();
        private FileSystemWatcher observador;
        private bool observadorInterrumpido;

        private void ConectarCarpeta()
        {
            Directory.CreateDirectory(carpetaAccesos.Ruta);
            if (observador != null) observador.Dispose();
            observador = new FileSystemWatcher(carpetaAccesos.Ruta)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
                SynchronizingObject = this
            };
            observador.Created += CarpetaModificada;
            observador.Deleted += CarpetaModificada;
            observador.Changed += CarpetaModificada;
            observador.Renamed += delegate(object sender, RenamedEventArgs evento)
            {
                if (CarpetaAccesos.EsAccesoDirecto(evento.OldFullPath) && CarpetaAccesos.EsAccesoDirecto(evento.FullPath))
                    renombres.Add(evento);
                CarpetaModificada(sender, evento);
            };
            observador.Error += delegate
            {
                observadorInterrumpido = true;
                ProgramarSincronizacion();
            };
            observador.EnableRaisingEvents = true;
            observadorInterrumpido = false;
        }

        private void CarpetaModificada(object sender, FileSystemEventArgs evento)
        {
            var renombre = evento as RenamedEventArgs;
            if (renombre != null && CarpetaAccesos.EsAccesoDirecto(renombre.OldFullPath)) rutasModificadas.Add(renombre.OldFullPath);
            if (CarpetaAccesos.EsAccesoDirecto(evento.FullPath)) rutasModificadas.Add(evento.FullPath);
            if (rutasModificadas.Count > 0) ProgramarSincronizacion();
        }

        private void ProgramarSincronizacion()
        {
            if (cerrado) return;
            sincronizacion.Stop();
            sincronizacion.Start();
        }

        private void ActualizarCarpeta()
        {
            if (gesto != Gesto.Ninguno) return;
            sincronizacion.Stop();
            if (observadorInterrumpido || observador == null) ConectarCarpeta();
            bool cambio = false;
            foreach (var renombre in renombres)
                cambio |= carpetaAccesos.ActualizarRuta(renombre.OldFullPath, renombre.FullPath);
            renombres.Clear();
            cambio |= carpetaAccesos.Sincronizar();
            bool iconosModificados = false;
            foreach (var ruta in rutasModificadas)
            {
                IconoPanel bitmap;
                if (!iconos.TryGetValue(ruta, out bitmap)) continue;
                bitmap.Dispose();
                iconos.Remove(ruta);
                iconosModificados = true;
            }
            rutasModificadas.Clear();
            if (cambio || iconosModificados) Renderizar();
            if (cambio) Guardar();
        }

        private void AbrirCarpetaAccesos()
        {
            Intentar(delegate
            {
                if (!Directory.Exists(carpetaAccesos.Ruta)) observadorInterrumpido = true;
                ActualizarCarpeta();
                AbrirAcceso(Acceso.DesdeRuta(carpetaAccesos.Ruta));
            });
        }
    }
}
