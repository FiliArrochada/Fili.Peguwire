# O seu primeiro terminal

## Iniciar um

Escolha *Novo terminal* (o botão `>_` no topo, ou `Ctrl+Shift+T`). Escolha o que executar:

- **Shell**: a sua shell habitual. Para executar nela uma linha de comando, como `npm run dev`,
  escreva-a na caixa por baixo de Shell; deixe a caixa vazia para ter só a shell.
- **Agente**: um agente de programação, como o Claude Code ou o Codex, com as suas opções e uma
  primeira tarefa. A janela mostra a linha exata que vai executar. Veja
  [Iniciar um agente](03-agents.md#iniciar-um-agente).

Também pode indicar uma **Pasta** onde começar, um **Nome** (mostrado na barra lateral), a **Área de
trabalho** onde fica e, com vários computadores, o **Computador** onde corre. Escolha *Iniciar*.

*Executar como administrador* escreve `sudo` na nova shell (só sem comando por baixo de Shell). No
Windows, o sudo tem de ser ligado primeiro: *Definições › Sistema › Para programadores*, com o modo
*Em linha*.

## Feche o Peguwire. O seu terminal continua a correr.

É isto que torna o Peguwire diferente de uma aplicação de terminal comum. Os seus terminais correm no
Herdr Core, não na janela do Peguwire. Por isso:

- **Fechar um painel, um separador ou a janela** só deixa de mostrar o terminal. O programa continua.
- **Abrir o Peguwire de novo** mostra os mesmos terminais, a meio do que faziam, com o que
  escreveram entretanto.
- **Só *Terminar terminal…*** (no menu de um terminal, na barra lateral) para o programa. Pergunta
  primeiro, porque todos os outros dispositivos que mostram esse terminal também o perdem.

Experimente: inicie um terminal, execute algo demorado, feche o Peguwire e abra-o de novo.

## Quando um terminal termina

Um terminal cujo programa sai fica na barra lateral com a forma como terminou (*saiu com 0*,
*terminado à força*). O seu painel mostra o último ecrã. *Iniciar de novo* volta a executá-lo;
*Remover da lista…* tira-o da lista.

**Manter após perda** (no menu do terminal) pede ao Herdr Core que traga o terminal de volta como uma
shell nova se o próprio core parar, por exemplo depois de reiniciar o computador. O programa que
estava a correr não volta, só uma shell nova no seu lugar.

No **Linux**, os programas param quando termina a sessão em todos os sítios, a não ser que a sua
conta permaneça ativa: `loginctl enable-linger <o seu utilizador>`.

A seguir: [Agentes e os seus estados](03-agents.md).
