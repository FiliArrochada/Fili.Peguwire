# Espacios de trabajo, paneles y pestañas

- Un **espacio de trabajo** es un grupo de terminales con una disposición, por ejemplo uno por
  proyecto.
- Un **panel** es una zona de la ventana que muestra un terminal.
- Un panel puede contener varios terminales como **pestañas**.

La disposición vive en Herdr Core, así que otro Peguwire que muestre el mismo equipo muestra los
mismos espacios de trabajo, paneles y pestañas.

## Espacios de trabajo

*Nuevo espacio de trabajo* (la carpeta con un + en la parte superior de la barra lateral, o el + de
cada equipo cuando tiene varios) añade uno. El menú de cada espacio de trabajo (`⋮`) permite cambiarle
el nombre, elegir sus **colores de terminal** o quitarlo. Quitar un espacio de trabajo nunca finaliza
sus terminales: se quedan en la lista, sin espacio de trabajo.

Para mover un terminal a otro espacio de trabajo, use *Mover al espacio de trabajo* en su menú.

## Paneles

- **Divida** el panel activo: el botón *Diseño* de arriba, o `Alt+Shift+Plus` (a la derecha) y
  `Alt+Shift+Minus` (hacia abajo). *Diseño* también ofrece disposiciones listas: *Un panel*, *Dos lado
  a lado*, *Dos apilados*, *Dos por dos*. Un espacio de trabajo muestra como máximo ocho paneles.
- **Ponga un terminal en un panel**: arrástrelo desde la barra lateral, o desde el título de otro
  panel, sobre un panel. En su centro intercambia los dos; en un borde divide el panel por ahí.
- **Cambie el tamaño** arrastrando un divisor. Desde la paleta de comandos, *Panel: más ancho*, *más
  estrecho*, *más alto* y *más bajo* hacen lo mismo.
- **Muévase entre paneles** con `Ctrl+Shift+` y una flecha.
- **Cierre un panel** con su `×` o `Ctrl+Shift+W`. El programa sigue en marcha.

## Pestañas en un panel

*Abrir como pestaña* (en el menú de un terminal) lo añade al panel activo como pestaña. Muévase entre
las pestañas de un panel con `Ctrl+PageDown` y `Ctrl+PageUp`, o `Alt+1` a `Alt+9` para la pestaña
n-ésima. Cerrar una pestaña solo deja de mostrar ese terminal.

Arrastre una pestaña a otro panel para moverla allí: sobre el título del panel, se une a sus
pestañas; en el centro, ocupa el panel; en un borde, obtiene un panel nuevo. Su panel anterior
conserva las demás pestañas.

## Fijar y cambiar el nombre

*Fijar* mantiene un terminal al principio de la lista, en Peguwire y en otras aplicaciones de Herdr.
*Cambiar nombre…* le da un nombre que se muestra solo en este Peguwire. Déjelo en blanco para volver
al nombre del core.

## Varios equipos

Con más de un equipo, la barra lateral muestra cada equipo con sus espacios de trabajo debajo. Para
mostrar todos los espacios de trabajo en una sola lista, cambie *Ajustes › General › Barra lateral*.
Cada equipo tiene una **insignia** (hasta tres letras, y un color) que marca sus terminales en todas
partes. Un panel puede mostrar terminales de distintos equipos uno al lado del otro.

Siguiente: [Vincular un teléfono](05-pair-a-phone.md).
