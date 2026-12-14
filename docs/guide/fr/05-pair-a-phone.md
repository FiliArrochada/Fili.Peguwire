# Associer un téléphone

L’association permet à votre téléphone (ou à un autre ordinateur, ou à un navigateur) d’afficher les
terminaux de cet ordinateur. L’ordinateur **donne accès**, le téléphone **accède**. Chaque écran
indique quoi faire sur l’autre.

Il vous faut :

- Peguwire sur les deux.
- Le téléphone sur le même Wi-Fi que l’ordinateur. Hors de chez vous, voir
  [Joindre votre ordinateur de partout](06-from-anywhere.md).

## Sur l’ordinateur : Donner accès

1. Choisissez **Associer** : le bouton lien-avec-un-+ à côté de *Ordinateurs* en haut de la barre
   latérale, ou *Associer…* dans la palette de commandes (`Ctrl+Shift+P`).
2. Restez sur **Donner accès**. Indiquez le **Nom de l’appareil**, par exemple *Téléphone*.
3. Sous **Où est l’autre appareil ?**, laissez **Sur ce réseau**. L’adresse est remplie. Si
   l’ordinateur en a plusieurs, *Adresses de cet ordinateur* les liste : cliquez sur l’une pour
   l’utiliser.
4. Lisez la note sous l’adresse (ci-dessous), puis choisissez **Ajouter la clé et afficher le code**.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-give-light.png">
  <img alt="Donner accès : le nom de l’appareil, où se trouve l’appareil, et l’adresse" src="images/pair-give-dark.png">
</picture>

Peguwire affiche un code QR, le même code en texte avec *Copier le code*, et des étapes numérotées
pour le téléphone. En dessous, il indique *En attente de la connexion de Téléphone…*.

### La note sous l’adresse

Avant que vous créiez un code, Peguwire indique sur quel réseau se trouve l’adresse, par exemple
*192.168.1.20 est sur Wi-Fi, un réseau privé.* Sous Windows, il lit aussi le pare-feu Windows, et
avertit quand le téléphone ne passerait pas :

- **Un réseau public.** Windows ne laisse entrer aucune connexion SSH depuis un réseau qu’il
  considère comme public. Faites-en un réseau privé dans les paramètres réseau de Windows, ou
  choisissez une adresse sur un autre réseau.
- **Le pare-feu bloque SSH** sur ce réseau : autorisez *OpenSSH Server* dans le pare-feu Windows
  pour ce réseau, ou choisissez une autre adresse.

Une adresse qui n’est pas celle de cet ordinateur convient pour un port redirigé, tant qu’elle mène
ici. La boîte de dialogue avertit aussi quand les propres réglages du serveur SSH (*DenyUsers*,
*AllowUsers*, *AllowGroups* dans son `sshd_config`) refuseraient votre compte, et dit quoi changer.

### Pendant que le code attend (Windows)

Sous le code, Peguwire indique ce que le serveur SSH de l’ordinateur a vu : le téléphone l’*a
atteint*, *s’est connecté* et ouvre Herdr Core, sa clé *n’a pas été acceptée* (créez un nouveau
code), ou il a demandé un compte que cet ordinateur n’a pas (le code vient peut-être d’un autre
ordinateur). Après 20 secondes sans rien du tout, il indique *Rien n'a encore atteint le serveur SSH
de cet ordinateur* : la connexion s’arrête avant d’arriver ici, alors vérifiez l’adresse et le port,
que les deux appareils sont sur le même réseau, et le pare-feu Windows.

## Sur le téléphone

1. Ouvrez Peguwire.
2. Pointez l’appareil photo du téléphone vers le code QR et ouvrez le lien qu’il propose. Ou copiez
   le code et collez-le dans *Associer › Accéder*.
3. Choisissez **Associer**.

Peguwire se connecte une fois avant d’enregistrer l’ordinateur, puis affiche les terminaux de
l’ordinateur.

### Quand Associer ne parvient pas à se connecter

