# Instalar

Peguwire es una ventana a **Herdr Core** (`hc`), un programa aparte que ejecuta sus terminales y los
mantiene vivos. Instale primero Herdr Core, en cada equipo cuyos terminales quiera ver. Peguwire
nunca lo instala ni lo actualiza por usted.

## 1. Herdr Core

Siga las instrucciones de la [página de Herdr Core](https://github.com/herdrdev/herdr-core). Herdr
Core se actualiza solo (`hc update`).

Si Peguwire no encuentra Herdr Core, dice *No se encontró Herdr Core*. *Instrucciones de instalación*
abre esa misma página. Si `hc` está instalado en un lugar donde Peguwire no busca, elija *Elegir hc…*
y selecciónelo.

## 2. Peguwire

**Windows.** Ejecute `Peguwire-win-Setup.exe` de la versión publicada. Se instala solo para su
cuenta, sin pedir permisos de administrador. También hay un zip portátil.

**Linux.** Descargue el AppImage de la versión publicada, hágalo ejecutable y ejecútelo. Necesita
FUSE: `fuse3` (presente en todo escritorio completo) y `libfuse2` (`libfuse2t64` en Debian 13 y
Ubuntu 24.04).

**Android.** La aplicación aún no está en ninguna tienda. Descargue `Peguwire-android-arm64.apk` de la
[versión publicada](https://github.com/FiliArrochada/Fili.Peguwire/releases) e instálelo; luego
[vincule el teléfono](05-pair-a-phone.md) con su equipo.

**Un navegador web** no necesita instalar nada. Vea [Un navegador web](07-browser-and-remote-desktop.md).

## Actualizaciones

En Windows y Linux, Peguwire busca una versión nueva al iniciarse, y aparece *Reiniciar para
actualizar* cuando hay una lista. Desactívelo en *Ajustes › General › Actualizaciones*, o búsquela en
cualquier momento con *Buscar actualizaciones* en la paleta de comandos. Esto actualiza solo
Peguwire, nunca Herdr Core.

Siguiente: [Su primer terminal](02-first-terminal.md).
