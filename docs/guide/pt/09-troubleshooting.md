# Quando algo não funciona

Procure o que o Peguwire diz, ou o que vê.

## Arranque

**Herdr Core não encontrado.** O Herdr Core não está instalado, ou não está onde o Peguwire procura.
Instale-o ([Instalar](01-install.md)), ou escolha *Escolher o hc…* e indique o programa `hc`.

**À espera do Herdr Core.** O Peguwire está à espera que o core responda. A nota por baixo diz o que
falta.

**Herdr Core parado.** O core neste computador não está a correr. A ligação volta sozinha quando ele
voltar a correr. Os terminais com *Manter após perda* regressam como shells novas.

**Core incompatível.** O Herdr Core e o Peguwire não falam a mesma versão. Atualize o mais antigo
(`hc update`, ou *Procurar atualizações*), e depois *Tentar de novo*.

**O Herdr Core está a correr como administrador (Windows).** O core foi iniciado como administrador,
por um início de sessão SSH ou por um terminal elevado, e o Windows não deixa a janela do Peguwire
chegar a ele. Escolha *Reiniciar o Herdr Core aqui* e confirme: o Windows pede permissão uma vez, e o
core volta a iniciar para esta janela.

**Os meus terminais desapareceram depois de terminar a sessão (Linux).** Os programas param quando
termina o seu último início de sessão, a não ser que a sua conta permaneça ativa:
`loginctl enable-linger <o seu utilizador>`. O mesmo vale para um core iniciado por SSH: para quando
essa sessão termina, a não ser que a sua conta permaneça ativa.

**O AppImage para com uma mensagem sobre FUSE (Linux).** Um AppImage precisa do `fusermount` do FUSE,
que uma instalação mínima não tem. Instale o pacote `fuse3` do seu sistema e inicie o Peguwire de
novo.

## Emparelhamento

**O código não funciona: "Isso não é um código de emparelhamento".** Copie-o todo, de
`peguwire-pair` até ao fim.

**Nenhum servidor SSH responde nesta máquina.** Emparelhar por SSH precisa do servidor SSH do
computador. No Windows, adicione a funcionalidade opcional *OpenSSH Server* e inicie o serviço
`sshd`. No Linux, instale e inicie o `openssh-server`. Ou emparelhe antes pelo gateway web
(*Ligar através de › Web*).

**O Windows não deu autorização, por isso nada foi alterado.** Numa conta de administrador, o
Windows pergunta antes de adicionar a chave. Escolha *Adicionar chave e mostrar código* outra vez e
autorize.

**O computador nunca diz que o dispositivo está emparelhado.** O dispositivo também precisa desta
versão do Peguwire. Veja no próprio dispositivo: se mostra os terminais do computador, está
emparelhado. Escolha *Concluído*.

**A nota por baixo do endereço avisa sobre uma rede pública ou a firewall (Windows).** O Windows não
deixa entrar SSH a partir de uma rede que considera pública, e a Firewall do Windows pode não o
deixar entrar a partir de outras. Torne a rede privada em *Definições › Rede e Internet › Wi-Fi ›
(a sua rede) › Tipo de perfil de rede*, autorize o *OpenSSH Server* na Firewall do Windows, ou
escolha outro dos *Endereços deste computador*.

**"Ainda nada chegou ao servidor SSH deste computador."** O código esperou 20 segundos e nenhuma
ligação chegou até ao servidor SSH. Verifique o endereço e a porta, se os dois dispositivos estão na
mesma rede, e a Firewall do Windows. Se disser que a chave do dispositivo *não foi aceite*, crie um
novo código.

**Emparelhar, no dispositivo, diz que não conseguiu ligar.** Indica o passo que falhou e o que
verificar; *O que foi tentado* lista todos os passos. Corrija isso e escolha *Tentar de novo*.
*Copiar detalhes para pedir ajuda* copia um resumo, sem a sua conta, chave ou token, para quem o
ajudar. Para um computador que sabe que está só a dormir, *Guardar mesmo assim* guarda-o sem ligar.

**"… deixou entrar este dispositivo, mas os terminais dele não abriram."** O dispositivo chegou ao
computador, mas o Herdr Core não abriu lá. O Herdr Core está instalado nele? Abra o Peguwire nesse
computador: ele diz o que falta.

## Ligar a partir de um telemóvel ou de outro dispositivo

O Peguwire diz porque não consegue chegar ao computador, e depois espera que escolha *Voltar a
ligar* (um telemóvel também tenta mais uma vez quando abre o Peguwire de novo):

