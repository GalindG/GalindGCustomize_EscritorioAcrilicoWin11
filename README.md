<p align="center">
  <img src="GGC.png" alt="Monograma GGC sobre acrílico oscuro con borde cobrizo" width="156">
</p>

<h1 align="center">GalindGCustomize</h1>

<p align="center"><strong>Un panel acrílico para organizar tus accesos en el escritorio de Windows</strong></p>

Agrupa aplicaciones, carpetas y enlaces en una cuadrícula que puedes mover y personalizar. El panel se mantiene detrás de las ventanas, queda visible al usar **Mostrar escritorio** y recuerda su posición, tamaño y orden de accesos.

![Panel de GalindGCustomize con nueve accesos de ejemplo en una cuadrícula de tres columnas](docs/capturas/panel.png)

*Panel real con accesos de ejemplo sobre un fondo de demostración.*

## Uso

| Acción | Cómo hacerlo |
| --- | --- |
| Añadir accesos | Pulsa **+ → Abrir carpeta de accesos** y coloca tus archivos `.lnk` o `.url` en **Documentos\Accesos del acrílico**. El panel detecta los cambios automáticamente. También puedes arrastrar archivos o carpetas directamente al panel. |
| Abrir y ordenar | Haz doble clic para abrir un acceso. Arrástralo a otra celda para cambiar su lugar. Si hay varias páginas, usa las flechas inferiores. |
| Mover o cambiar el tamaño | Arrastra el encabezado para mover el panel con todos sus accesos. Arrastra la esquina inferior derecha para cambiar su tamaño. |
| Personalizar | Abre **⋯ → Personalizar** para cambiar el título, los iconos, los nombres, la separación y la opacidad. Puedes elegir una imagen para el vidrio y seleccionar qué parte se verá. |
| Cambiar el color | En **⋯ → Color del vidrio** elige **Azul**, **Blanco**, **Negro** o **Elegir color…**. **Original** recupera los colores de la imagen seleccionada. El acrílico naranja incluido se usa como imagen inicial. |
| Elegir la cuadrícula | En **Personalizar → Columnas**, elige de **1 a 12** o usa **0** para que se calculen según el ancho del panel. El tamaño de icono admite de **22 a 256 px**, según el espacio de cada celda. |
| Fijar el panel o abrirlo al iniciar sesión | Usa **⋯ → Fijar panel** o **⋯ → Abrir al iniciar sesión**. También puedes abrir el menú desde el icono **GGC** junto al reloj. |

<img src="docs/capturas/personalizar.png" alt="Cuadro de personalización con controles de tamaño, opacidad y columnas" width="510">

![El mismo panel acrílico en naranja, azul, blanco y negro](docs/capturas/colores.png)

*Los cuatro colores usan la misma opacidad.*

## Instalación

Descarga el [instalador de GalindGCustomize](https://github.com/GalindG/GalindGCustomize_EscritorioAcrilicoWin11/releases/latest/download/Instalar-GalindGCustomize.exe), ejecútalo y elige las opciones que quieras aplicar. El instalador coloca el programa en `%LOCALAPPDATA%\Programs\GalindGCustomize`, crea la carpeta de accesos en Documentos y agrega una entrada al menú Inicio.

- **Trasladar accesos.** Mueve los accesos directos visibles del escritorio personal a la carpeta del panel.
- **Integrar la Papelera.** Agrega un acceso a la Papelera real de Windows y usa el icono configurado en el equipo al instalar. Puedes ocultar su icono exterior desde el instalador.
- **Preparar el escritorio.** Puedes abrir el panel automáticamente al iniciar sesión. Si compilaste el instalador con un fondo, también puedes elegir aplicarlo.

## Cómo está hecho

El panel y el instalador están escritos en **C#** para **.NET Framework**. Usan **Windows Forms** para los cuadros de diálogo y **PowerShell** para compilar los ejecutables.

| Componente | Implementación |
| --- | --- |
| Renderizado | **GDI+** (`System.Drawing`) dibuja el marco, el reflejo, la cuadrícula y los nombres en una superficie de 32 bits con alfa premultiplicado. `UpdateLayeredWindow` compone el panel transparente sobre el escritorio. El tinte cambia los canales RGB y conserva el alfa y la opacidad configurada. |
| Integración con el escritorio | **Win32 mediante P/Invoke** controla el orden de ventanas y observa los cambios de ventana activa con `SetWinEventHook`. Una referencia al fondo del orden de ventanas permite detectar cuándo Windows eleva el escritorio. El manifiesto declara el escalado **Per-Monitor V2**. |
| Iconos | El panel consulta al **Shell de Windows** para resolver los iconos. Si un acceso apunta a un `.ico`, lee directamente su imagen de mayor resolución, admite PNG y DIB dentro del archivo, y ajusta la imagen una vez al tamaño de la celda. Conserva el resultado en memoria para redibujarlo. |
| Sincronización y preferencias | `FileSystemWatcher` agrupa los cambios de la carpeta de accesos. La app guarda el orden, la geometría y el aspecto en `%LOCALAPPDATA%\GalindGCustomize\configuracion.json`. La escritura sustituye el archivo de forma atómica y conserva un respaldo. |
| Instalador | Un ejecutable WinForms contiene el panel y el acrílico naranja como recursos. Usa `WScript.Shell` para crear accesos directos y consulta la configuración de Windows para elegir el icono de la Papelera. |

## Compilar desde el código fuente

Abre **Windows PowerShell** en la raíz del proyecto, en Windows de 64 bits con .NET Framework. Los scripts llaman al compilador `csc.exe` del Framework y generan los ejecutables en la raíz del proyecto.

```powershell
.\fuentes\Compilar.ps1
```

Esto genera `GalindGCustomize.exe`. La distribución portátil usa [CuadroAcrilico.png](CuadroAcrilico.png) junto al ejecutable. Puedes elegir otra imagen desde **⋯ → Personalizar**. Para empaquetar el instalador con el acrílico incluido, ejecuta el segundo script después de compilar el panel.

```powershell
.\fuentes\CompilarInstalador.ps1
```

El instalador se genera como `Instalar GalindGCustomize.exe`. Para incluir un fondo propio en el instalador, usa `-Fondo 'C:\ruta\fondo.jpg'` en el segundo comando. El [`.gitignore`](.gitignore) excluye las preferencias locales, sus respaldos y los ejecutables compilados.

## Autor

Creado por **Guillermo Galindo López**, estudiante de **Ingeniería en Sistemas en el Tecnológico de La Laguna**.

## Licencia

[MIT](LICENSE)
