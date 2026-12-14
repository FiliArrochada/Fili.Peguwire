# Un navegador web, o Escritorio remoto

## Un navegador web

Cualquier navegador puede mostrar los terminales de su equipo, sin instalar nada. La página la sirve
la **pasarela web** de Peguwire en el equipo, que funciona mientras Peguwire esté abierto allí.

1. En el equipo, elija *Vincular › Dar acceso*, y luego *Conectar mediante › Web*. La pasarela
   escucha en el puerto 8822 salvo que lo cambie. Puede que el firewall del sistema pida dejarla pasar.
2. Elija *Añadir clave y mostrar código*. Los pasos indican qué dirección abrir, como
   `https://192.0.2.20:8822`.
3. En el navegador, abra esa dirección. El navegador avisa una vez sobre el certificado: acéptelo. El
   certificado es el de su propio equipo, creado por Peguwire.
4. Copie el código en el equipo y péguelo en *Acceder* en la página.

A través de un relé, abra en su lugar la dirección del relé (`https://relay.example.org`), sin aviso
de certificado, y pegue el código de la misma forma.

Un navegador no puede escanear, así que siempre recibe el código pegándolo.

## Escritorio remoto

Si ya se conecta a este equipo por Escritorio remoto desde otro equipo Windows, Peguwire puede viajar
dentro de esa conexión: sin puerto que abrir ni servidor que ejecutar. Necesita Windows en ambos y una
copia instalada de Peguwire (una compilación de desarrollo no tiene el complemento de Escritorio
remoto).

1. En el equipo *al* que se conecta, elija *Vincular › Dar acceso*, luego
   *Conectar mediante › Escritorio remoto*, y *Añadir clave y mostrar código*.
2. En el equipo *desde* el que se conecta, abra Peguwire y pegue el código en *Vincular › Acceder*.
3. Cierre allí Escritorio remoto y vuelva a abrirlo hacia el primer equipo, para que cargue el
   complemento de Peguwire.

Funciona mientras haya abierta una ventana de Escritorio remoto hacia ese equipo y Peguwire esté
abierto en ambos.

Siguiente: [Atajos y la paleta de comandos](08-shortcuts.md).
