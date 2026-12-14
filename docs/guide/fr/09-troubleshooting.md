# Quand quelque chose ne marche pas

Trouvez ce que Peguwire dit, ou ce que vous voyez.

## Démarrage

**Herdr Core introuvable.** Herdr Core n’est pas installé, ou pas là où Peguwire le cherche.
Installez-le ([Installer](01-install.md)), ou choisissez *Choisir hc…* et sélectionnez le programme
`hc`.

**En attente de Herdr Core.** Peguwire attend que le core réponde. La note en dessous dit ce qui
manque.

**Herdr Core arrêté.** Le core de cet ordinateur ne tourne pas. La connexion revient d’elle-même
quand il tourne de nouveau. Les terminaux avec *Conserver après une perte* reviennent sous forme de
nouveaux shells.

**Core incompatible.** Herdr Core et Peguwire ne parlent pas la même version. Mettez à jour le plus
ancien des deux (`hc update`, ou *Chercher des mises à jour*), puis *Réessayer*.

**Herdr Core tourne en administrateur (Windows).** Le core a été lancé en administrateur, par une
connexion SSH ou un terminal élevé, et Windows en tient la fenêtre de Peguwire à l’écart. Choisissez
*Redémarrer Herdr Core ici* et confirmez : Windows demande l’autorisation une fois, et le core
redémarre pour cette fenêtre.

**Mes terminaux ont disparu après la déconnexion (Linux).** Les programmes s’arrêtent quand votre
dernière session se termine, sauf si votre compte reste actif (linger) :
`loginctl enable-linger <your user>`. Il en va de même pour un core lancé par SSH : il s’arrête quand
cette session se termine, sauf si votre compte reste actif.

**L’AppImage s’arrête avec un message à propos de FUSE (Linux).** Une AppImage a besoin du
`fusermount` de FUSE, absent d’une installation minimale. Installez le paquet `fuse3` de votre
système, puis relancez Peguwire.

## Association

**Le code ne fonctionne pas : « Ce n’est pas un code d’association ».** Copiez-le en entier, de
`peguwire-pair` jusqu’à la fin.

**Aucun serveur SSH ne répond sur cette machine.** L’association par SSH a besoin du serveur SSH de
l’ordinateur. Sous Windows, ajoutez la fonctionnalité facultative *OpenSSH Server* et démarrez le
service `sshd`. Sous Linux, installez et démarrez `openssh-server`. Ou associez plutôt par la
passerelle web (*Se connecter par › Web*).

**Windows n’a pas donné l’autorisation, donc rien n’a été modifié.** Sur un compte administrateur,
Windows demande avant d’ajouter la clé. Choisissez de nouveau *Ajouter la clé et afficher le code* et
autorisez-le.

**L’ordinateur n’indique jamais que l’appareil est associé.** L’appareil a lui aussi besoin de cette
version de Peguwire. Vérifiez sur l’appareil lui-même : s’il affiche les terminaux de l’ordinateur,
il est associé. Choisissez *Terminé*.

**La note sous l’adresse avertit d’un réseau public ou du pare-feu (Windows).** Windows ne laisse
entrer aucune connexion SSH depuis un réseau qu’il considère comme public, et le pare-feu Windows
peut la bloquer sur d’autres. Rendez le réseau privé dans *Paramètres › Réseau et Internet › Wi-Fi ›
(votre réseau) › Type de profil réseau*, autorisez *OpenSSH Server* dans le pare-feu Windows, ou
choisissez une autre des *Adresses de cet ordinateur*.

**« Rien n'a encore atteint le serveur SSH de cet ordinateur. »** Le code a attendu 20 secondes et
aucune connexion n’est allée jusqu’au serveur SSH. Vérifiez l’adresse et le port, que les deux
appareils sont sur le même réseau, et le pare-feu Windows. S’il indique que la clé de l’appareil
*n'a pas été acceptée*, créez un nouveau code.

**Associer, sur l’appareil, indique qu’il n’a pas pu se connecter.** Il nomme l’étape qui a échoué
et quoi vérifier ; *Ce qui a été essayé* liste chaque étape. Réglez cela et choisissez *Réessayer*.
*Copier les détails pour obtenir de l’aide* copie un résumé, sans votre compte, votre clé ni votre
jeton, pour la personne qui vous aide. Pour un ordinateur dont vous savez qu’il est seulement en
veille, *Enregistrer quand même* le garde sans se connecter.

**« … a laissé entrer cet appareil, mais ses terminaux ne se sont pas ouverts. »** L’appareil a joint
l’ordinateur, mais Herdr Core ne s’y est pas ouvert. Herdr Core y est-il installé ? Ouvrez Peguwire
sur cet ordinateur : il dit ce qui manque.

## Se connecter depuis un téléphone ou un autre appareil

Peguwire dit pourquoi il ne peut pas joindre l’ordinateur, puis attend que vous choisissiez
*Reconnecter* (un téléphone essaie aussi une fois de plus quand vous rouvrez Peguwire) :

