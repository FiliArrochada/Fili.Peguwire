# Guía de Peguwire

*[English](../README.md) · [Français](../fr/README.md) · [Português](../pt/README.md)*

Peguwire muestra los terminales que Herdr Core mantiene en marcha en su equipo. Escriba en cualquiera
de ellos, cierre Peguwire, vuelva a abrirlo y los mismos programas seguirán ahí, a medio trabajo. Su
teléfono, otro equipo o un navegador web también pueden mostrarlos.

Empiece por las tres primeras páginas. Las demás puede leerlas cuando las necesite.

1. [Instalar](01-install.md): primero Herdr Core, luego Peguwire.
2. [Su primer terminal](02-first-terminal.md), y por qué sobrevive al cierre de Peguwire.
3. [Los agentes y sus estados](03-agents.md): qué terminal está trabajando, ha terminado o le espera;
   contexto, coste y límites de uso; notificaciones; empezar de nuevo; el pasto.
4. [Espacios de trabajo, paneles y pestañas](04-workspaces-panes-tabs.md): varios terminales uno al
   lado del otro.
5. [Vincular un teléfono](05-pair-a-phone.md) en la misma red.
6. [Llegar a su equipo desde cualquier lugar](06-from-anywhere.md): una VPN o un relé.
7. [Un navegador web, o Escritorio remoto](07-browser-and-remote-desktop.md).
8. [Atajos y la paleta de comandos](08-shortcuts.md).
9. [Cuando algo no funciona](09-troubleshooting.md): según lo que vea, y cómo pedir ayuda.
10. [El compañero](10-companion.md): pregunte qué han estado haciendo sus agentes, con botones, con
    sus propias palabras o por voz.

Conviene conocer tres ideas desde el principio:

- **Los programas siguen en marcha cuando Peguwire se cierra.** Cerrar un panel, una pestaña o la
  ventana entera solo deja de *mostrar* un terminal. Solo *Finalizar terminal…* lo detiene.
- **Los agentes informan de su estado.** Un agente de programación que informa a Herdr Core aparece
  en la barra lateral como *Trabajando*, *Terminado* o *Requiere acción*, en cada dispositivo que
  muestra ese equipo.
- **Los demás dispositivos muestran los mismos terminales.** Vincule un teléfono y mostrará los mismos
  terminales, con los mismos estados, que el equipo.

<!-- Las imágenes las dibuja tst/Fili.Peguwire.ViewTests: ejecútelas con PEGUWIRE_CAPTURE apuntando a
una carpeta y copie en images/ los PNG que usa una página, cada uno como -dark y -light
(CaptureForGuide dibuja ambos); la página los muestra en un <picture> que sigue el tema del lector. -->
