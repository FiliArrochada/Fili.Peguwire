# Cuando algo no funciona

Busque lo que dice Peguwire, o lo que ve.

## Al iniciar

**No se encontró Herdr Core.** Herdr Core no está instalado, o no está donde Peguwire busca.
Instálelo ([Instalar](01-install.md)), o elija *Elegir hc…* y seleccione el programa `hc`.

**Esperando a Herdr Core.** Peguwire espera a que el core responda. La nota de debajo dice qué falta.

**Herdr Core detenido.** El core de este equipo no está en marcha. La conexión vuelve sola cuando se
ejecuta de nuevo. Los terminales con *Conservar tras pérdida* vuelven como shells nuevas.

**Core incompatible.** Herdr Core y Peguwire no hablan la misma versión. Actualice el más antiguo
(`hc update`, o *Buscar actualizaciones*) y luego *Reintentar*.

**Herdr Core se ejecuta como administrador (Windows).** El core se inició como administrador, por un
inicio de sesión SSH o un terminal elevado, y Windows deja fuera la ventana de Peguwire. Elija
*Reiniciar Herdr Core aquí* y confirme: Windows pide permiso una vez, y el core se inicia de nuevo
para esta ventana.

**Mis terminales desaparecen al cerrar sesión (Linux).** Los programas se detienen cuando termina su
último inicio de sesión, salvo que su cuenta permanezca (*linger*): `loginctl enable-linger <your user>`.
Lo mismo vale para un core iniciado por SSH: se detiene cuando termina ese inicio de sesión salvo que
su cuenta permanezca.

**El AppImage se detiene con un mensaje sobre FUSE (Linux).** Un AppImage necesita `fusermount` de
FUSE, que falta en una instalación mínima. Instale el paquete `fuse3` de su sistema y vuelva a iniciar
Peguwire.

## Vinculación

**El código no funciona: "Eso no es un código de vinculación".** Cópielo entero, desde `peguwire-pair`
hasta el final.

**Ningún servidor SSH responde en esta máquina.** Vincular por SSH necesita el servidor SSH del equipo.
En Windows, añada la característica opcional *OpenSSH Server* e inicie el servicio `sshd`. En Linux,
instale e inicie `openssh-server`. O vincule a través de la pasarela web (*Conectar mediante › Web*).

**Windows no dio permiso, así que no se cambió nada.** En una cuenta de administrador, Windows pregunta
antes de añadir la clave. Elija de nuevo *Añadir clave y mostrar código* y permítalo.

**El equipo nunca dice que el dispositivo está vinculado.** El dispositivo también necesita esta
versión de Peguwire. Compruebe el propio dispositivo: si muestra los terminales del equipo, está
vinculado. Elija *Listo*.

**La nota bajo la dirección avisa de una red pública o del firewall (Windows).** Windows no deja
entrar SSH desde una red que considera pública, y el Firewall de Windows puede bloquearlo en otras.
Haga privada la red en *Configuración › Red e Internet › Wi-Fi › (su red) › Tipo de perfil de red*,
permita *OpenSSH Server* a través del Firewall de Windows, o elija otra de las *Direcciones de este
equipo*.

**"Todavía no ha llegado nada al servidor SSH de este equipo."** El código ha esperado 20 segundos y
ninguna conexión llegó hasta el servidor SSH. Compruebe la dirección y el puerto, que ambos
dispositivos están en la misma red, y el Firewall de Windows. Si dice que la clave del dispositivo *no
fue aceptada*, cree un código nuevo.

**Vincular, en el dispositivo, dice que no pudo conectar.** Indica el paso que falló y qué comprobar;
*Lo que se intentó* muestra cada paso. Arréglelo y elija *Reintentar*. *Copiar detalles para pedir
ayuda* copia un resumen, sin su cuenta, clave ni token, para quien le ayude. Para un equipo que sabe
que solo está dormido, *Guardar de todos modos* lo guarda sin conectar.

**"… dejó entrar a este dispositivo, pero sus terminales no se abrieron."** El dispositivo llegó al
equipo, pero Herdr Core no se abrió allí. ¿Está Herdr Core instalado en él? Abra Peguwire en ese
equipo: dirá qué falta.

## Conectar desde un teléfono u otro dispositivo

Peguwire dice por qué no puede llegar al equipo y luego espera a que elija *Reconectar* (un teléfono
también lo intenta una vez más cuando vuelve a abrir Peguwire):