**« … n’a pas répondu à … »** L’appareil ne peut pas joindre l’ordinateur à cette adresse. Est-il sur
un réseau qui atteint l’ordinateur (le même Wi-Fi, ou le même VPN, en marche) ? L’ordinateur est-il
allumé et éveillé, pas en veille ? Hors de chez vous, l’adresse de la maison ne fonctionne pas : voir
[Joindre votre ordinateur de partout](06-from-anywhere.md).

Sous Windows, vérifiez comment Windows voit le réseau : *OpenSSH Server* ne laisse entrer les
appareils que sur un réseau **Privé**, et Windows peut marquer votre Wi-Fi de la maison comme
**Public**, parfois après une reconnexion. L’appareil ne peut alors pas joindre l’ordinateur, même si
l’ordinateur peut joindre l’appareil. Réglez le réseau sur Privé dans *Paramètres › Réseau et
Internet › Wi-Fi › (votre réseau) › Type de profil réseau*, puis choisissez *Reconnecter* sur
l’appareil.

**« … a répondu à …, mais rien n’a pris la connexion ».** L’ordinateur est là, mais rien n’écoute.
Par SSH : son serveur SSH tourne-t-il ? Par la passerelle web : Peguwire est-il ouvert sur
l’ordinateur ? La passerelle ne tourne que tant qu’il l’est.

**« Cet appareil ne trouve pas … sur son réseau ».** L’appareil ne trouve pas le nom de l’ordinateur.
Associez de nouveau depuis l’ordinateur, avec son adresse IP comme adresse.

**« … n’accepte plus la clé de cet appareil : il y a été dissocié ».** L’ordinateur a dissocié cet
appareil. Associez-le à nouveau.

**« … a répondu avec une autre clé de serveur qu’à l’association ».** L’ordinateur a été réinstallé,
ou autre chose répond à son adresse. Si vous l’avez réinstallé, associez de nouveau.

**« La commande a atteint …, mais l’assistant de Peguwire n’y a pas été trouvé. »** L’appareil a été
associé avec le compte d’un administrateur Windows avant Peguwire 0.4.1, et son accès désigne
l’ancien emplacement de l’assistant. Mettez à jour Peguwire sur cet ordinateur et ouvrez-le une
fois, puis choisissez *Dissocier* pour l’appareil sous *Donner accès* et associez-le de nouveau.

**« La commande a atteint …, mais hc n’y a pas été trouvé. »** Herdr Core n’est plus là où il était
quand l’appareil a été associé. S’il a été déplacé, associez de nouveau l’appareil depuis cet
ordinateur.

**Il se connecte, puis n’affiche rien (par un VPN).** Les paquets du VPN sont peut-être trop gros
pour le chemin. Réduisez le MTU de l’adaptateur VPN de l’ordinateur : voir la note sur ZeroTier dans
[Joindre votre ordinateur de partout](06-from-anywhere.md).

**Connexion perdue.** Ses terminaux continuent de tourner, sauf si le core de l’ordinateur s’est
arrêté aussi : depuis l’appareil, les deux se ressemblent. Choisissez *Reconnecter*. Si le core
s’était arrêté, la reconnexion le relance.

## Terminaux

**« … n’est pas connecté » dans un volet.** L’ordinateur du terminal n’est pas connecté pour le
moment. Le volet revient quand il l’est.

**« … s’est terminé : … ».** Le programme s’est terminé. *Relancer*, dans le menu du terminal, le
relance.

***Relancer* est grisé pour un agent.** L’agent n’a jamais indiqué à Peguwire dans quelle session il
était : le relancer commencerait donc une nouvelle session au lieu de continuer celle qui s’est
terminée ; l’info-bulle de l’élément le dit. Configurez le rapport pour cet agent (Paramètres ›
Agents) pour que la prochaine session soit enregistrée, et lancez l’agent vous-même cette fois.

**Un agent n’affiche aucun état.** Peguwire affiche seulement ce qu’un programme rapporte à Herdr
Core. Un programme qui ne rapporte rien n’a pas d’état ([Agents](03-agents.md)).

**Un message est passé trop vite.** *Messages récents…* dans la palette de commandes liste les
derniers.

## Demander de l’aide

Peguwire garde un petit journal des avertissements, et de la façon dont se sont passées les
associations et les connexions, pendant une semaine. Il ne contient jamais ce qu’affichent vos
terminaux, vos clés ni vos jetons. Dans *Paramètres › Général › Journal* :

- **Tenir un journal détaillé** enregistre davantage, immédiatement, sans redémarrage. Activez-le
  quand quelque chose se passe mal, puis désactivez-le.
- **Ouvrir le dossier du journal** affiche les fichiers du journal.
- **Copier le diagnostic** copie la version, vos ordinateurs avec leurs adresses et les dernières
  lignes du journal, à coller là où vous demandez de l’aide. Aucun compte, aucune clé, aucun jeton.
