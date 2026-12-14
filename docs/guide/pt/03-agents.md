# Agentes e os seus estados

No Peguwire, um **agente** é qualquer terminal cujo programa reporta o seu estado ao Herdr Core, como
um agente de programação. O Peguwire mostra só o que o programa reporta. Nunca adivinha pelo que está
no ecrã, por isso um programa que não reporta não tem estado.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/main-tabs-light.png">
  <img alt="A lista Agentes da barra lateral agrupada por estado, e o estado de cada painel no seu título" src="images/main-tabs-dark.png">
</picture>

| Estado | Significa |
|---|---|
| **requer ação** `!` | O agente está à sua espera: uma pergunta, uma permissão, um início de sessão. |
| **a trabalhar** | Está ocupado. Aparece uma percentagem quando reporta o progresso. |
| **concluído** `✓` | Terminou a sua vez. |
| **inativo** | Está à espera, sem lhe pedir nada. |

Um ponto a seguir a um terminal quer dizer **por ler**: mudou desde a última vez que olhou para ele.

## Iniciar um agente

Em *Novo terminal*, escolha **Agente** e depois:

1. **O agente.** O Peguwire conhece 21 agentes. Os que encontra no computador escolhido aparecem
   primeiro; os restantes dizem *(não encontrado neste computador)*.
2. **Opções**, se as quiser: acrescentadas a seguir ao programa do agente tal como as escreve, como
   `--model opus`.
3. **Uma tarefa**, para a maioria dos agentes: o agente começa com ela como primeira mensagem e fica
   aberto. O Kimi Code, o Reasonix, o Goose, o Junie, o Hermes e o Cline começam sem tarefa (a caixa
   da tarefa fica desligada e diz porquê); escreva a tarefa no terminal deles.
4. Escolha uma **Pasta**, e *Iniciar*.

*Executa:* mostra a linha exata que a shell desse computador vai executar. Uma tarefa com mais de uma
linha, ou com caracteres que essa shell interpretaria (no Windows `"`, `%` e `!`), é primeiro escrita
em `.peguwire/task-<data>-<hora>.md` na pasta, e pede-se ao agente que leia esse ficheiro.
*Editar como comando* transforma a linha num comando que pode alterar à mão.

Numa pasta que ainda não conhece, um agente pode perguntar primeiro se deve confiar nela. Responda no
terminal dele; o Peguwire nunca responde por si.

Da próxima vez, *Novo terminal* abre com o agente, as opções e a pasta que usou por último nesse
computador.

### Modelos

Um **modelo** é um arranque que usa muitas vezes: um nome, o agente, as suas opções e
**instruções** permanentes. Escolha **+** ao lado da lista de modelos para criar um (parte do agente
e das opções já escolhidos), ou o lápis para editar o que está escolhido. Escolher um modelo preenche
o agente e as opções; as instruções são enviadas antes da sua tarefa.

Os modelos ficam guardados em todos os computadores a que se liga, por isso todos os seus
dispositivos os veem. Um modelo guardado enquanto um computador estava ausente chega lá da próxima vez
que o Peguwire se ligar aos dois, e um modelo apagado continua apagado.

## Onde aparecem os estados

- **A lista *Agentes*** no fundo da barra lateral agrupa todos os agentes, de todos os computadores,
  por estado. *Requer ação* aparece primeiro.
- **O título de cada painel** mostra o estado do seu terminal.
- **A barra de estado** conta os terminais, os agentes a trabalhar e os que requerem ação.
- **Todos os dispositivos emparelhados** mostram os mesmos estados, por isso o seu telemóvel mostra
  que agente precisa de si.

## Chegar ao que precisa de si

`Ctrl+Shift+N` (*Ir para o próximo que requer ação*) mostra o agente que está à sua espera há mais
tempo. Se nenhum estiver, o Peguwire diz *Nada requer ação.* `Ctrl+Shift+R` (*Marcar como lido*)
apaga o ponto de por ler.

Os agentes a trabalhar andam às voltas e os que requerem ação saltitam. Para manter todos os ícones
quietos, ponha *Definições › Geral › Animações* em *Desligadas*. *Como o sistema* segue a definição de
animações do seu sistema.

## Configurar o reporte: contexto, tokens e custo

O Claude Code, o Codex, o Gemini CLI, o Copilot CLI e o OpenCode podem dizer ao Peguwire mais do que
o seu estado: quão cheio está o contexto, os tokens e o custo de cada turno, e os seus limites de
utilização. Para isso, o Peguwire acrescenta alguns hooks às definições do próprio agente. Faça-o uma
vez por computador, num computador (não num telemóvel):

1. Abra *Definições › Agentes*. Cada computador lista os agentes que encontrou, com *não reporta*,
   *a reportar* ou *não encontrado neste computador*.
2. Escolha *Configurar…* ao lado de um agente. O Peguwire mostra a alteração exata que vai fazer a
   esse ficheiro, e onde guarda uma cópia do ficheiro tal como está agora. Confirme com *Configurar*.
