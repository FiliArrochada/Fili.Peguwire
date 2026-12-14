# Vincular un teléfono

Vincular permite que su teléfono (u otro equipo, o un navegador) muestre los terminales de este
equipo. El equipo **da acceso**, el teléfono **accede**. Cada pantalla dice qué hacer en la otra.

Necesita:

- Peguwire en ambos.
- El teléfono en la misma Wi-Fi que el equipo. Fuera de casa, vea
  [Llegar a su equipo desde cualquier lugar](06-from-anywhere.md).

## En el equipo: Dar acceso

1. Elija **Vincular**: el botón del enlace con un + junto a *Ordenadores* en la parte superior de la
   barra lateral, o *Vincular…* en la paleta de comandos (`Ctrl+Shift+P`).
2. Quédese en **Dar acceso**. Indique el **Nombre del dispositivo**, como *Teléfono*.
3. En **¿Dónde está el otro dispositivo?**, deje **En esta red**. La dirección ya está rellenada. Si
   el equipo tiene varias, *Direcciones de este equipo* las muestra: haga clic en una para usarla.
4. Lea la nota bajo la dirección (más abajo) y luego elija **Añadir clave y mostrar código**.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-give-light.png">
  <img alt="Dar acceso: el nombre del dispositivo, dónde está el dispositivo y la dirección" src="images/pair-give-dark.png">
</picture>

Peguwire muestra un código QR, el mismo código como texto con *Copiar el código*, y pasos numerados
para el teléfono. Debajo dice *Esperando a que Teléfono se conecte…*.

### La nota bajo la dirección

Antes de crear un código, Peguwire indica en qué red está la dirección, como *192.168.1.20 está en
Wi-Fi, una red privada.* En Windows también consulta el Firewall de Windows, y avisa cuando el teléfono
no podría pasar:

- **Una red pública.** Windows no deja entrar SSH desde una red que considera pública. Conviértala en
  red privada en la configuración de red de Windows, o elija una dirección de otra red.
- **El firewall bloquea SSH** en esa red: permita *OpenSSH Server* a través del Firewall de Windows
  para ella, o elija otra dirección.

Una dirección que no es de este equipo sirve para un puerto reenviado, siempre que lleve hasta aquí.
El diálogo también avisa cuando los propios ajustes del servidor SSH (*DenyUsers*, *AllowUsers*,
*AllowGroups* en su `sshd_config`) rechazarían su cuenta, y dice qué cambiar.

### Mientras el código espera (Windows)

Bajo el código, Peguwire dice lo que vio el servidor SSH del equipo: el teléfono *llegó* a él,
*inició sesión* y está abriendo Herdr Core, su clave *no fue aceptada* (cree un código nuevo), o pidió
una cuenta que este equipo no tiene (puede que el código sea de otro equipo). Tras 20 segundos sin
nada, dice *Todavía no ha llegado nada al servidor SSH de este equipo*: la conexión se detiene antes
de llegar aquí, así que compruebe la dirección y el puerto, que ambos dispositivos están en la misma
red, y el Firewall de Windows.

## En el teléfono

1. Abra Peguwire.
2. Apunte la cámara del teléfono al código QR y abra el enlace que ofrece. O copie el código y péguelo
   en *Vincular › Acceder*.
3. Elija **Vincular**.

Peguwire se conecta una vez antes de guardar el equipo, y luego muestra los terminales del equipo.

### Cuando Vincular no logra conectar

Si esa primera conexión falla, el teléfono dice qué pasó y qué comprobar, como *¿Está en marcha el
servidor SSH del ordenador?* *Lo que se intentó* muestra cada paso, *hecho*, *falló* o *no intentado*:
encontrar el equipo, llegar a él, comprobar que es el equipo correcto, que le dejen entrar, abrir sus
terminales. Después:

- **Reintentar** una vez que lo haya arreglado.
- **Copiar detalles para pedir ayuda** copia un resumen sencillo, sin su cuenta, clave ni token, para
  pegarlo donde pida ayuda.
- **Guardar de todos modos** guarda el equipo sin conectar, para uno que sabe que solo está dormido.
  Peguwire intenta llegar a él cada vez que se inicia. Pregunta una vez más antes: elija *Guardar*.

## Listo: el equipo lo dice

En cuanto el teléfono se conecta, el diálogo del equipo cambia a **Teléfono está vinculado**. Elija
*Listo*.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-arrived-light.png">
  <img alt="Teléfono está vinculado" src="images/pair-arrived-dark.png">
</picture>

El teléfono necesita esta versión de Peguwire para que el equipo lo vea llegar. Con una más antigua,
el código se queda en pantalla hasta que usted elija *Listo*.

## No comparta el código

Quien tenga el código llega a estos terminales hasta que desvincule el dispositivo. Cierre el diálogo
en cuanto el teléfono esté vinculado. Nunca escanee ni pegue un código que alguien le haya enviado:
solo uno mostrado en su propio equipo.

## Desvincular

- **En el equipo:** *Vincular › Dar acceso* muestra *Dispositivos vinculados*. *Desvincular* quita
  uno, y ya no podrá conectarse.
- **En el teléfono:** *Vincular › Acceder* muestra *Ordenadores*. *Olvidar* quita uno del teléfono.

## Permitir que los terminales de un equipo alcancen otro

Un equipo que se ha unido a otro del mismo modo también lo muestra en *Vincular › Acceder*, con
*Permitir que los terminales de este ordenador lo alcancen*. Peguwire indica primero lo que eso
permite: cada terminal de este equipo, y cada agente que se ejecute en uno, podrá leer, escribir en e
iniciar terminales en el otro mientras se pueda alcanzar. Hágalo solo con sus propios equipos.
*Dejar de permitirlo* lo deshace; los terminales del otro equipo siguen en marcha. Si el enlace se
cae, vuelve por sí solo en cuanto el otro equipo se pueda alcanzar de nuevo.

## Cómo se conecta

Por defecto, el teléfono llega al equipo a través del **servidor SSH** del equipo. El teléfono recibe
una clave propia, que solo puede abrir la conexión de Herdr Core: sin shell, sin archivos. Si el
equipo no tiene servidor SSH, o si usted lo prefiere, puede conectarse a través de la **pasarela web**
de Peguwire, o de un **relé** (*Conectar mediante*, cuando el equipo ofrece más de una forma). *Más
información*, en el diálogo, explica la forma en uso.

En una cuenta de administrador de Windows, Windows pide permiso una vez al añadir la clave, y otra
vez al quitarla. Un dispositivo vinculado con una cuenta de administrador antes de Peguwire 0.4.1 debe
vincularse de nuevo: elija *Desvincular* en *Dar acceso* y luego vincúlelo como se indica arriba.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-get-light.png">
  <img alt="Acceder, en el teléfono: los pasos para el equipo y el cuadro del código" src="images/pair-get-dark.png">
</picture>

¿Algo no funciona? Vea [Cuando algo no funciona](09-troubleshooting.md#vinculación).

Siguiente: [Llegar a su equipo desde cualquier lugar](06-from-anywhere.md).
