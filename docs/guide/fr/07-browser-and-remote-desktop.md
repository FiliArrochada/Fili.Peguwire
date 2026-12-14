# Un navigateur web, ou le Bureau à distance

## Un navigateur web

N’importe quel navigateur peut afficher les terminaux de votre ordinateur, sans rien installer. La
page est servie par la **passerelle web** de Peguwire sur l’ordinateur, qui tourne tant que Peguwire
y est ouvert.

1. Sur l’ordinateur, choisissez *Associer › Donner accès*, puis *Se connecter par › Web*. La
   passerelle écoute sur le port 8822, sauf si vous le changez. Le pare-feu du système peut demander
   de la laisser passer.
2. Choisissez *Ajouter la clé et afficher le code*. Les étapes indiquent quelle adresse ouvrir, par
   exemple `https://192.0.2.20:8822`.
3. Dans le navigateur, ouvrez cette adresse. Le navigateur avertit une fois au sujet du certificat :
   acceptez-le. Le certificat est celui de votre ordinateur, créé par Peguwire.
4. Copiez le code sur l’ordinateur et collez-le dans *Accéder* sur la page.

Par un relais, ouvrez plutôt l’adresse du relais (`https://relay.example.org`), sans avertissement de
certificat, et collez le code de la même façon.

Un navigateur ne peut pas scanner : il prend donc toujours le code par collage.

## Bureau à distance

Quand vous vous connectez déjà à cet ordinateur par le Bureau à distance depuis un autre ordinateur
Windows, Peguwire peut voyager dans cette connexion : aucun port à ouvrir et aucun serveur à faire
tourner. Il faut Windows des deux côtés et une copie installée de Peguwire (une version de
développement n’a pas le plug-in Bureau à distance).

1. Sur l’ordinateur *auquel* vous vous connectez, choisissez *Associer › Donner accès*, puis
   *Se connecter par › Bureau à distance*, et *Ajouter la clé et afficher le code*.
2. Sur l’ordinateur *depuis lequel* vous vous connectez, ouvrez Peguwire et collez le code dans
   *Associer › Accéder*.
3. Fermez le Bureau à distance là-bas, puis rouvrez-le vers le premier ordinateur, pour qu’il charge
   le plug-in de Peguwire.

Cela fonctionne tant qu’une fenêtre Bureau à distance vers cet ordinateur est ouverte, et que
Peguwire est ouvert des deux côtés.

Suite : [Raccourcis et palette de commandes](08-shortcuts.md).
