# Installer

Peguwire est une fenêtre sur **Herdr Core** (`hc`), un programme à part qui fait tourner vos
terminaux et les garde en vie. Installez d’abord Herdr Core, sur chaque ordinateur dont vous voulez
voir les terminaux. Peguwire ne l’installe ni ne le met jamais à jour à votre place.

## 1. Herdr Core

Suivez les instructions de la [page de Herdr Core](https://github.com/herdrdev/herdr-core). Herdr Core
se met à jour tout seul (`hc update`).

Si Peguwire ne trouve pas Herdr Core, il affiche *Herdr Core introuvable*. *Instructions
d’installation* ouvre cette même page. Si `hc` est installé à un endroit où Peguwire ne cherche pas,
choisissez *Choisir hc…* et sélectionnez-le.

## 2. Peguwire

**Windows.** Lancez `Peguwire-win-Setup.exe` depuis la version publiée. Il s’installe pour votre
seul compte, sans demande d’administrateur. Un zip portable est aussi disponible.

**Linux.** Téléchargez l’AppImage depuis la version publiée, rendez-la exécutable et lancez-la. Elle
a besoin de FUSE : `fuse3` (présent sur tout bureau complet) et `libfuse2` (`libfuse2t64` sur
Debian 13 et Ubuntu 24.04).

**Android.** L’application n’est pas encore dans une boutique. Téléchargez
`Peguwire-android-arm64.apk` depuis la [version publiée](https://github.com/FiliArrochada/Fili.Peguwire/releases)
et installez-la, puis [associez le téléphone](05-pair-a-phone.md) à votre ordinateur.

**Un navigateur web** n’a besoin de rien d’installé. Voir [Un navigateur web](07-browser-and-remote-desktop.md).

## Mises à jour

Sous Windows et Linux, Peguwire cherche une nouvelle version au démarrage, et *Redémarrer pour mettre
à jour* apparaît quand elle est prête. Désactivez cela dans *Paramètres › Général › Mises à jour*,
ou vérifiez à tout moment avec *Chercher des mises à jour* dans la palette de commandes. Cela met à
jour Peguwire seulement, jamais Herdr Core.

Suite : [Votre premier terminal](02-first-terminal.md).
