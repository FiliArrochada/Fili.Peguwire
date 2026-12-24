# El compañero

El **compañero** es un panel junto a sus terminales que le dice qué han estado haciendo sus agentes.
Funciona sin ningún modelo de IA. Si quiere preguntar con sus propias palabras, dele un *cerebro*:
Claude Code, un servidor de modelos suyo o un proveedor para el que tenga una clave.

Puede sugerir, nunca actuar. No escribe en un terminal, no inicia un agente ni aprueba nada sin su
clic. Por ahora solo existe en ordenadores.

Ábralo con el botón del pastor en la parte superior de la ventana, o con `Ctrl+Shift+K`. Una marca en
el botón indica que pasó algo desde la última vez que miró.

## Preguntar con los botones

Estas respuestas salen de lo que Peguwire ya sabe. No se envía nada a ninguna parte, y no cuestan nada:

- **¿Quién me necesita?**: los terminales que le esperan, y desde hace cuánto.
- **¿Qué terminó?**: los turnos y los terminales que acabaron desde la última vez que miró.
- **¿Hay consejos?**: lo que Peguwire sugiere, como [empezar de nuevo](03-agents.md#empezar-de-nuevo).
- **Uso y reinicios**: los límites de uso que están llenos o se restablecieron.
- **¿Qué pasó mientras no estaba?**: todo ello, en resumen.

## Elegir un cerebro

Para escribir sus propias preguntas, elija *Ajustes del compañero* en el panel, o abra *Ajustes ›
Compañero*. Los cambios de esa página se aplican al momento, sin *Guardar*.

| Cerebro | Qué necesita | Quién recibe sus palabras | Coste |
|---|---|---|---|
| **Peguwire (sin modelo)** | Nada | Nadie | Ninguno |
| **Claude Code** | Claude Code instalado y con la sesión iniciada | Anthropic | Su propio plan |
| **Su servidor de modelos** | Un servidor compatible con OpenAI, su dirección (terminada en `/v1`) y un modelo | Ese servidor | Depende del servidor |
| **Su proveedor (su clave)** | La dirección https de un proveedor compatible con OpenAI, un modelo y su clave | Ese proveedor | Se cobra a su clave |

1. **Configúrelo.** Para Claude Code, elija *Probar Claude Code antes de ofrecerlo*: una comprobación
   de seguridad que gasta un turno de su plan. Para los otros dos, rellene los cuadros y elija *Usar
   este servidor* o *Usar este proveedor*.
2. **Elíjalo** en la lista de arriba. La página dice entonces adónde van sus palabras y cuánto cuesta.
3. **Marque *Permitir que el compañero envíe a …***. Hasta entonces, no se envía nada.

**Inicie su servidor de modelos antes de preguntar.** Un servidor recién iniciado carga primero el
modelo, y a la primera pregunta se le puede agotar el tiempo. Envíele cualquier solicitud para que
cargue el modelo, o vuelva a preguntar un minuto después.

Las claves gratuitas de un proveedor suelen ser lentas: de 10 a 30 segundos por respuesta.

## Qué puede ver un cerebro

- **Su pregunta**, y sus tres últimas preguntas de esta conversación con sus respuestas.
- **Lo que Peguwire muestra de sus agentes**: estados, tiempos de espera, consejos y límites de uso,
  con los nombres que usted dio a los terminales, o si no "terminal 35". Un nombre que un agente dio a
  un terminal nunca se envía; cuando usted lo usa, Peguwire le dice al cerebro de qué terminal se trata,
  y las respuestas muestran el nombre junto a "terminal 35".
- **Sus notas y las sesiones anteriores de sus agentes**, solo si permite en los ajustes que se pidan,
  y aun así solo las que aparezcan en una tarjeta en la que elija *Compartir estos*.

Nunca ve lo que muestran sus terminales. Para que todo se quede en este ordenador, marque *Solo local*.

## Cuando sugiere algo

- **Iniciar un agente** abre *Nuevo terminal* ya relleno. No se ejecuta nada hasta que pulse *Iniciar*.
- **Una respuesta para un agente** se le muestra palabra por palabra. *Responder en el terminal* le
  lleva allí, y la escribe usted.

*Detener* en el panel, o `Ctrl+Shift+.` en cualquier lugar, termina la respuesta y retira las
sugerencias. Sus terminales no se tocan.

## Hablarle

En Windows y Linux, pulse el botón del micrófono o `Ctrl+Shift+M` y diga una de las preguntas de los botones,
*sí*, *no* o *parar*. Con un toque en el botón, escucha hasta que termine de hablar; o manténgalo
pulsado mientras habla. Solo entiende esas frases. Para todo lo demás, escriba.

Un *no* dicho en voz alta rechaza la tarjeta que está en pantalla. Un *sí* no aprueba nada: pulse el
botón de la tarjeta.

Si Windows no reconoce su idioma, como ocurre con el portugués europeo, o en Linux, que no tiene
reconocedor propio, el panel ofrece descargar la
entrada por voz (190 MB). Funciona en su ordenador, y lo que diga nunca se guarda ni se envía. Una
frase que no entienda no hace nada: repítala o use los botones.

**Para que hable**, marque *Decir en voz alta* en sus ajustes. Lee los avisos mientras Peguwire no
está delante, y sus sugerencias al abrirse. Funciona en Windows y Linux, con una voz que su sistema
tenga para el idioma de la aplicación.

## Notas y conversaciones

*Notas*, en el panel, guarda notas breves que usted escribe o copia de una respuesta. Las
conversaciones y las notas se quedan en este ordenador, en la carpeta que indica la página de ajustes.

- **Exportar una copia legible…** las guarda en un archivo. No está cifrado.
- **Eliminar todas las conversaciones y notas…** las quita de este ordenador. Lo que ya envió a un
  proveedor se queda con ese proveedor.

**Desinstalar Peguwire** las deja en el ordenador. Para quitarlas también, use antes *Eliminar todas las
conversaciones y notas…*.

Volver a la [guía](README.md).