**"… não respondeu em …"** O dispositivo não consegue chegar ao computador nesse endereço. Está numa
rede que chega ao computador (a mesma rede Wi-Fi, ou a mesma VPN, a correr)? O computador está
ligado e acordado, e não a dormir? Fora de casa, o endereço de casa não funciona: veja
[Chegar ao seu computador de qualquer lado](06-from-anywhere.md).

No Windows, veja como o Windows vê a rede: o *OpenSSH Server* só deixa entrar dispositivos numa rede
**Privada**, e o Windows pode marcar a sua rede Wi-Fi de casa como **Pública**, por vezes depois de
voltar a ligar-se. O dispositivo deixa então de conseguir chegar ao computador, mesmo que o computador
consiga chegar ao dispositivo. Ponha a rede como Privada em *Definições › Rede e Internet › Wi-Fi ›
(a sua rede) › Tipo de perfil de rede*, e depois escolha *Voltar a ligar* no dispositivo.

**"… respondeu em …, mas nada aceitou a ligação".** O computador está lá, mas nada está à escuta. Por
SSH: o servidor SSH está a funcionar? Pelo gateway web: o Peguwire está aberto no computador? O
gateway só corre enquanto estiver.

**"Este dispositivo não encontra … na sua rede".** O dispositivo não consegue encontrar o nome do
computador. Emparelhe de novo a partir do computador, com o endereço IP dele como endereço.

**"… já não aceita a chave deste dispositivo: foi desemparelhado lá".** O computador desemparelhou
este dispositivo. Emparelhe de novo.

**"… respondeu com uma chave de servidor diferente da do emparelhamento".** O computador foi
reinstalado, ou outra coisa responde no endereço dele. Se o reinstalou, emparelhe de novo.

**"O comando chegou a …, mas o auxiliar do Peguwire não foi encontrado lá."** O dispositivo foi
emparelhado com a conta de um administrador do Windows antes do Peguwire 0.4.1, e o acesso dele aponta
para o sítio antigo do auxiliar. Atualize o Peguwire nesse computador e abra-o uma vez, depois escolha
*Desemparelhar* para o dispositivo em *Dar acesso* e emparelhe-o de novo.

**"O comando chegou a …, mas o hc não foi encontrado lá."** O Herdr Core já não está onde estava
quando o dispositivo foi emparelhado. Se mudou de sítio, emparelhe o dispositivo de novo a partir
desse computador.

**Liga-se, mas não mostra nada (por uma VPN).** Os pacotes da VPN podem ser grandes demais para o
caminho. Baixe o MTU do adaptador VPN do computador: veja a nota sobre o ZeroTier em
[Chegar ao seu computador de qualquer lado](06-from-anywhere.md).

**A ligação perdeu-se.** Os terminais continuam a correr, a menos que o core do computador também
tenha parado: a partir do dispositivo, os dois casos parecem iguais. Escolha *Voltar a ligar*. Se o
core tinha parado, voltar a ligar inicia-o.

## Terminais

**"… não está ligado" num painel.** O computador do terminal não está ligado neste momento. O painel
volta quando estiver.

**"… terminou: …".** O programa saiu. *Iniciar de novo* no menu do terminal volta a executá-lo.

***Iniciar de novo* está a cinzento para um agente.** O agente nunca disse ao Peguwire em que sessão
estava, por isso iniciá-lo de novo começaria uma sessão nova em vez de continuar a que terminou; a
dica do item di-lo. Configure o reporte para esse agente (Definições › Agentes) para que a próxima
sessão fique registada, e desta vez inicie o agente por si.

**Um agente não mostra estado.** O Peguwire mostra só o que um programa reporta ao Herdr Core. Um
programa que não reporta não tem estado ([Agentes](03-agents.md)).

**Uma mensagem passou depressa demais.** *Mensagens recentes…* na paleta de comandos lista as
últimas.

## Pedir ajuda

O Peguwire guarda um pequeno registo de avisos, e de como correram os emparelhamentos e as ligações,
durante uma semana. Nunca guarda o que os seus terminais mostram, as suas chaves nem os seus tokens. Em
*Definições › Geral › Registo*:

- **Manter um registo detalhado** regista mais, de imediato, sem reiniciar. Ligue-o enquanto algo
  corre mal, e depois desligue-o outra vez.
- **Abrir a pasta do registo** mostra os ficheiros do registo.
- **Copiar diagnóstico** copia a versão, os seus computadores com os respetivos endereços e as
  últimas linhas do registo, para colar onde pedir ajuda. Sem conta, chave nem token.
