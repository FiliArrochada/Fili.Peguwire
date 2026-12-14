# Los agentes y sus estados

Un **agente** en Peguwire es cualquier terminal cuyo programa informa de su estado a Herdr Core, como
un agente de programación. Peguwire muestra solo lo que el programa informa. Nunca lo deduce de lo
que hay en pantalla, así que un programa que no informa no tiene estado.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/main-tabs-light.png">
  <img alt="La lista de agentes de la barra lateral agrupada por estado, y el estado de cada panel en su título" src="images/main-tabs-dark.png">
</picture>

| Estado | Significa |
|---|---|
| **Requiere acción** `!` | El agente le espera: una pregunta, un permiso, un inicio de sesión. |
| **Trabajando** | Está ocupado. Se muestra un porcentaje cuando informa de su progreso. |
| **Terminado** `✓` | Terminó su turno. |
| **Inactivo** | Está esperando, sin pedirle nada. |

Un punto tras un terminal significa **sin leer**: cambió desde la última vez que lo miró.

## Iniciar un agente

En *Nuevo terminal*, elija **Agente** y luego:

1. **El agente.** Peguwire conoce 21 agentes. Los que se encuentran en el ordenador elegido van
   primero; el resto dicen *(no encontrado en este equipo)*.
2. **Opciones**, si las quiere: se añaden tras el programa del agente tal como las escribe, como
   `--model opus`.
3. **Una tarea**, para la mayoría de los agentes: el agente empieza con ella como primer mensaje y se
   queda abierto. Kimi Code, Reasonix, Goose, Junie, Hermes y Cline empiezan sin ella (el cuadro de la
   tarea está desactivado y dice por qué); escriba la tarea en su terminal.
4. Elija una **Carpeta**, e *Iniciar*.

*Ejecuta:* muestra la línea exacta que ejecutará la shell de ese ordenador. Una tarea de más de una
línea, o con caracteres que esa shell interpretaría (en Windows `"`, `%` y `!`), se escribe primero en
`.peguwire/task-<date>-<time>.md` dentro de la carpeta, y se pide al agente que lea ese archivo.
*Editar como comando* convierte la línea en un comando que puede cambiar a mano.

En una carpeta que no ha visto antes, un agente puede preguntar primero si confiar en ella. Responda
en su terminal; Peguwire nunca responde por usted.

La próxima vez, *Nuevo terminal* se abre con el agente, las opciones y la carpeta que usó por última
vez en ese ordenador.

### Plantillas

Una **plantilla** es un inicio que usa a menudo: un nombre, el agente, sus opciones e
**instrucciones** fijas. Elija **+** junto a la lista de plantillas para crear una (parte del agente
y las opciones ya elegidos), o el lápiz para editar la elegida. Elegir una plantilla rellena su
agente y sus opciones; sus instrucciones se envían antes de su tarea.

Las plantillas se guardan en cada equipo al que se conecta, así que todos sus dispositivos las ven.
Una plantilla guardada mientras un equipo no estaba conectado le llega la próxima vez que Peguwire se
conecta a ambos, y una eliminada sigue eliminada.

## Dónde se muestran los estados

- **La lista *Agentes*** al pie de la barra lateral agrupa todos los agentes, de todos los equipos,
  por estado. *Requiere acción* va primero.
- **El título de cada panel** muestra el estado de su terminal.
- **La barra de estado** cuenta los terminales, los agentes trabajando y los que requieren acción.
- **Cada dispositivo vinculado** muestra los mismos estados, así que su teléfono indica qué agente le
  necesita.

## Ir al que le necesita

`Ctrl+Shift+N` (*Ir al siguiente que requiere acción*) muestra el agente que lleva más tiempo
esperándole. Si no hay ninguno, Peguwire dice *Nada requiere acción.* `Ctrl+Shift+R` (*Marcar como
leído*) quita el punto de sin leer.

Los agentes que trabajan giran y los que requieren acción saltan. Para que todos los iconos queden
quietos, ponga *Ajustes › General › Animaciones* en *Desactivadas*. *Como el sistema* sigue el ajuste
de animaciones de su sistema.

## Configurar los informes: contexto, tokens y coste

Claude Code, Codex, Gemini CLI, Copilot CLI y OpenCode pueden decirle a Peguwire algo más que su
estado: lo lleno que está su contexto, los tokens y el coste de cada turno, y sus límites de uso.
Para ello, Peguwire añade unos hooks a los propios ajustes del agente. Hágalo una vez por equipo, en
un ordenador (no en un teléfono):

1. Abra *Ajustes › Agentes*. Cada equipo muestra los agentes que encontró, con *no informa*,
   *informando* o *no está en este equipo*.
2. Elija *Configurar…* junto a un agente. Peguwire muestra el cambio exacto que hará en ese archivo,
   y dónde guarda una copia del archivo tal como está ahora. Confirme con *Configurar*.
3. Vuelva a iniciar ese agente: los agentes leen sus ajustes al iniciarse.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-agents-light.png">
  <img alt="Ajustes › Agentes: los agentes de un ordenador, cada uno con su archivo de ajustes, Claude Code aún sin informar y Configurar al lado" src="images/settings-agents-dark.png">
