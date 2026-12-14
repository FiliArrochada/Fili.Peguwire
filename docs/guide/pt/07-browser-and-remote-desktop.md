# Um navegador, ou o Ambiente de Trabalho Remoto

## Um navegador

Qualquer navegador pode mostrar os terminais do seu computador, sem nada para instalar. A página é
servida pelo **gateway web** do Peguwire no computador, que corre enquanto o Peguwire lá estiver
aberto.

1. No computador, escolha *Emparelhar › Dar acesso*, e depois *Ligar através de › Web*. O gateway
   escuta na porta 8822, a não ser que a altere. A firewall do sistema pode pedir para o deixar
   passar.
2. Escolha *Adicionar chave e mostrar código*. Os passos dizem que endereço abrir, como
   `https://192.0.2.20:8822`.
3. No navegador, abra esse endereço. O navegador avisa uma vez sobre o certificado: aceite-o. O
   certificado é do seu próprio computador, criado pelo Peguwire.
4. Copie o código no computador e cole-o em *Aceder* na página.

Através de um relay, abra antes o endereço do relay (`https://relay.example.org`), sem aviso de
certificado, e cole o código da mesma forma.

Um navegador não consegue ler códigos QR, por isso recebe sempre o código colado.

## Ambiente de Trabalho Remoto

Quando já se liga a este computador pelo Ambiente de Trabalho Remoto a partir de outro computador
Windows, o Peguwire pode viajar dentro dessa ligação: sem porta para abrir e sem servidor para correr.
Precisa do Windows nos dois e de uma cópia instalada do Peguwire (uma versão de desenvolvimento não
tem o plug-in do Ambiente de Trabalho Remoto).

1. No computador *ao qual* se liga, escolha *Emparelhar › Dar acesso*, depois
   *Ligar através de › Ambiente de Trabalho Remoto*, e *Adicionar chave e mostrar código*.
2. No computador *a partir do qual* se liga, abra o Peguwire e cole o código em *Emparelhar ›
   Aceder*.
3. Feche lá o Ambiente de Trabalho Remoto e abra-o de novo para o primeiro computador, para que
   carregue o plug-in do Peguwire.

Funciona enquanto uma janela do Ambiente de Trabalho Remoto para esse computador estiver aberta, e o
Peguwire estiver aberto nos dois.

A seguir: [Atalhos e a paleta de comandos](08-shortcuts.md).
