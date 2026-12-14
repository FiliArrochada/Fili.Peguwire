# Espaces de travail, volets et onglets

- Un **espace de travail** est un groupe de terminaux avec une disposition, par exemple un par projet.
- Un **volet** est une zone de la fenêtre qui affiche un terminal.
- Un volet peut contenir plusieurs terminaux sous forme d’**onglets**.

La disposition est gardée dans Herdr Core : un autre Peguwire qui affiche le même ordinateur affiche
les mêmes espaces de travail, volets et onglets.

## Espaces de travail

*Nouvel espace de travail* (le dossier avec un + en haut de la barre latérale, ou le + propre à un
ordinateur quand vous en avez plusieurs) en ajoute un. Le menu de chaque espace de travail (`⋮`)
permet de le renommer, de régler ses **couleurs de terminal** ou de le supprimer. Supprimer un
espace de travail n’arrête jamais ses terminaux : ils restent dans la liste, sans espace de travail.

Pour déplacer un terminal vers un autre espace de travail, utilisez *Déplacer vers l’espace de
travail* dans son menu.

## Volets

- **Divisez** le volet actif : le bouton *Disposition* en haut, ou `Alt+Shift+Plus` (à droite) et
  `Alt+Shift+Minus` (en bas). *Disposition* propose aussi des dispositions toutes prêtes : *Un
  volet*, *Deux côte à côte*, *Deux empilés*, *Deux par deux*. Un espace de travail affiche au plus
  huit volets.
- **Mettez un terminal dans un volet** : faites-le glisser depuis la barre latérale, ou depuis le
  titre d’un autre volet, sur un volet. Le centre échange les deux, un bord divise le volet de ce
  côté.
- **Redimensionnez** en faisant glisser un séparateur. Depuis la palette de commandes, *Volet : plus
  large*, *plus étroit*, *plus haut* et *moins haut* font de même.
- **Passez d’un volet à l’autre** avec `Ctrl+Shift+` et une flèche.
- **Fermez un volet** avec son `×` ou `Ctrl+Shift+W`. Le programme continue de tourner.

## Onglets dans un volet

*Ouvrir dans un onglet* (dans le menu d’un terminal) l’ajoute au volet actif sous forme d’onglet.
Passez d’un onglet à l’autre d’un volet avec `Ctrl+PageDown` et `Ctrl+PageUp`, ou `Alt+1` à `Alt+9`
pour le n-ième onglet. Fermer un onglet arrête seulement l’affichage de ce terminal.

Faites glisser un onglet vers un autre volet pour l’y déplacer : sur le titre du volet, il rejoint
ses onglets ; au milieu, il prend le volet ; sur un bord, il obtient un nouveau volet. Son ancien
volet garde ses autres onglets.

## Épingler et renommer

*Épingler* garde un terminal en haut de la liste, dans Peguwire et les autres applications Herdr.
*Renommer…* lui donne un nom affiché dans ce Peguwire seulement. Laissez-le vide pour revenir au nom
donné par le core.

## Plusieurs ordinateurs

Avec plus d’un ordinateur, la barre latérale affiche chaque ordinateur avec ses espaces de travail
en dessous. Pour afficher plutôt tous les espaces de travail dans une seule liste, modifiez
*Paramètres › Général › Barre latérale*. Chaque ordinateur a un **badge** (jusqu’à trois lettres, et
une couleur) qui marque ses terminaux partout. Un volet peut afficher côte à côte des terminaux de
différents ordinateurs.

Suite : [Associer un téléphone](05-pair-a-phone.md).