</picture>

*Quitar* deja el archivo exactamente como estaba. Estos botones actúan al instante, no al pulsar
*Guardar*. Codex le pide revisar los nuevos hooks la próxima vez que se inicia: acéptelos allí. Si un
archivo tiene una forma que Peguwire tendría que reescribir, se niega y lo dice; en ese caso configure
los hooks a mano.

Un agente configurado por un Peguwire anterior muestra *informando; una actualización añade más* y un
botón *Actualizar…*. Muestra primero el cambio, igual que al configurar, y *Quitar* sigue dejando el
archivo exactamente como estaba. Tras actualizar, elija *Actualizar…* para Claude Code y Gemini CLI y
vuelva a iniciarlos, para ver cuándo uno [puede estar atascado](#puede-estar-atascado).

## Qué informa un agente

Una vez que un agente informa, verá:

- **En la lista *Agentes***, una barra fina bajo él muestra lo lleno que está su contexto.
- **En el título de su panel**, una línea como *contexto 42 % · 84k tokens por solicitud · último
  turno US$0.09 · compactado 2 veces*. Cada solicitud vuelve a enviar toda la conversación, así que
  *tokens por solicitud* crece a medida que avanza la sesión.
- **Detalles del agente**: haga clic en esa línea, o elija *Detalles del agente* en el menú del
  terminal. Muestra el modelo, el contexto, los tokens, el coste, las compactaciones, cada límite de
  uso con cuándo se restablece, y el último informe.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-details-light.png">
  <img alt="Detalles del agente sobre los paneles: el modelo, el contexto, los tokens, el coste, los turnos, las compactaciones y dos límites de uso en barras" src="images/agent-details-dark.png">
</picture>

No todos los agentes informan de todo: solo Claude Code y Codex informan de los límites de uso, por
ejemplo. Lo que no se informa se omite, nunca se muestra como cero.

### Límites de uso

La barra de estado avisa del límite de uso de un agente solo cuando importa:

- una ventana de límite está usada al 80 % o más, como *claude 5h 84% · quedan 1h12m*;
- al ritmo que lleva, una ventana se llenará antes de restablecerse, como *claude 5h 62% · lleno ≈ 15:40*;
- el agente se ha detenido en su límite, como *claude limitado · hasta 15:00*.

Haga clic en el aviso para ver los detalles de ese agente. Cuando un límite se restablece, la ventana
lo dice en un aviso.

## Notificaciones

Peguwire puede avisarle a través del sistema cuando un agente pasa a necesitarle, o un límite de uso
se restablece, mientras su ventana no está delante. Actívelo en *Ajustes › General › Notificaciones*:
*Cuando un agente me necesite o se restablezca un límite de uso*. Al principio está desactivado en un
ordenador (Windows y Linux) y activado en un teléfono.

Cada agente recibe su propia notificación. Al hacer clic se abre el terminal de ese agente, y
desaparece en cuanto responde al agente, aquí o en otro dispositivo.

En Android, *Seguir en segundo plano* mantiene abierta la conexión mientras Peguwire no está a la
vista, para que las notificaciones sigan llegando. Android muestra entonces un aviso propio, y pide
una vez dejar Peguwire fuera de la optimización de batería. Algunos teléfonos (Honor, Huawei, Xiaomi)
también necesitan que se permita a Peguwire ejecutarse en segundo plano en sus propios ajustes de
batería o de inicio de aplicaciones.

## Empezar de nuevo

Una sesión larga cuesta más con cada solicitud, ya que cada solicitud vuelve a enviar toda la
conversación. *Empezar de nuevo con traspaso…*, en el menú del terminal, vuelve a iniciar el mismo
agente con un resumen breve en su lugar. Se ofrece para un agente que informa, entre turnos.

1. Peguwire muestra, palabra por palabra, lo que escribirá: una petición al agente para que escriba
   un archivo de traspaso (`.peguwire/handoff-<date>-<time>.md`, en su carpeta), el comando que inicia
   el agente en un terminal nuevo, y la petición de leer el traspaso. Elija *Empezar de nuevo*.
2. Cuando el agente ha escrito el archivo, un terminal nuevo inicia el mismo agente en esa carpeta y
   le pide que lea el archivo.

El terminal nuevo ocupa el lugar del antiguo en su panel. Cuando el agente nuevo está en marcha y se
le ha pedido leer el archivo, el agente antiguo se finaliza; queda en la lista, finalizado, hasta que
lo quite. Si el agente nuevo no arranca a tiempo, el antiguo sigue en marcha y el nuevo le pide que lo
dirija al archivo. Peguwire nunca lee el traspaso. Si el agente no escribió el archivo, no se inicia
nada, y su respuesta está en su terminal.

A partir del 50 % de contexto, o tras una compactación, el título del panel puede ofrecer lo mismo
como botón, como *↻ ≈ 20.6k*: aproximadamente lo que enviaría la primera solicitud de una sesión
nueva. Solo aparece cuando empezar de nuevo compensa en unas 20 solicitudes; su información emergente
dice tras cuántas.

## Comparaciones de agentes

El botón del gráfico junto al encabezado *Agentes* de la barra lateral, o *Comparar agentes* en la
paleta de comandos, abre **Comparaciones de agentes**. Compara las sesiones de agentes que este
dispositivo ha visto, en los últimos 7, 30 o 90 días o desde siempre, para un equipo o para todos.
Sus pestañas:

- **Reinicios**: lo que llevaba cada solicitud antes y después de empezar de nuevo.
- **Agentes**, **Modelos** y **Proyectos**: turnos por sesión, tiempo por turno, tokens por solicitud,
  compactaciones y paradas por límite cada 100 turnos, y coste por turno.
- **Consejos**: cómo fueron los propios consejos de Peguwire (más abajo).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-comparisons-light.png">
  <img alt="Comparaciones de agentes en la pestaña Agentes: tres agentes con sus sesiones, turnos, tiempo por turno, tokens por solicitud, compactaciones y coste por turno, uno con muy pocas sesiones" src="images/agent-comparisons-dark.png">
</picture>

Cada número es la mediana de las sesiones que cuenta. Con menos de cinco dice *muy pocas*, y una X
marca algo que un agente no informa. Los proyectos de este equipo toman el nombre de su carpeta;
cambie el nombre de cualquier proyecto en este dispositivo con su lápiz. Los números dicen lo que se
midió, nunca por qué. Una página del navegador no guarda historial entre visitas, así que ábralo en
un ordenador o un teléfono.

## Dos agentes en una carpeta

Cuando dos agentes de un mismo equipo trabajan en el mismo árbol de trabajo (la misma carpeta de
repositorio, empiecen donde empiecen dentro de ella), sus filas y títulos de panel muestran una marca
de carpeta. Señálela: *Comparte su árbol de trabajo con …: sus ediciones pueden sobrescribirse.*
Mientras ambos trabajan a la vez, la marca toma el color de advertencia, y la ventana lo dice una vez.
Los agentes en worktrees o clones separados no se marcan.

## Puede estar atascado

Cuando la misma llamada de herramienta de un agente que trabaja (el mismo comando, el mismo archivo)
falla tres veces o más en un turno, su fila y el título de su panel muestran una marca discreta:
*Puede estar atascado: la misma llamada de herramienta falló 4 veces en este turno.* La ventana lo
dice una vez. Dice "puede": un reintento puede ser lo correcto. Funciona con Claude Code, y con Gemini
CLI solo cuando falla la propia herramienta; ambos necesitan antes *Actualizar…* en *Ajustes ›
Agentes*.

## El registro de consejos de Peguwire

Para *empezar de nuevo*, *puede estar atascado* y dos agentes en una carpeta, Peguwire anota en este
dispositivo cuántas veces se mostró cada uno, si usted actuó (abrió ese terminal o empezó de nuevo) y
cómo fue la sesión después. La pestaña *Consejos* de Comparaciones de agentes lo muestra, lo que se
siguió junto a lo que no. No son grupos comparables: usted eligió cuándo actuar. El registro guarda
solo números e identificadores, nunca un prompt, una ruta ni un nombre. *Borrar el registro de
consejos*, en *Ajustes › Agentes*, lo elimina.

## El pasto

El pasto muestra cada agente como una oveja, en lugar de los paneles: una granja por cada equipo, una
habitación por cada espacio de trabajo y un campo abierto para los agentes sin espacio de trabajo. La
granja de un equipo remoto está al otro lado de un puente que indica cómo se llega a él. Una oveja que
espera una pregunta o un permiso lleva una etiqueta que lo dice.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pasture-light.png">
  <img alt="El pasto en lugar de los paneles: la granja de este ordenador, con un corral para el espacio de trabajo 1 y otro para los terminales sin espacio de trabajo, cada oveja con el estado de su terminal" src="images/pasture-dark.png">
</picture>

- **Cambie** con el botón de la oveja en la parte superior de la ventana, *Mostrar el pasto* en la
  paleta de comandos, o `Ctrl+Shift+H`. *Volver a los terminales*, `Ctrl+Shift+H` de nuevo o Escape
  (Atrás en un teléfono) vuelven a los paneles, igual que abrir cualquier terminal.
- **Haga clic en una oveja** para ver su tarjeta: lo que preguntó, *Abrir terminal* y *Leer solicitud
  completa*. *Atrás* en el lector vuelve a la misma habitación.
- **Solicitudes** muestra las sesiones que le esperan; **Buscar sesiones** busca en todas las granjas.
- **Un equipo cuya conexión se cayó** conserva sus últimas ovejas conocidas bajo niebla, con
  *Reconectar*; nada se abre allí hasta que vuelva.
- **Sus ajustes** están en *Ajustes › General › Pasto* en un ordenador: estaciones, la camisa del
  pastor, el balido, *Calma*, y *Abrir en el pasto al iniciar Peguwire*.

Siguiente: [Espacios de trabajo, paneles y pestañas](04-workspaces-panes-tabs.md).
