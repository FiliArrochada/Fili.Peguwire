# Les agents et leurs états

Dans Peguwire, un **agent** est tout terminal dont le programme rapporte son état à Herdr Core, comme
un agent de code. Peguwire affiche seulement ce que le programme rapporte. Il ne devine jamais
d’après ce qui est à l’écran : un programme qui ne rapporte rien n’a pas d’état.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/main-tabs-light.png">
  <img alt="La liste Agents de la barre latérale, groupée par état, et l’état de chaque volet dans son titre" src="images/main-tabs-dark.png">
</picture>

| État | Signifie |
|---|---|
| **Requiert une action** `!` | L’agent vous attend : une question, une autorisation, une connexion. |
| **En cours** | Il est occupé. Un pourcentage s’affiche quand il rapporte sa progression. |
| **Terminé** `✓` | Il a fini son tour. |
| **Inactif** | Il attend, sans rien vous demander. |

Un point après un terminal signifie **non lu** : il a changé depuis la dernière fois que vous l’avez
regardé.

## Lancer un agent

Dans *Nouveau terminal*, choisissez **Agent**, puis :

1. **L’agent.** Peguwire connaît 21 agents. Ceux trouvés sur l’ordinateur choisi viennent en
   premier ; les autres indiquent *(introuvable sur cet ordinateur)*.
2. **Des options**, si vous le souhaitez : ajoutées après le programme de l’agent telles que vous
   les tapez, comme `--model opus`.
3. **Une tâche**, pour la plupart des agents : l’agent démarre avec elle comme premier message et
   reste ouvert. Kimi Code, Reasonix, Goose, Junie, Hermes et Cline démarrent sans tâche (la case
   de la tâche est désactivée et dit pourquoi) ; tapez la tâche dans leur terminal.
4. Choisissez un **Dossier**, puis *Lancer*.

*Il exécute :* montre la ligne exacte que le shell de cet ordinateur va lancer. Une tâche de plus
d’une ligne, ou avec des caractères que ce shell interpréterait (sous Windows `"`, `%` et `!`), est
d’abord écrite dans `.peguwire/task-<date>-<time>.md` dans le dossier, et on demande à l’agent de
lire ce fichier. *Modifier comme commande* transforme la ligne en une commande que vous pouvez
modifier à la main.

Dans un dossier qu’il n’a jamais vu, un agent peut d’abord demander s’il doit lui faire confiance.
Répondez dans son terminal ; Peguwire ne répond jamais à votre place.

La fois suivante, *Nouveau terminal* s’ouvre sur l’agent, les options et le dossier que vous avez
utilisés en dernier sur cet ordinateur.

### Modèles

Un **modèle** est un départ que vous utilisez souvent : un nom, l’agent, ses options et des
**instructions** permanentes. Choisissez **+** à côté de la liste des modèles pour en créer un (il
part de l’agent et des options déjà choisis), ou le crayon pour modifier celui qui est choisi.
Choisir un modèle remplit son agent et ses options ; ses instructions sont envoyées avant votre
tâche.

Les modèles sont conservés sur chaque ordinateur auquel vous vous connectez, si bien que chacun de
vos appareils les voit. Un modèle enregistré pendant qu’un ordinateur était absent l’atteint la
prochaine fois que Peguwire se connecte aux deux, et un modèle supprimé reste supprimé.

## Où les états s’affichent

- **La liste *Agents*** au bas de la barre latérale regroupe chaque agent, de chaque ordinateur, par
  état. *Requiert une action* vient en premier.
- **Le titre de chaque volet** montre l’état de son terminal.
- **La barre d’état** compte les terminaux, les agents en cours et ceux qui requièrent une action.
- **Chaque appareil associé** montre les mêmes états : votre téléphone indique quel agent a besoin
  de vous.

## Aller à celui qui a besoin de vous

`Ctrl+Shift+N` (*Aller au suivant qui requiert une action*) affiche l’agent qui vous attend depuis
le plus longtemps. S’il n’y en a aucun, Peguwire indique *Rien ne requiert d’action.* `Ctrl+Shift+R`
(*Marquer comme lu*) efface le point de non-lu.

