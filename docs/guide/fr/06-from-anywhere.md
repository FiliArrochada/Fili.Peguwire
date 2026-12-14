# Joindre votre ordinateur de partout

Hors de chez vous, votre téléphone est sur un autre réseau et ne peut pas joindre l’adresse de votre
ordinateur sur votre Wi-Fi. Deux solutions.

## Un VPN (la solution facile)

Un VPN comme **ZeroTier** ou **Tailscale** met vos appareils sur un même réseau privé, où qu’ils
soient.

1. Installez le même VPN sur l’ordinateur et sur le téléphone, faites-les rejoindre le même réseau,
   et laissez-le tourner.
2. Sur l’ordinateur, choisissez *Associer › Donner accès*, et sous **Où est l’autre appareil ?**
   choisissez **Hors de chez vous**. Peguwire remplit l’adresse VPN de l’ordinateur et indique quel
   VPN il a trouvé.
3. Associez comme d’habitude : [Associer un téléphone](05-pair-a-phone.md).

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/pair-away-light.png">
  <img alt="Hors de chez vous : l’adresse ZeroTier de l’ordinateur est remplie" src="images/pair-away-dark.png">
</picture>

Peguwire reconnaît ZeroTier, Tailscale, WireGuard, NetBird, Nebula et Hamachi. Si l’ordinateur n’est
sur aucun d’eux, *Hors de chez vous* indique ce qu’il faut à la place.

**Un téléphone déjà associé à la maison** garde l’adresse de la maison. Pour l’utiliser à
l’extérieur, associez-le de nouveau avec *Hors de chez vous*, ce qui ajoute l’ordinateur une seconde
fois sous son adresse VPN.

**Si la connexion se fige avec ZeroTier** (elle se connecte, puis n’affiche rien), réduisez le MTU
de l’adaptateur ZeroTier de l’ordinateur. Sous Windows, dans une invite administrateur :

```
netsh interface ipv4 set subinterface "<ZeroTier adapter name>" mtu=1400 store=persistent
```

## Un relais

Un relais est un petit serveur que vous faites tourner vous-même, sur une machine que les deux
appareils peuvent joindre (un VPS, ou un serveur à la maison avec un port redirigé). L’ordinateur et
le téléphone ne font que s’y connecter vers l’extérieur, donc rien ne s’ouvre sur l’ordinateur. Le
relais transmet des octets chiffrés qu’il ne peut pas lire.

En installer un demande un nom de domaine et un proxy inverse. Voir
[Faire tourner un relais](../../relay.md). Ensuite :

1. Sur l’ordinateur, choisissez *Associer › Donner accès*, puis *Se connecter par › Relais*.
2. Saisissez l’adresse du relais (`https://relay.example.org`) et la clé du relais que vous avez
   définie en le déployant.
3. Associez comme d’habitude. Le téléphone joint l’ordinateur par le relais de partout, tant que
   Peguwire est ouvert sur l’ordinateur.

## Une autre voie : une connexion

Un ordinateur que vous joignez déjà avec votre propre configuration SSH (un hôte de rebond, WSL, un
script) peut être ajouté sans association : *Paramètres › Connexions*, un nom, et une commande qui
lance la connexion de Herdr Core, comme `ssh box hc connect --session work`. Si ssh demande un mot de
passe ou de faire confiance à un nouvel ordinateur, Peguwire affiche sa question et ne garde aucune
copie de votre réponse.

<picture>
  <source media="(prefers-color-scheme: light)" srcset="images/settings-connections-light.png">
  <img alt="Paramètres › Connexions" src="images/settings-connections-dark.png">
</picture>

Suite : [Un navigateur web, ou le Bureau à distance](07-browser-and-remote-desktop.md).
