# CamaraWidget para Windows — local RTSP/ONVIF desktop monitor

Widget nativo para ver cámaras de seguridad desde el escritorio. Cada cámara aparece en su propia ventana independiente y completamente limpia: solamente se ve el video, sin título, botones, textos, márgenes ni borde dibujado. Toda la operación se hace desde el icono de **CamaraWidget** junto al reloj. Incluye relación de aspecto automática, arrastre desde el propio video, bloqueo de posición, silencio individual, detección local de movimiento por zona, resplandor configurable, historial opcional con capturas, control PTZ ONVIF y grabación simultánea de un minuto.

## Ejecutar y compilar

Requiere Windows 10/11 y .NET 8 SDK para compilar:

```powershell
dotnet restore
dotnet build -c Release
dotnet run --project src/CamaraWidget/CamaraWidget.csproj
```

Para crear una carpeta portable de 64 bits:

```powershell
dotnet publish src/CamaraWidget/CamaraWidget.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false
```

## Agregar una cámara

1. Abrí el menú del icono junto al reloj.
2. Elegí **Agregar cámara…**.
3. Escribí un nombre y la URL entregada por tu cámara o NVR (`rtsp://`, `rtsps://`, `http://` o `https://`).
4. Si corresponde, agregá usuario y contraseña. La contraseña se cifra para el usuario actual de Windows mediante DPAPI; no queda guardada como texto legible.

El motor VLC integrado admite RTSP y muchos flujos HTTP, HLS y MJPEG. La compatibilidad exacta depende del formato que entregue el equipo.

Cada video se puede arrastrar desde cualquier punto y redimensionar desde sus bordes invisibles. La ventana conserva automáticamente la proporción real del flujo para evitar franjas negras. Un doble clic alterna pantalla completa. Su posición, tamaño, silencio y estado visible se guardan por separado. Al activar **Fijar al escritorio** o **Bloquear posición**, la ventana queda inmóvil.

## Movimiento, resplandor e historial

En **Cámaras → nombre → Detección y resplandor** se puede activar la detección, ajustar sensibilidad, color, duración y espera entre eventos, seleccionar una zona sobre una captura real y probar el efecto. El análisis es local, utiliza cuadros reducidos y no incluye inteligencia artificial. La detección puede pausarse durante 10 minutos o 1 hora, desactivarse o reactivarse desde la bandeja.

**Guardar historial y capturas** controla si cada evento conserva una imagen. Los eventos se guardan en `C:\Grabaciones Camaras\Historial` y pueden consultarse desde **Ver historial…**. Cuando está desactivado, el resplandor puede seguir funcionando pero no se guarda ninguna captura. **Modo Eco — solo cámaras** suspende detección, resplandores, capturas e historial; deja únicamente los videos y las acciones manuales.

## PTZ, audio y grabaciones

**Control PTZ…** abre un panel de dirección y zoom. Mientras está abierto, un clic sobre cualquier video selecciona esa cámara. El movimiento se envía por ONVIF y requiere que la cámara incluya PTZ y tenga ONVIF habilitado. Soltar el botón envía inmediatamente la orden de detenerse.

Cada cámara se puede silenciar o volver a activar desde su submenú. **Grabar 1 minuto — todas las cámaras** abre simultáneamente los flujos configurados, copia el video original sin recodificar y guarda archivos `.ts` en `C:\Grabaciones Camaras\Grabaciones`. La operación manual también está disponible en Modo Eco.

Para cámaras H.265/HEVC que muestran un primer cuadro y luego se congelan, esta versión usa decodificación por software y un búfer de red tolerante. También vigila el contador real de cuadros mostrados: si no avanza durante dos controles consecutivos, reconecta automáticamente el flujo sin mostrar credenciales ni direcciones en el diagnóstico.

## Why this project is useful

CamaraWidget is a focused Windows desktop monitor for people who want their cameras visible without handing their streams to a cloud dashboard. Each camera gets a clean, movable window, while discovery, playback, PTZ, motion analysis, snapshots and short recordings remain local.

The repository intentionally contains source code only. VLC runtime files, compiled binaries, recordings, screenshots from a real installation and camera configuration are excluded. Restore NuGet packages during the build instead of committing vendor binaries.

## Build and test

Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet restore src/CamaraWidget/CamaraWidget.csproj
dotnet build src/CamaraWidget/CamaraWidget.csproj -c Release
dotnet test tests/CamaraWidget.Tests/CamaraWidget.Tests.csproj -c Release
```

For a self-contained portable build:

```powershell
dotnet publish src/CamaraWidget/CamaraWidget.csproj -c Release -r win-x64 --self-contained true
```

## Privacy and safety

Camera credentials are protected for the current Windows user with DPAPI. The application does not upload streams or recordings. Use only cameras and streams that you own or are authorized to monitor, and do not commit real RTSP URLs, passwords or recordings.

See [CONTRIBUTING.md](CONTRIBUTING.md), [SECURITY.md](SECURITY.md) and [LICENSE](LICENSE).

## ONVIF y límites reales

**Descubrir ONVIF…** envía una búsqueda WS-Discovery en la red local. Puede encontrar la dirección de servicio del dispositivo, pero no inventa usuario/contraseña ni garantiza conocer el perfil RTSP específico de cada fabricante. Después del descubrimiento puede ser necesario reemplazar la dirección HTTP por la URL RTSP indicada por el fabricante o el NVR.

El modo **Fijar al escritorio** mantiene la ventana al fondo, bloquea el arrastre y la deja fuera de Alt-Tab sin modificar ni reiniciar Explorer. **Siempre por encima de todas las ventanas** hace lo contrario y mantiene el video delante. Son modos mutuamente excluyentes para evitar un estado contradictorio.

No expongas puertos RTSP/ONVIF directamente a Internet. Para acceso remoto, usá la VPN del router/fabricante o una solución relay autorizada. La compilación valida el software, pero una cámara real es necesaria para verificar credenciales, perfil, códec, latencia y descubrimiento en cada red.

La configuración se guarda en `%LocalAppData%\CamaraWidget\settings.json`. El primer inicio está vacío: no se incluyen cámaras ni credenciales de demostración.
