# Votre premier terminal

## En lancer un

Choisissez *Nouveau terminal* (le bouton `>_` en haut, ou `Ctrl+Shift+T`). Choisissez quoi lancer :

- **Shell** : votre shell habituel. Pour y lancer plutôt une ligne de commande, comme `npm run dev`,
  tapez-la dans la case sous Shell ; laissez la case vide pour le shell lui-même.
- **Agent** : un agent de code, comme Claude Code ou Codex, avec ses options et une première tâche.
  La boîte de dialogue montre la ligne exacte qu’elle va lancer. Voir
  [Lancer un agent](03-agents.md#lancer-un-agent).

Vous pouvez aussi lui donner un **Dossier** de départ, un **Nom** (affiché dans la barre latérale),
l’**Espace de travail** où il va et, avec plusieurs ordinateurs, l’**Ordinateur** sur lequel il
tourne. Choisissez *Lancer*.

*Exécuter en tant qu'administrateur* tape `sudo` dans le nouveau shell (seulement sans commande sous
Shell). Sous Windows, sudo doit d’abord être activé : *Paramètres › Système › Espace développeurs*,
réglé sur *Inline*.

## Fermez Peguwire. Votre terminal continue de tourner.

C’est ce qui distingue Peguwire d’une application de terminal ordinaire. Vos terminaux tournent dans
Herdr Core, pas dans la fenêtre de Peguwire. Donc :

- **Fermer un volet, un onglet ou la fenêtre** arrête seulement l’affichage du terminal. Le
  programme continue.
- **Rouvrir Peguwire** affiche les mêmes terminaux, en pleine tâche, avec ce qu’ils ont affiché
  entre-temps.
- **Seul *Arrêter le terminal…*** (dans le menu d’un terminal, dans la barre latérale) arrête le
  programme. Il demande d’abord, car tous les autres appareils qui affichent ce terminal le perdent
  aussi.

Essayez : lancez un terminal, exécutez quelque chose de long, fermez Peguwire, puis rouvrez-le.

## Quand un terminal se termine

Un terminal dont le programme se termine reste dans la barre latérale avec la façon dont il s’est
terminé (*sorti avec 0*, *tué*). Son volet montre son dernier écran. *Relancer* le relance ;
*Retirer de la liste…* l’enlève.

**Conserver après une perte** (dans le menu du terminal) demande à Herdr Core de ramener le terminal
sous forme d’un nouveau shell si le core lui-même s’arrête, par exemple après un redémarrage. Le
programme qui tournait ne revient pas, seulement un nouveau shell à sa place.

Sous **Linux**, les programmes s’arrêtent quand vous vous déconnectez de toutes vos sessions, sauf si
votre compte reste actif (linger) : `loginctl enable-linger <your user>`.

Suite : [Les agents et leurs états](03-agents.md).
