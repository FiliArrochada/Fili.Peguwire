# Instalar

O Peguwire é uma janela para o **Herdr Core** (`hc`), um programa à parte que corre os seus
terminais e os mantém vivos. Instale primeiro o Herdr Core, em cada computador cujos terminais quer
ver. O Peguwire nunca o instala nem o atualiza por si.

## 1. Herdr Core

Siga as instruções na [página do Herdr Core](https://github.com/herdrdev/herdr-core). O Herdr Core
atualiza-se a si próprio (`hc update`).

Se o Peguwire não encontrar o Herdr Core, diz *Herdr Core não encontrado*. *Instruções de
instalação* abre essa mesma página. Se o `hc` estiver instalado num sítio onde o Peguwire não
procura, escolha *Escolher o hc…* e indique-o.

## 2. Peguwire

**Windows.** Execute `Peguwire-win-Setup.exe` a partir da versão publicada. Instala só para a sua
conta, sem pedir permissões de administrador. Também há lá um zip portátil.

**Linux.** Descarregue o AppImage da versão publicada, torne-o executável e execute-o. Precisa de
FUSE: `fuse3` (presente em qualquer ambiente de trabalho completo) e `libfuse2` (`libfuse2t64` no
Debian 13 e no Ubuntu 24.04).

**Android.** A aplicação ainda não está numa loja. Descarregue `Peguwire-android-arm64.apk` da
[versão publicada](https://github.com/FiliArrochada/Fili.Peguwire/releases) e instale-o, depois
[emparelhe o telemóvel](05-pair-a-phone.md) com o seu computador.

**Um navegador** não precisa de nada instalado. Veja [Um navegador](07-browser-and-remote-desktop.md).

## Atualizações

No Windows e no Linux, o Peguwire procura uma nova versão quando arranca, e aparece *Reiniciar para
atualizar* quando houver uma pronta. Desligue isto em *Definições › Geral › Atualizações*, ou procure
quando quiser com *Procurar atualizações* na paleta de comandos. Isto atualiza só o Peguwire, nunca o
Herdr Core.

A seguir: [O seu primeiro terminal](02-first-terminal.md).