**"… no respondió en …"** El dispositivo no puede llegar al equipo en esa dirección. ¿Está en una red
que llega al equipo (la misma Wi-Fi, o la misma VPN, en marcha)? ¿Está el equipo encendido y
despierto, no en suspensión? Fuera de casa, la dirección de casa no funciona: vea
[Llegar a su equipo desde cualquier lugar](06-from-anywhere.md).

En Windows, compruebe cómo ve Windows la red: *OpenSSH Server* solo deja entrar dispositivos en una
red **Privada**, y Windows puede marcar su Wi-Fi de casa como **Pública**, a veces tras reconectarse.
El dispositivo entonces no puede llegar al equipo, aunque el equipo sí llegue al dispositivo. Ponga la
red como Privada en *Configuración › Red e Internet › Wi-Fi › (su red) › Tipo de perfil de red* y
luego elija *Reconectar* en el dispositivo.

**"… respondió en …, pero nada aceptó la conexión".** El equipo está ahí, pero nada escucha. Por SSH:
¿está en marcha su servidor SSH? Por la pasarela web: ¿está Peguwire abierto en el equipo? La pasarela
solo funciona mientras lo esté.

**"Este dispositivo no encuentra … en su red".** El dispositivo no puede resolver el nombre del
equipo. Vuelva a vincular desde el equipo con su dirección IP como dirección.

**"… ya no acepta la clave de este dispositivo: se desvinculó allí".** El equipo desvinculó este
dispositivo. Vuelva a vincularlo.

**"… respondió con una clave de servidor distinta de la del vínculo".** El equipo se reinstaló, o
algo distinto responde en su dirección. Si lo reinstaló, vuelva a vincular.

**"El comando llegó a …, pero allí no se encontró el asistente de Peguwire."** El dispositivo se
vinculó con la cuenta de un administrador de Windows antes de Peguwire 0.4.1, y su acceso apunta al
lugar antiguo del asistente. Actualice Peguwire en ese equipo y ábralo una vez; luego elija
*Desvincular* para el dispositivo en *Dar acceso* y vuelva a vincularlo.

**"El comando llegó a …, pero allí no se encontró hc."** Herdr Core no está donde estaba cuando se
vinculó el dispositivo. Si se movió, vuelva a vincular el dispositivo desde ese equipo.

**Conecta y luego no muestra nada (por una VPN).** Puede que los paquetes de la VPN sean demasiado
grandes para el camino. Reduzca la MTU del adaptador VPN del equipo: vea la nota sobre ZeroTier en
[Llegar a su equipo desde cualquier lugar](06-from-anywhere.md).

**Se perdió la conexión.** Sus terminales siguen en marcha salvo que el core del equipo también se
haya detenido: desde el dispositivo, ambos casos se ven igual. Elija *Reconectar*. Si el core se había
detenido, reconectar lo inicia.

## Terminales

**"… no está conectado" en un panel.** El equipo del terminal no está conectado ahora mismo. El panel
vuelve cuando lo esté.

**"… terminó: …".** El programa salió. *Iniciar de nuevo* en el menú del terminal lo vuelve a ejecutar.

***Iniciar de nuevo* aparece atenuado para un agente.** El agente nunca le dijo a Peguwire en qué
sesión estaba, así que iniciarlo de nuevo abriría una sesión nueva en lugar de continuar la que
terminó; la información emergente del elemento lo dice. Configure los informes para ese agente
(Ajustes › Agentes) para que la próxima sesión quede registrada, e inicie el agente usted mismo esta
vez.

**Un agente no muestra estado.** Peguwire muestra solo lo que un programa informa a Herdr Core. Un
programa que no informa no tiene estado ([Agentes](03-agents.md)).

**Un mensaje pasó demasiado rápido.** *Mensajes recientes…* en la paleta de comandos muestra los
últimos.

## Pedir ayuda

Peguwire guarda un pequeño registro de avisos, y de cómo fueron las vinculaciones y conexiones, durante
una semana. Nunca contiene lo que muestran sus terminales, sus claves ni sus tokens. En *Ajustes ›
General › Registro*:

- **Mantener un registro detallado** registra más, al instante, sin reiniciar. Actívelo mientras algo
  falla y desactívelo después.
- **Abrir la carpeta del registro** muestra los archivos del registro.
- **Copiar diagnóstico** copia la versión, sus equipos con sus direcciones y las últimas líneas del
  registro, para pegarlo donde pida ayuda. Sin cuenta, clave ni token.