Si cette première connexion échoue, le téléphone dit ce qui s’est passé et quoi vérifier, par
exemple *Le serveur SSH de l’ordinateur est-il lancé ?* *Ce qui a été essayé* liste chaque étape,
*fait*, *échec* ou *pas essayé* : trouver l’ordinateur, le joindre, vérifier que c’est le bon
ordinateur, être autorisé à entrer, ouvrir ses terminaux. Ensuite :

- **Réessayer** une fois le problème réglé.
- **Copier les détails pour obtenir de l’aide** copie un résumé simple, sans votre compte, votre clé
  ni votre jeton, à coller là où vous demandez de l’aide.
- **Enregistrer quand même** garde l’ordinateur sans se connecter, pour un ordinateur dont vous savez
  qu’il est seulement en veille. Peguwire essaie de le joindre à chaque démarrage. Il demande encore
  une fois avant : choisissez *Enregistrer*.

## C’est fait : l’ordinateur le dit

Dès que le téléphone se connecte, la boîte de dialogue de l’ordinateur devient **Téléphone est
associé**. Choisissez *Terminé*.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-arrived-light.png">
  <img alt="Téléphone est associé" src="images/pair-arrived-dark.png">
</picture>

Le téléphone a besoin de cette version de Peguwire pour que l’ordinateur le voie arriver. Avec une
version plus ancienne, le code reste à l’écran jusqu’à ce que vous choisissiez *Terminé* vous-même.

## Gardez le code pour vous

Quiconque a le code atteint ces terminaux jusqu’à ce que vous dissociiez l’appareil. Fermez la boîte
de dialogue dès que le téléphone est associé. Ne scannez ni ne collez jamais un code que quelqu’un
vous a envoyé : seulement un code affiché sur votre propre ordinateur.

## Dissocier

- **Sur l’ordinateur :** *Associer › Donner accès* liste les *Appareils associés*. *Dissocier* en
  retire un, qui ne peut plus se connecter.
- **Sur le téléphone :** *Associer › Accéder* liste les *Ordinateurs*. *Oublier* en retire un du
  téléphone.

## Permettre aux terminaux d’un ordinateur d’en atteindre un autre

Un ordinateur qui en a rejoint un autre de la même façon le liste aussi dans *Associer › Accéder*,
avec *Permettre aux terminaux de cet ordinateur de l’atteindre*. Peguwire dit d’abord ce que cela
permet : chaque terminal de cet ordinateur, et chaque agent qui y tourne, peut alors lire, saisir du
texte dans et démarrer des terminaux sur l’autre tant qu’il est joignable. Ne le faites que pour vos
propres ordinateurs. *Ne plus le permettre* revient en arrière ; les terminaux de l’autre ordinateur
continuent de tourner. Si le lien tombe, il revient de lui-même dès que l’autre ordinateur est de
nouveau joignable.

## Comment il se connecte

Par défaut, le téléphone joint l’ordinateur par le **serveur SSH** de l’ordinateur. Le téléphone
reçoit sa propre clé, qui ne peut ouvrir que la connexion de Herdr Core : pas de shell, pas de
fichiers. Si l’ordinateur n’a pas de serveur SSH, ou si vous le choisissez, il peut se connecter par
la **passerelle web** de Peguwire à la place, ou par un **relais** (*Se connecter par*, quand
l’ordinateur propose plus d’une voie). *En savoir plus*, dans la boîte de dialogue, explique la voie
utilisée.

Sur un compte administrateur Windows, Windows demande l’autorisation une fois quand la clé est
ajoutée, et de nouveau quand elle est retirée. Un appareil associé avec un compte administrateur
avant Peguwire 0.4.1 doit être associé de nouveau : choisissez *Dissocier* pour lui sous *Donner accès*, puis
associez-le comme ci-dessus.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-get-light.png">
  <img alt="Accéder, sur le téléphone : les étapes pour l’ordinateur et la case du code" src="images/pair-get-dark.png">
</picture>

Quelque chose ne marche pas ? Voir [Quand quelque chose ne marche pas](09-troubleshooting.md#association).

Suite : [Joindre votre ordinateur de partout](06-from-anywhere.md).
