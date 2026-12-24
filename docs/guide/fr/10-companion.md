# Le compagnon

Le **compagnon** est un panneau à côté de vos terminaux qui vous dit ce que vos agents ont fait. Il
fonctionne sans aucun modèle d’IA. Pour poser des questions avec vos propres mots, donnez-lui un
*cerveau* : Claude Code, un serveur de modèles à vous, ou un fournisseur dont vous avez une clé.

Il peut suggérer, jamais agir. Il n’écrit pas dans un terminal, ne lance pas d’agent et n’approuve
rien sans votre clic. Pour l’instant, il n’existe que sur ordinateur.

Ouvrez-le avec le bouton du berger en haut de la fenêtre, ou `Ctrl+Shift+K`. Une marque sur le bouton
signale qu’il s’est passé quelque chose depuis la dernière fois que vous avez regardé.

## Demander avec les boutons

Ces réponses viennent de ce que Peguwire sait déjà. Rien n’est envoyé nulle part, et elles ne coûtent
rien :

- **Qui a besoin de moi ?** Les terminaux qui vous attendent, et depuis combien de temps.
- **Qu’est-ce qui s’est terminé ?** Les tours et les terminaux finis depuis la dernière fois que vous
  avez regardé.
- **Des conseils ?** Ce que Peguwire suggère, comme [repartir à neuf](03-agents.md#repartir-à-neuf).
- **Utilisation et réinitialisations** : les limites d’utilisation pleines ou remises à zéro.
- **Que s’est-il passé en mon absence ?** Tout cela, en résumé.

## Choisir un cerveau

Pour taper vos propres questions, choisissez *Réglages du compagnon* dans le panneau, ou ouvrez
*Paramètres › Compagnon*. Les changements y prennent effet aussitôt, sans *Enregistrer*.

| Cerveau | Ce qu’il vous faut | Qui reçoit vos mots | Coût |
|---|---|---|---|
| **Peguwire (sans modèle)** | Rien | Personne | Aucun |
| **Claude Code** | Claude Code installé et connecté à votre compte | Anthropic | Votre propre forfait |
| **Votre serveur de modèles** | Un serveur compatible OpenAI, son adresse (finissant par `/v1`) et un modèle | Ce serveur | Selon le serveur |
| **Votre fournisseur (votre clé)** | L’adresse https d’un fournisseur compatible OpenAI, un modèle et votre clé | Ce fournisseur | Facturé sur votre clé |

1. **Configurez-le.** Pour Claude Code, choisissez *Tester Claude Code avant de le proposer* : une
   vérification de sécurité qui utilise un tour de votre forfait. Pour les deux autres, remplissez les
   cases et choisissez *Utiliser ce serveur* ou *Utiliser ce fournisseur*.
2. **Choisissez-le** dans la liste du haut. La page dit alors où vont vos mots et ce que cela coûte.
3. **Cochez *Autoriser le compagnon à envoyer à …***. Tant que ce n’est pas fait, rien n’est envoyé.

**Démarrez votre serveur de modèles avant de poser une question.** Un serveur qui vient de démarrer
charge d’abord son modèle, et la première question peut dépasser le délai. Envoyez-lui une requête
quelconque pour charger le modèle, ou redemandez une minute plus tard.

Les clés gratuites d’un fournisseur sont souvent lentes : 10 à 30 secondes par réponse.

## Ce qu’un cerveau peut voir

- **Votre question**, et vos trois dernières questions de cette conversation avec leurs réponses.
- **Ce que Peguwire affiche de vos agents** : états, temps d’attente, conseils et limites
  d’utilisation, avec les noms que vous avez donnés aux terminaux, sinon « terminal 35 ». Un nom
  qu’un agent a donné à un terminal n’est jamais envoyé ; quand vous l’utilisez, Peguwire dit au cerveau
  de quel terminal il s’agit, et ses réponses affichent le nom à côté de « terminal 35 ».
- **Vos notes et les sessions passées de vos agents**, seulement si vous permettez dans les réglages
  qu’elles soient demandées, et seulement celles d’une carte où vous choisissez *Partager ceux-ci*.

Il ne voit jamais ce que vos terminaux affichent. Pour tout garder sur cet ordinateur, cochez *Local
uniquement*.

## Quand il suggère quelque chose

- **Lancer un agent** ouvre *Nouveau terminal* déjà rempli. Rien ne s’exécute avant que vous appuyiez
  sur *Lancer*.
- **Une réponse pour un agent** vous est montrée mot pour mot. *Répondre dans le terminal* vous y
  amène, et c’est vous qui la tapez.

*Arrêter* dans le panneau, ou `Ctrl+Shift+.` n’importe où, met fin à la réponse et retire ses
suggestions. Vos terminaux ne sont pas touchés.

## Lui parler

Sous Windows et Linux, appuyez sur le bouton du microphone ou sur `Ctrl+Shift+M` et dites l’une des questions
des boutons, *oui*, *non* ou *arrête*. D’un appui bref sur le bouton, il écoute jusqu’à ce que vous
ayez parlé ; ou maintenez-le pendant que vous parlez. Il ne comprend que ces phrases. Pour le reste,
tapez.

Un *non* dit à voix haute refuse la carte affichée. Un *oui* n’approuve rien : appuyez sur le bouton de
la carte.

Si Windows ne reconnaît pas votre langue, comme le portugais européen, ou sous Linux, qui n’a pas de
reconnaissance vocale propre, le panneau propose de
télécharger la saisie vocale (190 Mo). Elle fonctionne sur votre ordinateur, et ce que vous dites n’est
jamais enregistré ni envoyé. Une phrase qu’elle ne saisit pas ne fait rien : répétez-la ou utilisez les
boutons.

**Pour qu’il parle**, cochez *Dire à voix haute* dans ses réglages. Il lit les alertes pendant que
Peguwire n’est pas au premier plan, et ses suggestions à leur ouverture. Cela marche sous Windows et
Linux, avec une voix que votre système possède pour la langue de l’application.

## Notes et conversations

*Notes*, dans le panneau, garde de courtes notes que vous écrivez ou copiez d’une réponse. Les
conversations et les notes restent sur cet ordinateur, dans le dossier que la page de réglages indique.

- **Exporter une copie lisible…** les enregistre dans un fichier. Il n’est pas chiffré.
- **Supprimer toutes les conversations et notes…** les retire de cet ordinateur. Ce que vous avez déjà
  envoyé à un fournisseur reste chez lui.

**Désinstaller Peguwire** les laisse sur l’ordinateur. Pour les retirer aussi, utilisez d’abord *Supprimer
toutes les conversations et notes…*.

Retour au [guide](README.md).
