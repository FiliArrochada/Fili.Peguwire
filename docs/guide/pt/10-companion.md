# O companheiro

O **companheiro** é um painel ao lado dos seus terminais que lhe diz o que os seus agentes têm feito.
Funciona sem nenhum modelo de IA. Se quiser perguntar por palavras suas, dê-lhe um *cérebro*: o Claude
Code, um servidor de modelos seu, ou um fornecedor para o qual tenha uma chave.

Pode sugerir, nunca agir. Não escreve num terminal, não inicia um agente nem aprova nada sem o seu
clique. Por enquanto, só existe em computadores.

Abra-o com o botão do pastor no topo da janela, ou com `Ctrl+Shift+K`. Uma marca no botão quer dizer
que aconteceu alguma coisa desde a última vez que viu.

## Perguntar com os botões

Estas respostas vêm do que o Peguwire já sabe. Nada é enviado para lado nenhum, e não custam nada:

- **Quem precisa de mim?**: os terminais à sua espera, e há quanto tempo.
- **O que terminou?**: os turnos e os terminais que acabaram desde a última vez que viu.
- **Há conselhos?**: o que o Peguwire sugere, como [recomeçar](03-agents.md#recomeçar).
- **Utilização e reposições**: os limites de utilização que estão cheios ou foram repostos.
- **O que aconteceu enquanto estive fora?**: tudo isso, em resumo.

## Escolher um cérebro

Para escrever perguntas suas, escolha *Definições do companheiro* no painel, ou abra *Definições ›
Companheiro*. As alterações aí têm efeito imediato, sem *Guardar*.

| Cérebro | O que precisa | Quem recebe as suas palavras | Custo |
|---|---|---|---|
| **Peguwire (sem modelo)** | Nada | Ninguém | Nenhum |
| **Claude Code** | O Claude Code instalado e com sessão iniciada | A Anthropic | O seu próprio plano |
| **O seu servidor de modelos** | Um servidor compatível com OpenAI, o seu endereço (terminado em `/v1`) e um modelo | Esse servidor | Depende do servidor |
| **O seu fornecedor (a sua chave)** | O endereço https de um fornecedor compatível com OpenAI, um modelo e a sua chave | Esse fornecedor | Cobrado na sua chave |

1. **Configure-o.** Para o Claude Code, escolha *Testar o Claude Code antes de o oferecer*: uma
   verificação de segurança que gasta um turno do seu plano. Para os outros dois, preencha as caixas e
   escolha *Usar este servidor* ou *Usar este fornecedor*.
2. **Escolha-o** na lista do topo. A página diz então para onde vão as suas palavras e quanto custa.
3. **Assinale *Permitir que o companheiro envie para …***. Até lá, nada é enviado.

**Inicie o seu servidor de modelos antes de perguntar.** Um servidor acabado de iniciar carrega
primeiro o modelo, e a primeira pergunta pode esgotar o tempo. Envie-lhe um pedido qualquer para
carregar o modelo, ou pergunte de novo um minuto depois.

As chaves gratuitas de um fornecedor são muitas vezes lentas: 10 a 30 segundos por resposta.

## O que um cérebro pode ver

- **A sua pergunta**, e as suas três últimas perguntas desta conversa com as respostas.
- **O que o Peguwire mostra sobre os seus agentes**: estados, tempos de espera, conselhos e limites de
  utilização, com os nomes que deu aos terminais, ou então "terminal 35". Um nome que um agente deu a
  um terminal nunca é enviado; quando o usa, o Peguwire diz ao cérebro de que terminal se trata, e as
  respostas mostram o nome ao lado de "terminal 35".
- **As suas notas e as sessões passadas dos seus agentes**, só se permitir nas definições que sejam
  pedidas, e mesmo assim só as que estiverem num cartão em que escolha *Partilhar estes*.

Nunca vê o que os seus terminais mostram. Para manter tudo neste computador, assinale *Só local*.

## Quando sugere alguma coisa

- **Iniciar um agente** abre *Novo terminal* já preenchido. Nada corre até premir *Iniciar*.
- **Uma resposta para um agente** é-lhe mostrada palavra por palavra. *Responder no terminal* leva-o
  até lá, e é você que a escreve.

*Parar* no painel, ou `Ctrl+Shift+.` em qualquer lado, termina a resposta e retira as sugestões. Os
seus terminais não são tocados.

## Falar com ele

No Windows e no Linux, prima o botão do microfone ou `Ctrl+Shift+M` e diga uma das perguntas dos botões, *sim*,
*não* ou *parar*. Com um toque no botão, ouve até acabar de falar; ou mantenha-o premido enquanto fala.
Só entende essas frases. Para tudo o resto, escreva.

Um *não* dito em voz alta recusa o cartão que está no ecrã. Um *sim* não aprova nada: prima o botão do
cartão.

Se o Windows não reconhecer o seu idioma, como acontece com o português europeu, ou no Linux, que não
tem reconhecimento de voz próprio, o painel propõe
transferir a entrada por voz (190 MB). Funciona no seu computador, e o que disser nunca é guardado nem
enviado. Uma frase que não entenda não faz nada: repita-a ou use os botões.

**Para que ele fale**, assinale *Dizer em voz alta* nas definições. Lê os alertas enquanto o Peguwire
não está à frente, e as suas sugestões quando abrem. Funciona no Windows e no Linux, com uma voz que o
seu sistema tenha para o idioma da aplicação.

## Notas e conversas

*Notas*, no painel, guarda notas curtas que escreve ou copia de uma resposta. As conversas e as notas
ficam neste computador, na pasta que a página de definições indica.

- **Exportar uma cópia legível…** guarda-as num ficheiro. Não está encriptado.
- **Apagar todas as conversas e notas…** remove-as deste computador. O que já enviou a um fornecedor
  fica com esse fornecedor.

**Desinstalar o Peguwire** deixa-as no computador. Para as remover também, use primeiro *Apagar todas as
conversas e notas…*.

Voltar ao [guia](README.md).