Les agents en cours tournent et ceux qui requièrent une action sautillent. Pour garder toutes les
icônes immobiles, réglez *Paramètres › Général › Animations* sur *Désactivées*. *Comme le système*
suit le réglage d’animation de votre système.

## Configurer le rapport : contexte, jetons et coût

Claude Code, Codex, Gemini CLI, Copilot CLI et OpenCode peuvent en dire plus à Peguwire que leur
état : le remplissage de leur contexte, les jetons et le coût de chaque tour, et leurs limites
d’utilisation. Pour cela, Peguwire ajoute quelques hooks aux propres paramètres de l’agent. Faites-le
une fois par ordinateur, sur un ordinateur (pas sur un téléphone) :

1. Ouvrez *Paramètres › Agents*. Chaque ordinateur liste les agents qu’il a trouvés, avec *ne
   rapporte pas*, *rapporte* ou *absent de cet ordinateur*.
2. Choisissez *Configurer…* à côté d’un agent. Peguwire montre la modification exacte qu’il va
   apporter à ce fichier, et où il garde une copie du fichier dans son état actuel. Confirmez avec
   *Configurer*.
3. Relancez cet agent : les agents lisent leurs paramètres au démarrage.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-agents-light.png">
  <img alt="Paramètres › Agents, les agents d’un ordinateur avec chacun son fichier de paramètres, Claude Code qui ne rapporte pas encore avec Configurer à côté" src="images/settings-agents-dark.png">
</picture>

*Supprimer* remet le fichier exactement comme il était. Ces boutons agissent immédiatement, pas à
l’*Enregistrer*. Codex vous demande de passer en revue les nouveaux hooks à son prochain démarrage :
acceptez-les là. Si un fichier a une forme que Peguwire devrait réécrire, il refuse et le dit ;
configurez alors les hooks à la main.

