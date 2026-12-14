# Chegar ao seu computador de qualquer lado

Fora de casa, o seu telemóvel está noutra rede e não consegue chegar ao endereço do seu computador na
sua rede Wi-Fi. Há duas formas de resolver isso.

## Uma VPN (a forma fácil)

Uma VPN como o **ZeroTier** ou o **Tailscale** põe os seus dispositivos numa só rede privada, estejam
onde estiverem.

1. Instale a mesma VPN no computador e no telemóvel, junte os dois à mesma rede, e deixe-a a correr.
2. No computador, escolha *Emparelhar › Dar acesso*, e em **Onde está o outro dispositivo?** escolha
   **Fora de casa**. O Peguwire preenche o endereço VPN do computador e diz que VPN encontrou.
3. Emparelhe como habitualmente: [Emparelhar um telemóvel](05-pair-a-phone.md).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-away-light.png">
  <img alt="Fora de casa: o endereço ZeroTier do computador vem preenchido" src="images/pair-away-dark.png">
</picture>

O Peguwire reconhece o ZeroTier, o Tailscale, o WireGuard, o NetBird, o Nebula e o Hamachi. Se o
computador não estiver em nenhum deles, *Fora de casa* diz o que é preciso em vez disso.

**Um telemóvel já emparelhado em casa** mantém o endereço de casa. Para o usar fora, emparelhe-o de
novo com *Fora de casa*, o que acrescenta o computador uma segunda vez com o seu endereço VPN.

**Se a ligação ficar pendurada pelo ZeroTier** (liga-se, mas não mostra nada), baixe o MTU do
adaptador ZeroTier do computador. No Windows, numa linha de comandos de administrador:

```
netsh interface ipv4 set subinterface "<ZeroTier adapter name>" mtu=1400 store=persistent
```

## Um relay

Um relay é um pequeno servidor que corre por sua conta, numa máquina a que os dois dispositivos
chegam (um VPS, ou um servidor em casa com uma porta reencaminhada). Tanto o computador como o
telemóvel só se ligam a ele, de saída, por isso nada fica aberto no computador. O relay passa bytes
cifrados que não consegue ler.

Configurar um exige um nome de domínio e um proxy reverso. Veja [Correr um relay](../../relay.md).
Depois:

1. No computador, escolha *Emparelhar › Dar acesso*, e depois *Ligar através de › Relay*.
2. Indique o endereço do relay (`https://relay.example.org`) e a chave do relay que definiu ao
   instalá-lo.
3. Emparelhe como habitualmente. O telemóvel chega ao computador através do relay a partir de
   qualquer lado, enquanto o Peguwire estiver aberto no computador.

## Outra forma: uma ligação

Um computador a que já chega com a sua própria configuração SSH (um jump host, o WSL, um script) pode
ser acrescentado sem emparelhar: *Definições › Ligações*, um nome, e um comando que corre a ligação
do Herdr Core, como `ssh box hc connect --session work`. Se o ssh pedir uma palavra-passe ou para
confiar num computador novo, o Peguwire mostra a pergunta e não guarda nenhuma cópia da sua resposta.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-connections-light.png">
  <img alt="Definições › Ligações" src="images/settings-connections-dark.png">
</picture>

A seguir: [Um navegador, ou o Ambiente de Trabalho Remoto](07-browser-and-remote-desktop.md).