3. Inicie esse agente de novo: os agentes leem as definições quando arrancam.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-agents-light.png">
  <img alt="Definições › Agentes: os agentes de um computador, cada um com o seu ficheiro de definições, o Claude Code ainda sem reportar e Configurar ao lado" src="images/settings-agents-dark.png">
</picture>

*Remover* devolve o ficheiro exatamente como estava. Estes botões atuam de imediato, não ao
*Guardar*. O Codex pede-lhe que reveja os novos hooks da próxima vez que arrancar: aceite-os lá. Se um
ficheiro estiver numa forma que o Peguwire teria de reescrever, recusa e diz porquê; nesse caso,
configure os hooks à mão.

Um agente configurado por um Peguwire mais antigo mostra *a reportar; uma atualização acrescenta mais*
e um botão *Atualizar…*. Mostra a alteração primeiro, tal como ao configurar, e *Remover* continua a
devolver o ficheiro exatamente como estava. Depois de atualizar, escolha *Atualizar…* para o Claude
Code e o Gemini CLI e inicie-os de novo, para ver quando um [pode estar preso](#pode-estar-preso).

## O que um agente reporta

Quando um agente reporta, vê:

- **Na lista *Agentes***, uma barra fina por baixo dele mostra quão cheio está o contexto.
- **No título do seu painel**, uma linha como *contexto 42 % · 84k tokens por pedido · último turno
  US$0.09 · compactado 2 vezes*. Cada pedido envia de novo a conversa inteira, por isso os *tokens
  por pedido* crescem à medida que a sessão avança.
- **Detalhes do agente**: clique nessa linha, ou escolha *Detalhes do agente* no menu do terminal.
  Lista o modelo, o contexto, os tokens, o custo, as compactações, cada limite de utilização com a
  hora em que é reposto, e o último reporte.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-details-light.png">
  <img alt="Detalhes do agente por cima dos painéis: o modelo, o contexto, os tokens, o custo, os turnos, as compactações e dois limites de utilização em barras" src="images/agent-details-dark.png">
</picture>

Nem todos os agentes reportam tudo: só o Claude Code e o Codex reportam limites de utilização, por
exemplo. O que não é reportado fica de fora, nunca aparece como zero.

### Limites de utilização

A barra de estado só avisa sobre o limite de utilização de um agente quando isso importa:

- uma janela de limite está usada a 80 % ou mais, como *claude 5 h 84 % · faltam 1h12m*;
- ao ritmo que leva, uma janela vai encher antes de ser reposta, como *claude 5 h 62 % · cheio ≈
  15:40*;
- o agente parou no seu limite, como *claude limitado · até 15:00*.

Clique no aviso para ver os detalhes desse agente. Quando um limite é reposto, a janela diz-lho num
aviso.

## Notificações

O Peguwire pode avisá-lo através do sistema quando um agente passa a precisar de si, ou quando um
limite de utilização é reposto, enquanto a janela não está à frente. Ligue isto em *Definições ›
Geral › Notificações*: *Quando um agente precisa de mim ou um limite de utilização é reposto*. Vem
desligado num computador (Windows e Linux) e ligado num telemóvel.

Cada agente tem a sua própria notificação. Clicar nela abre o terminal desse agente, e ela desaparece
assim que responder ao agente, aqui ou noutro dispositivo.

No Android, *Continuar em segundo plano* mantém a ligação aberta enquanto o Peguwire não está à
vista, para que as notificações continuem a chegar. O Android mostra então um aviso seu, e pede uma
vez para deixar o Peguwire fora da otimização da bateria. Alguns telemóveis (Honor, Huawei, Xiaomi)
também precisam que o Peguwire tenha autorização para correr em segundo plano nas suas próprias
definições de bateria ou de arranque de aplicações.

## Recomeçar

Uma sessão longa custa mais a cada pedido, porque cada pedido envia de novo a conversa inteira.
*Recomeçar com passagem de testemunho…*, no menu do terminal, inicia de novo o mesmo agente com um
resumo curto em vez disso. Está disponível para um agente que reporta, entre turnos.

1. O Peguwire mostra, palavra por palavra, o que vai escrever: um pedido ao agente para escrever um
   ficheiro de passagem de testemunho (`.peguwire/handoff-<data>-<hora>.md`, na pasta dele), o
   comando que inicia o agente num novo terminal, e o pedido para ler esse ficheiro. Escolha
   *Recomeçar*.
2. Quando o agente tiver escrito o ficheiro, um novo terminal inicia o mesmo agente nessa pasta e
   pede-lhe que leia o ficheiro.

O novo terminal ocupa o lugar do antigo no painel. Assim que o novo agente estiver de pé e lhe tiver
sido pedido que leia o ficheiro, o agente antigo é terminado; fica na lista, terminado, até o remover.
Se o novo agente não arrancar a tempo, o antigo continua a correr e o novo pede-lhe que lhe indique o
ficheiro. O Peguwire nunca lê a passagem de testemunho. Se o agente não escreveu o ficheiro, nada é
iniciado, e a resposta dele está no seu terminal.

A partir de 50 % de contexto, ou depois de uma compactação, o título do painel pode oferecer o mesmo
como botão, como *↻ ≈ 20.6k*: mais ou menos o que o primeiro pedido de uma sessão nova enviaria. Só
aparece quando recomeçar compensa em cerca de 20 pedidos; a dica diz ao fim de quantos.

## Comparações de agentes

O botão do gráfico ao lado do título *Agentes* da barra lateral, ou *Comparar agentes* na paleta de
comandos, abre **Comparações de agentes**. Compara as sessões de agentes que este dispositivo viu, nos
últimos 7, 30 ou 90 dias ou desde sempre, para um computador ou para todos. Os separadores:

- **Recomeços**: o que cada pedido levava antes e depois de recomeçar.
- **Agentes**, **Modelos** e **Projetos**: turnos por sessão, tempo por turno, tokens por pedido,
  compactações e paragens por limite a cada 100 turnos, e custo por turno.
- **Conselhos**: como correram os conselhos do próprio Peguwire (abaixo).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-comparisons-light.png">
  <img alt="Comparações de agentes no separador Agentes: três agentes com as sessões, os turnos, o tempo por turno, os tokens por pedido, as compactações e o custo por turno, um deles com poucas sessões" src="images/agent-comparisons-dark.png">
</picture>

Cada número é a mediana das sessões que conta. Com menos de cinco, diz *poucas*, e um X marca o que
um agente não reporta. Os projetos neste computador ficam com o nome da sua pasta; mude o nome de
qualquer projeto neste dispositivo com o lápis. Os números dizem o que foi medido, nunca porquê. Uma
página no navegador não guarda histórico entre visitas, por isso abra isto num computador ou num
telemóvel.

## Dois agentes numa só pasta

Quando dois agentes no mesmo computador trabalham na mesma árvore de trabalho (a mesma pasta de
repositório, seja onde for que nela começaram), as linhas e os títulos dos painéis deles mostram uma
marca de pasta. Aponte para ela: *Partilha a pasta de trabalho com …: as edições de um podem
sobrescrever as do outro.* Enquanto os dois trabalham ao mesmo tempo, a marca ganha a cor de aviso, e
a janela di-lo uma vez. Agentes em worktrees ou clones separados não são marcados.

## Pode estar preso

Quando a mesma chamada de ferramenta de um agente a trabalhar (o mesmo comando, o mesmo ficheiro)
falha três vezes ou mais num turno, a linha e o título do painel dele mostram uma marca discreta:
*Pode estar preso: a mesma chamada de ferramenta falhou 4 vezes neste turno.* A janela di-lo uma vez.
Diz "pode": tentar de novo pode estar certo. Isto funciona para o Claude Code, e para o Gemini CLI só
quando é a própria ferramenta que falha; os dois precisam primeiro de *Atualizar…* em *Definições ›
Agentes*.

## O registo de conselhos do Peguwire

Para *recomeçar*, *pode estar preso* e dois agentes numa só pasta, o Peguwire anota neste
dispositivo quantas vezes cada um apareceu, se agiu em conformidade (abriu esse terminal, ou
recomeçou) e como correu a sessão depois. O separador *Conselhos* das Comparações de agentes mostra-o,
com o que foi seguido ao lado do que não foi. Não são grupos comparáveis: a decisão de quando
agir foi sua. O registo guarda só números e identificadores, nunca um pedido, um caminho ou um
nome. *Limpar o registo de conselhos*, em *Definições › Agentes*, apaga-o.

## A pastagem

A pastagem mostra cada agente como uma ovelha, em vez dos painéis: uma quinta por computador, uma
divisão por área de trabalho e um campo aberto para os agentes sem área de trabalho. A quinta de um
computador remoto fica do outro lado de uma ponte que diz como se chega lá. Uma ovelha à espera de uma
resposta ou de uma permissão tem uma etiqueta que o diz.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pasture-light.png">
  <img alt="A pastagem no lugar dos painéis: a quinta deste computador, com um cercado para o espaço de trabalho 1 e outro para os terminais sem espaço de trabalho, cada ovelha com o estado do seu terminal" src="images/pasture-dark.png">
</picture>

- **Alterne** com o botão da ovelha no topo da janela, *Mostrar a pastagem* na paleta de comandos, ou
  `Ctrl+Shift+H`. *Voltar aos terminais*, `Ctrl+Shift+H` outra vez ou Escape (o botão de voltar atrás
  num telemóvel) regressam aos painéis, tal como abrir qualquer terminal.
- **Clique numa ovelha** para ver o seu cartão: o que perguntou, *Abrir terminal* e *Ler pedido
  completo*. *Voltar* no leitor regressa à mesma divisão.
- **Pedidos** lista as sessões à sua espera; **Procurar sessões** procura em todas as quintas.
- **Um computador cuja ligação caiu** mantém as últimas ovelhas que se conheciam, sob nevoeiro, com
  *Voltar a ligar*; nada lá abre até ele voltar.
- **As suas definições** estão em *Definições › Geral › Pastagem*, num computador: as estações do
  ano, a camisa do pastor, o balido, *Sossego*, e *Abrir na pastagem quando o Peguwire inicia*.

A seguir: [Áreas de trabalho, painéis e separadores](04-workspaces-panes-tabs.md).
