# Su primer terminal

## Iniciar uno

Elija *Nuevo terminal* (el botón `>_` de arriba, o `Ctrl+Shift+T`). Elija qué ejecutar:

- **Shell**: su shell habitual. Para ejecutar en ella una línea de comandos, como `npm run dev`,
  escríbala en el cuadro bajo Shell; deje el cuadro vacío para la propia shell.
- **Agente**: un agente de programación, como Claude Code o Codex, con sus opciones y una primera
  tarea. El diálogo muestra la línea exacta que ejecutará. Vea [Iniciar un agente](03-agents.md#iniciar-un-agente).

También puede indicarle una **Carpeta** en la que empezar, un **Nombre** (que se muestra en la barra
lateral), el **Espacio de trabajo** al que va y, con varios equipos, el **Ordenador** en el que se
ejecuta. Elija *Iniciar*.

*Ejecutar como administrador* escribe `sudo` en la nueva shell (solo sin ningún comando bajo Shell).
En Windows, antes hay que activar sudo: *Configuración › Sistema › Para programadores*, con la opción
*En línea*.

## Cierre Peguwire. Su terminal sigue en marcha.

Esto es lo que diferencia a Peguwire de una aplicación de terminal corriente. Sus terminales se
ejecutan en Herdr Core, no en la ventana de Peguwire. Así que:

- **Cerrar un panel, una pestaña o la ventana** solo deja de mostrar el terminal. El programa sigue.
- **Volver a abrir Peguwire** muestra los mismos terminales, a medio trabajo, con lo que hayan
  escrito mientras tanto.
- **Solo *Finalizar terminal…*** (en el menú de un terminal en la barra lateral) detiene el programa.
  Pregunta antes, porque todos los demás dispositivos que muestran ese terminal también lo pierden.

Pruébelo: inicie un terminal, ejecute algo largo, cierre Peguwire y vuelva a abrirlo.

## Cuando un terminal termina

Un terminal cuyo programa sale se queda en la barra lateral con la forma en que terminó (*salió con
0*, *finalizado a la fuerza*). Su panel muestra su última pantalla. *Iniciar de nuevo* lo vuelve a
ejecutar; *Quitar de la lista…* lo retira.

**Conservar tras pérdida** (en el menú del terminal) pide a Herdr Core que devuelva el terminal como
una shell nueva si el propio core se detiene, por ejemplo tras un reinicio. El programa que se estaba
ejecutando no vuelve; solo una shell nueva en su lugar.

En **Linux**, los programas se detienen cuando cierra todas sus sesiones, salvo que su cuenta
permanezca (*linger*): `loginctl enable-linger <your user>`.

Siguiente: [Los agentes y sus estados](03-agents.md).
