# Llegar a su equipo desde cualquier lugar

Fuera de casa, su teléfono está en otra red y no puede llegar a la dirección de su equipo en su
Wi-Fi. Hay dos formas de resolverlo.

## Una VPN (la forma fácil)

Una VPN como **ZeroTier** o **Tailscale** pone sus dispositivos en una misma red privada estén donde
estén.

1. Instale la misma VPN en el equipo y en el teléfono, una ambos a la misma red y déjela en marcha.
2. En el equipo, elija *Vincular › Dar acceso*, y en **¿Dónde está el otro dispositivo?** elija
   **Fuera de casa**. Peguwire rellena la dirección VPN del equipo y dice qué VPN encontró.
3. Vincule como siempre: [Vincular un teléfono](05-pair-a-phone.md).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-away-light.png">
  <img alt="Fuera de casa: la dirección ZeroTier del equipo ya está rellenada" src="images/pair-away-dark.png">
</picture>

Peguwire reconoce ZeroTier, Tailscale, WireGuard, NetBird, Nebula y Hamachi. Si el equipo no está en
ninguna, *Fuera de casa* dice lo que hace falta en su lugar.

**Un teléfono ya vinculado en casa** conserva la dirección de casa. Para usarlo fuera, vuelva a
vincularlo con *Fuera de casa*, que añade el equipo una segunda vez con su dirección VPN.

**Si la conexión se queda colgada con ZeroTier** (conecta y luego no muestra nada), reduzca la MTU del
adaptador ZeroTier del equipo. En Windows, en un símbolo del sistema de administrador:

```
netsh interface ipv4 set subinterface "<ZeroTier adapter name>" mtu=1400 store=persistent
```

## Un relé

Un relé es un pequeño servidor que usted mismo ejecuta, en una máquina a la que ambos dispositivos
pueden llegar (un VPS, o un servidor en casa con un puerto reenviado). Tanto el equipo como el teléfono
solo se conectan hacia él, así que no se abre nada en el equipo. El relé pasa bytes cifrados que no
puede leer.

Montar uno requiere un nombre de dominio y un proxy inverso. Vea [Ejecutar un relé](../../relay.md).
Después:

1. En el equipo, elija *Vincular › Dar acceso*, y luego *Conectar mediante › Relé*.
2. Introduzca la dirección del relé (`https://relay.example.org`) y la clave del relé que definió al
   desplegarlo.
3. Vincule como siempre. El teléfono llega al equipo a través del relé desde cualquier lugar, mientras
   Peguwire esté abierto en el equipo.

## Otra forma: una conexión

Un equipo al que ya llega con su propia configuración SSH (un host de salto, WSL, un script) puede
añadirse sin vincular: *Ajustes › Conexiones*, un nombre y un comando que ejecute la conexión de Herdr
Core, como `ssh box hc connect --session work`. Si ssh pide una contraseña o confiar en un equipo
nuevo, Peguwire muestra su pregunta y no guarda ninguna copia de su respuesta.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-connections-light.png">
  <img alt="Ajustes › Conexiones" src="images/settings-connections-dark.png">
</picture>

Siguiente: [Un navegador web, o Escritorio remoto](07-browser-and-remote-desktop.md).
