# Emparelhar um telemóvel

Emparelhar deixa o seu telemóvel (ou outro computador, ou um navegador) mostrar os terminais deste
computador. O computador **dá acesso**, o telemóvel **acede**. Cada ecrã diz o que fazer no outro.

Precisa de:

- O Peguwire nos dois.
- O telemóvel na mesma rede Wi-Fi que o computador. Fora de casa, veja
  [Chegar ao seu computador de qualquer lado](06-from-anywhere.md).

## No computador: Dar acesso

1. Escolha **Emparelhar**: o botão de ligação com um + ao lado de *Computadores*, no topo da barra
   lateral, ou *Emparelhar…* na paleta de comandos (`Ctrl+Shift+P`).
2. Fique em **Dar acesso**. Indique o **Nome do dispositivo**, como *Telemóvel*.
3. Em **Onde está o outro dispositivo?**, deixe **Nesta rede**. O endereço vem preenchido. Se o
   computador tiver vários, *Endereços deste computador* lista-os: clique num para o usar.
4. Leia a nota por baixo do endereço (abaixo) e depois escolha **Adicionar chave e mostrar código**.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-give-light.png">
  <img alt="Dar acesso: o nome do dispositivo, onde está o dispositivo, e o endereço" src="images/pair-give-dark.png">
</picture>

O Peguwire mostra um código QR, o mesmo código em texto com *Copiar o código*, e passos numerados
para o telemóvel. Por baixo diz *À espera que Telemóvel se ligue…*.

### A nota por baixo do endereço

Antes de criar um código, o Peguwire diz em que rede está o endereço, como *192.168.1.20 está em
Wi-Fi, uma rede privada.* No Windows também lê a Firewall do Windows, e avisa quando o telemóvel não
conseguiria passar:

- **Uma rede pública.** O Windows não deixa entrar SSH a partir de uma rede que considera pública.
  Torne-a uma rede privada nas definições de rede do Windows, ou escolha um endereço noutra rede.
- **A firewall não deixa entrar SSH** a partir dessa rede: autorize o *OpenSSH Server* na Firewall do
  Windows para essa rede, ou escolha outro endereço.

Um endereço que não é deste computador serve para uma porta reencaminhada, desde que vá dar aqui. A
janela também avisa quando as próprias definições do servidor SSH (*DenyUsers*, *AllowUsers*,
*AllowGroups* no seu `sshd_config`) recusariam a sua conta, e diz o que alterar.

### Enquanto o código espera (Windows)

Por baixo do código, o Peguwire diz o que o servidor SSH do computador viu: o telemóvel *chegou* a
ele, *entrou* e está a abrir o Herdr Core, a chave dele *não foi aceite* (crie um novo código), ou
pediu uma conta que este computador não tem (o código pode ser de outro computador). Ao fim de 20
segundos sem nada, diz *Ainda nada chegou ao servidor SSH deste computador*: a ligação para antes de
chegar aqui, por isso verifique o endereço e a porta, se os dois dispositivos estão na mesma rede, e a
Firewall do Windows.

## No telemóvel

1. Abra o Peguwire.
2. Aponte a câmara do telemóvel para o código QR e abra a ligação que ela oferece. Ou copie o código e
   cole-o em *Emparelhar › Aceder*.
3. Escolha **Emparelhar**.

O Peguwire liga-se uma vez antes de guardar o computador, e depois mostra os terminais do computador.

### Quando Emparelhar não consegue ligar

Se essa primeira ligação falhar, o telemóvel diz o que aconteceu e o que verificar, como *O servidor
SSH do computador está a funcionar?* *O que foi tentado* lista cada passo, *feito*, *falhou* ou *não
tentado*: encontrar o computador, chegar a ele, confirmar que é o computador certo, ser autorizado a
entrar, abrir os seus terminais. Depois:

- **Tentar de novo** depois de corrigir o problema.
- **Copiar detalhes para pedir ajuda** copia um resumo simples, sem a sua conta, chave ou token, para
  colar onde pedir ajuda.
- **Guardar mesmo assim** guarda o computador sem ligar, para um que sabe que está só a dormir. O
  Peguwire tenta chegar a ele sempre que arranca. Pergunta mais uma vez antes: escolha *Guardar*.

## Feito: o computador di-lo

Assim que o telemóvel se liga, a janela do computador muda para **Telemóvel está emparelhado**.
Escolha *Concluído*.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-arrived-light.png">
  <img alt="Telemóvel está emparelhado" src="images/pair-arrived-dark.png">
</picture>

O telemóvel precisa desta versão do Peguwire para o computador o ver chegar. Com uma mais antiga, o
código fica no ecrã até escolher *Concluído*.

## Guarde o código só para si

Quem tiver o código chega a estes terminais até desemparelhar o dispositivo. Feche a janela assim que
o telemóvel estiver emparelhado. Nunca leia nem cole um código que alguém lhe tenha enviado: só um
mostrado no seu próprio computador.

## Desemparelhar

- **No computador:** *Emparelhar › Dar acesso* lista os *Dispositivos emparelhados*. *Desemparelhar*
  remove um, e ele deixa de se conseguir ligar.
- **No telemóvel:** *Emparelhar › Aceder* lista os *Computadores*. *Esquecer* remove um do telemóvel.

## Permitir que os terminais de um computador alcancem outro

Um computador que se juntou a outro da mesma forma também o lista em *Emparelhar › Aceder*, com
*Permitir que os terminais deste computador o alcancem*. O Peguwire diz primeiro o que isso permite:
cada terminal deste computador, e cada agente a correr num deles, passa a poder ler, escrever e
iniciar terminais no outro enquanto estiver acessível. Faça-o apenas com os seus próprios
computadores. *Deixar de permitir* volta atrás; os terminais do outro computador continuam a correr.
Se a ligação cair, volta sozinha assim que o outro computador estiver de novo acessível.

## Como se liga

Por predefinição, o telemóvel chega ao computador pelo **servidor SSH** do computador. O telemóvel
recebe uma chave própria, que só pode abrir a ligação do Herdr Core: sem shell, sem ficheiros. Se o
computador não tiver servidor SSH, ou se assim o preferir, pode ligar-se pelo **gateway web** do
Peguwire, ou por um **relay** (*Ligar através de*, quando o computador oferece mais de uma forma).
*Saber mais*, na janela, explica a forma em uso.

Numa conta de administrador do Windows, o Windows pede permissão uma vez quando a chave é adicionada,
e outra vez quando é removida. Um dispositivo emparelhado com a conta de um administrador antes do
Peguwire 0.4.1 tem de ser emparelhado de novo: escolha *Desemparelhar* para ele em *Dar acesso*, e
depois emparelhe-o como acima.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-get-light.png">
  <img alt="Aceder, no telemóvel: os passos para o computador e a caixa do código" src="images/pair-get-dark.png">
</picture>

Alguma coisa não funciona? Veja [Quando algo não funciona](09-troubleshooting.md#emparelhamento).

A seguir: [Chegar ao seu computador de qualquer lado](06-from-anywhere.md).