Un agent configuré par une ancienne version de Peguwire affiche *rapporte ; une mise à jour ajoute
davantage* et un bouton *Mettre à jour…*. Il montre d’abord la modification, comme la
configuration, et *Supprimer* rend toujours le fichier exactement comme il était. Après la mise à
jour, choisissez *Mettre à jour…* pour Claude Code et Gemini CLI, puis relancez-les, pour voir
quand l’un d’eux [est peut-être bloqué](#peut-être-bloqué).

## Ce qu’un agent rapporte

Dès qu’un agent rapporte, vous voyez :

- **Dans la liste *Agents***, une fine barre sous lui montre le remplissage de son contexte.
- **Dans le titre de son volet**, une ligne comme *contexte 42 % · 84k jetons par requête · dernier
  tour 0,09 $ US · compacté 2 fois*. Chaque requête renvoie toute la conversation, donc *jetons par
  requête* augmente au fil de la session.
- **Détails de l’agent** : cliquez sur cette ligne, ou choisissez *Détails de l’agent* dans le menu
  du terminal. On y trouve le modèle, le contexte, les jetons, le coût, les compactages, chaque
  limite d’utilisation avec le moment où elle est remise à zéro, et le dernier rapport.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-details-light.png">
  <img alt="Détails de l’agent par-dessus les volets, avec le modèle, le contexte, les jetons, le coût, les tours, les compactages et deux limites d’utilisation en barres" src="images/agent-details-dark.png">
</picture>

Tous les agents ne rapportent pas tout : seuls Claude Code et Codex rapportent les limites
d’utilisation, par exemple. Ce qui n’est pas rapporté est omis, jamais affiché comme zéro.

### Limites d’utilisation

La barre d’état avertit d’une limite d’utilisation d’un agent seulement quand c’est important :

- une fenêtre de limite est utilisée à 80 % ou plus, comme *claude 5h 84 % · encore 1h12m* ;
- à son rythme actuel, une fenêtre sera pleine avant sa remise à zéro, comme *claude 5h 62 % · plein
  ≈ 15:40* ;
- l’agent s’est arrêté sur sa limite, comme *claude limité · jusqu’à 15:00*.

Cliquez sur l’avertissement pour les détails de cet agent. Quand une limite est remise à zéro, la
fenêtre le signale dans un message.

## Notifications

Peguwire peut vous prévenir par le système quand un agent se met à avoir besoin de vous, ou qu’une
limite d’utilisation est remise à zéro, pendant que sa fenêtre n’est pas au premier plan. Activez-le
dans *Paramètres › Général › Notifications* : *Quand un agent a besoin de moi ou qu’une limite
d’utilisation est remise à zéro*. C’est désactivé au départ sur un ordinateur (Windows et Linux) et
activé au départ sur un téléphone.

Chaque agent a sa propre notification. Cliquer dessus ouvre le terminal de cet agent, et elle
disparaît dès que vous répondez à l’agent, ici ou sur un autre appareil.

Sous Android, *Continuer en arrière-plan* garde la connexion ouverte pendant que Peguwire n’est pas
visible, pour que les notifications arrivent toujours. Android affiche alors son propre message, et
demande une fois de sortir Peguwire de l’optimisation de la batterie. Certains téléphones (Honor,
Huawei, Xiaomi) demandent aussi d’autoriser Peguwire à tourner en arrière-plan dans leurs propres
réglages de batterie ou de lancement d’applications.

## Repartir à neuf

Une longue session coûte plus cher à chaque requête, car chaque requête renvoie toute la
conversation. *Repartir à neuf avec un relais…*, dans le menu du terminal, relance le même agent avec
un court résumé à la place. C’est proposé pour un agent qui rapporte, entre deux tours.

1. Peguwire montre, mot pour mot, ce qu’il va taper : une demande à l’agent d’écrire un fichier de
   relais (`.peguwire/handoff-<date>-<time>.md`, dans son dossier), la commande qui lance l’agent
   dans un nouveau terminal, et la demande de lire le relais. Choisissez *Repartir à neuf*.
2. Dès que l’agent a écrit le fichier, un nouveau terminal lance le même agent dans ce dossier et lui
   demande de lire le fichier.

Le nouveau terminal prend la place de l’ancien dans son volet. Dès que le nouvel agent est lancé et
qu’on lui a demandé de lire le fichier, l’ancien agent est arrêté ; il reste dans la liste, arrêté,
jusqu’à ce que vous le retiriez. Si le nouvel agent ne démarre pas à temps, l’ancien continue de
tourner et le nouveau vous demande de lui indiquer le fichier. Peguwire ne lit jamais le relais. Si
l’agent n’a pas écrit le fichier, rien n’est lancé, et sa réponse est dans son terminal.

À partir de 50 % de contexte, ou après un compactage, le titre du volet peut proposer la même chose
sous forme de bouton, comme *↻ ≈ 20.6k* : à peu près ce qu’enverrait la première requête d’une
nouvelle session. Il n’apparaît que si repartir à neuf est rentabilisé en une vingtaine de requêtes
environ ; son info-bulle dit au bout de combien.

## Comparaisons d’agents

Le bouton graphique à côté du titre *Agents* de la barre latérale, ou *Comparer les agents* dans la
palette de commandes, ouvre **Comparaisons d’agents**. Il compare les sessions d’agents que cet
appareil a vues, sur les 7, 30 ou 90 derniers jours ou depuis toujours, pour un ordinateur ou pour
tous. Ses onglets :

- **Nouveaux départs** : ce que transportait chaque requête avant et après un nouveau départ.
- **Agents**, **Modèles** et **Projets** : tours par session, temps par tour, jetons par requête,
  compactages et arrêts sur limite pour 100 tours, et coût par tour.
- **Conseils** : ce qu’ont donné les propres conseils de Peguwire (ci-dessous).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/agent-comparisons-light.png">
  <img alt="Comparaisons d’agents, onglet Agents, trois agents avec leurs sessions, tours, temps par tour, jetons par requête, compactages et coût par tour, l’un avec trop peu de sessions" src="images/agent-comparisons-dark.png">
</picture>

Chaque nombre est la médiane des sessions qu’il compte. Avec moins de cinq, il indique *trop peu*,
et un X marque ce qu’un agent ne rapporte pas. Les projets de cet ordinateur prennent le nom de leur
dossier ; renommez n’importe quel projet sur cet appareil avec son crayon. Les nombres disent ce qui
a été mesuré, jamais pourquoi. Une page de navigateur ne garde aucun historique d’une visite à
l’autre : ouvrez-la donc sur un ordinateur ou un téléphone.

## Deux agents dans un même dossier

Quand deux agents d’un même ordinateur travaillent dans le même arbre de travail (le même dossier de
dépôt, où qu’ils y aient démarré), leurs lignes et titres de volet affichent une marque de dossier.
Pointez dessus : *Partage son arbre de travail avec … : leurs modifications peuvent s’écraser.*
Tant que les deux travaillent en même temps, la marque prend la couleur d’avertissement, et la
fenêtre le signale une fois. Les agents dans des worktrees ou des clones séparés ne sont pas marqués.

## Peut-être bloqué

Quand le même appel d’outil d’un agent en cours (la même commande, le même fichier) échoue trois fois
ou plus dans un tour, sa ligne et le titre de son volet affichent une marque discrète : *Peut-être
bloqué : le même appel d’outil a échoué 4 fois dans ce tour.* La fenêtre le signale une fois. Elle
dit « peut-être » : réessayer peut être la bonne chose. Cela fonctionne pour Claude Code, et pour
Gemini CLI seulement quand un outil lui-même échoue ; les deux demandent d’abord *Mettre à jour…*
dans *Paramètres › Agents*.

## Le journal des conseils de Peguwire

Pour *repartir à neuf*, *peut-être bloqué* et deux agents dans un même dossier, Peguwire note sur cet
appareil combien de fois chacun s’est affiché, si vous y avez donné suite (ouvert ce terminal, ou
reparti à neuf) et comment la session s’est passée ensuite. L’onglet *Conseils* de Comparaisons
d’agents le montre, suivi à côté de non suivi. Ce ne sont pas des groupes comparables : c’est vous
qui avez choisi quand agir. Le journal ne contient que des nombres et des identifiants, jamais une
invite, un chemin ou un nom. *Effacer le journal des conseils*, dans *Paramètres › Agents*, le
supprime.

## Le Pâturage

Le Pâturage montre chaque agent comme un mouton, à la place des volets : une ferme pour chaque
ordinateur, une pièce pour chaque espace de travail et un pré ouvert pour les agents sans espace de
travail. La ferme d’un ordinateur distant se trouve de l’autre côté d’un pont qui indique comment on
la joint. Un mouton qui attend une réponse à une question ou une autorisation porte une étiquette qui
le dit.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pasture-light.png">
  <img alt="Le pâturage à la place des volets, la ferme de cet ordinateur avec un enclos pour l’espace de travail 1 et un pour les terminaux hors espace de travail, chaque mouton montrant l’état de son terminal" src="images/pasture-dark.png">
</picture>

- **Basculez** avec le bouton mouton en haut de la fenêtre, *Afficher le pâturage* dans la palette
  de commandes, ou `Ctrl+Shift+H`. *Revenir aux terminaux*, `Ctrl+Shift+H` à nouveau ou Échap
  (Retour sur un téléphone) ramènent aux volets, tout comme ouvrir n’importe quel terminal.
- **Cliquez sur un mouton** pour sa fiche : ce qu’il a demandé, *Ouvrir le terminal* et *Lire la
  demande complète*. *Retour* dans le lecteur revient à la même pièce.
- **Demandes** liste les sessions qui vous attendent ; **Rechercher des sessions** cherche dans
  toutes les fermes.
- **Un ordinateur dont la connexion a été perdue** garde ses derniers moutons connus sous le
  brouillard, avec *Reconnecter* ; rien ne s’y ouvre tant qu’il n’est pas revenu.
- **Ses réglages** sont dans *Paramètres › Général › Pâturage* sur un ordinateur : les saisons, la
  chemise du berger, le bêlement, *Calme*, et *Ouvrir sur le pâturage au démarrage de Peguwire*.

Suite : [Espaces de travail, volets et onglets](04-workspaces-panes-tabs.md).
