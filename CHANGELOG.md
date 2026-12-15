# Historique d’Erenshor – Nitari’s Touch

## 0.1.22 · Compatibilité avec Erenshor 27415222

- **Actualiser** et **Rechercher une mise à jour** relisent le build Steam et synchronisent le registre d’installation avec le catalogue. Le menu Mods en jeu reçoit ainsi les nouvelles validations des versions installées sans réinstaller les mods.
- Le catalogue intégré reprend les vérifications faites sur le build Steam du 15 décembre 2026. Le détail des essais figure dans [VALIDATION.md](VALIDATION.md).
- **Quest Helper 1.2.1** régénère l’index des zones. **Better Map 1.1.2** conserve l’image de la carte du monde lors des changements de zone. Ces deux mises à jour sont distribuées par le catalogue en ligne.
- **Better UI 1.4.2** est validé sur ce build. Avec la disposition d’origine du jeu, le cadre de la cible se place à côté de celui du joueur au lieu de recouvrir la minicarte.

## 0.1.21 · Fichiers de mod modifiés hors d’ENT

- Quand un fichier de mod a été remplacé en dehors d’ENT (par exemple une version de test copiée à la main), **Tout mettre à jour** ne s’arrête plus sur « Fichier modifié ou occupé ». ENT demande s’il faut le remplacer par la version officielle, puis continue. Le fichier modifié reste restaurable si la mise à jour échoue.
- Un tel fichier n’est plus pris pour un mod externe qui bloquait la nouvelle version du mod.

## 0.1.20 · Mise à jour de BepInEx sur les installations existantes

- **Tout mettre à jour** s’arrêtait sur « Fichier externe préservé : .doorstop_version » quand Doorstop était déjà là avant ENT. ENT met maintenant ces fichiers à jour avec BepInEx (Doorstop 4.5.0 → 4.6.0). Les anciens sont restaurés si la mise à jour échoue.
- Un mod n’est plus signalé « Non validé pour ce build » quand le catalogue a validé le build depuis son installation. Le menu Mods en jeu en tient compte aussi.
- Le **menu Mods en jeu** fait partie d’ENT et ne figure plus dans la liste des mods. Il est installé et mis à jour avec les mods (y compris par **Tout mettre à jour**) et retiré avec le dernier mod.

## 0.1.19 · Mettre à jour les mods après une mise à jour d’Erenshor

- Quand Erenshor est mis à jour avant que le catalogue connaisse le nouveau build, ENT propose quand même les dernières versions des mods, de BepInEx et du Menu Mods. **Tout mettre à jour** les installe. Elles restent signalées « Non validé pour ce build » jusqu’à leur vérification.
- La barre du bas n’annonce plus « Tout est à jour » quand des mods ne sont pas validés pour le build du jeu.
- `scripts/add-build.ps1 -Build <build>` ajoute un build testé à la dernière version de chaque mod, sans nouvelle version.

## 0.1.18 · Menu Mods en jeu, avertissements de version, mises à jour de BepInEx

- **ENT – Mod Menu** (nouveau mod, installé avec le premier mod) :
  - un bouton **Mods** sous Options, dans le menu Échap et dans le menu principal (aussi avec F10) ;
  - chaque mod installé, avec son interrupteur, ses modules principaux et ses réglages importants ;
  - un avertissement quand les mods, BepInEx ou ENT ne sont pas à jour pour la version du jeu.
- ENT affiche un bandeau quand Erenshor a été mis à jour au-delà du build pour lequel les mods installés ont été validés. Chaque mod concerné indique « Non validé pour ce build ».
- **BepInEx 5.4.23.6** (Doorstop 4.6.0) rejoint le catalogue. Le dossier du jeu affiche la version disponible, et **Tout mettre à jour** l’installe en gardant les mods et leurs réglages.
- `scripts/update-bepinex.ps1` vérifie qu’une nouvelle version de BepInEx convient à ENT et l’ajoute au catalogue. Le workflow **Watch BepInEx releases** ouvre une issue chaque fois qu’une nouvelle version sort.

## 0.1.17 · Les mods restent actifs après la connexion

- ENT active le réglage BepInEx `[Chainloader] HideManagerGameObject = true` dans `BepInEx/config/BepInEx.cfg` :
  - à chaque installation ou activation d’un mod ;
  - au démarrage d’ENT, pour les installations existantes ;
  - y compris quand BepInEx a été installé sans ENT.

  Sans ce réglage, BepInEx crée les mods avant la première scène du jeu. L’objet qui les fait tourner était alors effacé au chargement de l’écran de connexion : tous les mods restaient chargés mais ne faisaient plus rien. Adventure Guide masquait ce problème, qui est apparu à son retrait. Seule cette ligne du fichier est modifiée ; le reste, l’encodage et les fins de ligne sont conservés.
- Les tests en jeu utilisent une copie du jeu avec son propre dossier de sauvegardes. Ils ne peuvent plus modifier les personnages du joueur.

## 0.1.16 · Passage à Quest Helper en un clic

- Un mod retiré du catalogue n’affiche plus « Incompatibilité ». ENT indique **Remplacé par Quest Helper** pour Adventure Guide et Quest Item Advisor, ou « Retiré du catalogue » pour un autre mod. Il reste utilisable, désactivable et désinstallable.
- **Télécharger** Quest Helper n’est plus bloqué quand ces anciens mods sont installés. Après confirmation, ENT les désinstalle et installe Quest Helper dans la même opération, en gardant leurs réglages. Si le téléchargement échoue, rien n’est retiré.

## 0.1.15 · Quest Helper remplace Adventure Guide et Quest Item Advisor

- **ENT – Quest Helper 1.0.0** rejoint le catalogue :
  - guide des quêtes (touche **L**) avec étapes, recherche et filtres ;
  - sources de chaque objet, y compris dans son infobulle ;
  - flèche de navigation, avec un tracé au sol en option ;
  - marqueurs ! et ? au-dessus des personnages, et temps de réapparition des créatures ;
  - traceur de quêtes ;
  - état enregistré pour chaque personnage.

  Les quêtes et les objets sont lus directement dans le jeu : une mise à jour d’Erenshor ne les rend pas obsolètes.
- **Adventure Guide** (WoW_Much) et **Quest Item Advisor** quittent le catalogue : Quest Helper reprend leurs fonctions. S’ils sont déjà installés, ENT les affiche toujours et peut les désinstaller, réglages compris. Quest Helper ne s’installe pas en même temps que l’un d’eux.
- ENT ne modifie plus l’échelle d’interface d’Adventure Guide au démarrage.

## 0.1.14 · Réglages des mods dans ENT

- **Détails** affiche une section **Réglages** pour chaque mod installé qui a un fichier de réglages BepInEx : case à cocher pour les options activables, liste pour les valeurs imposées, champ texte sinon, avec la description, les limites et la valeur par défaut. ENT trouve le fichier par l’identifiant `[BepInPlugin]` lu dans les DLL du mod, sans charger le mod.
- **Enregistrer les réglages** ne réécrit que les lignes modifiées et conserve l’encodage, les fins de ligne et les valeurs que le jeu a pu enregistrer entre-temps. Une valeur hors limites ou inconnue est refusée. **Valeurs par défaut** et **Ouvrir le fichier** complètent la section.
- **Community Patch 1.0.1** rejoint le catalogue : correctifs du jeu de base, chacun activable dans **Détails**. Premier correctif : un personnage ne sort plus de la guilde qu’il a créée au lancement du jeu.

## 0.1.13 · Nouveaux mods sans nouvelle version d’ENT

- ENT ne contient plus de liste de mods : il affiche tout mod ajouté au catalogue en ligne, avec son logo téléchargé depuis le site (`assets/logos/<id>.png`). Ajouter un mod ou une version ne demande plus de recompiler ENT.
- Les ZIP de mods ne sont plus intégrés à ENT.exe, et une mise à jour de mod n’oblige plus à le recompiler. Chaque mod se télécharge depuis sa release GitHub, avec vérification du SHA-256. Les mods installés fonctionnent toujours hors ligne.
- ENT ignore les champs du catalogue qu’il ne connaît pas : les futures évolutions du catalogue ne bloqueront pas cette version.
- Pour les mainteneurs : `scripts/add-mod.ps1` crée le ZIP, l’entrée du catalogue et le logo en une commande. Un push sur `main` publie le mod et le catalogue, et les tests couvrent automatiquement chaque mod du catalogue.

## 0.1.12 · Bouton Actualiser

- Un bouton **↻ Actualiser** dans l’en-tête relit le dossier du jeu (build Steam, BepInEx, mods ajoutés ou retirés à la main) et le catalogue en ligne, sans redémarrer ENT. La barre d’état indique ensuite les mises à jour de mods, une nouvelle version d’ENT, ou « Tout est à jour ».

## 0.1.11 · Better Map

- **Better Map 1.1.0** rejoint le catalogue, avec son logo dans ENT et sur le site. La touche Carte du jeu ouvre une carte interactive en semi plein écran : votre zone en direct, toutes les autres zones (cartes fournies), la carte du monde du jeu cliquable, la recherche dans toutes les zones et le nombre de joueurs par zone. La minicarte du jeu affiche marchands, banque, hôtel des ventes, quêtes, point de lien, forges, sorties, donjons et membres du groupe, avec des boutons et un nom de zone plus discrets.

## 0.1.10 · Plus de place pour la liste des mods

- Le dossier du jeu, le build Steam et **Parcourir** passent dans l’en-tête, sur la même ligne que le titre et **Paramètres**. Dans une fenêtre étroite, le titre s’efface pour laisser la place au dossier.
- Les lignes de mods sont plus compactes : logo plus petit, description sur une ligne (texte complet en infobulle), boutons moins hauts. L’étiquette « Mise à jour X » disparaît : la ligne affiche déjà `0.1.0 → 0.1.1` et le bouton doré **Mettre à jour**.
- L’état, la barre de progression, **Tout mettre à jour** et **Lancer Erenshor** tiennent sur une seule barre en bas. La fenêtre s’ouvre un peu plus haute, dans la limite de l’écran.

## 0.1.9 · Position du traceur d’Adventure Guide conservée

- Le traceur de quêtes et la fenêtre d’Adventure Guide ne reviennent plus à leur position par défaut à chaque lancement du jeu. Avec l’échelle d’interface automatique, Adventure Guide réinitialisait ses fenêtres au chargement de la première zone, parce qu’Erenshor démarre dans une petite résolution avant de passer à la vôtre.
- ENT règle donc l’échelle d’Adventure Guide (`UiScale`) sur la valeur que le mode automatique choisirait pour votre résolution : 2 en 2160p, 1,33 en 1440p, 1 en 1080p. L’affichage reste identique. Ce réglage est appliqué à l’installation du mod et, pour les installations existantes, au démarrage d’ENT. Une échelle choisie à la main n’est jamais modifiée.
- Si vous changez de résolution, ajustez `UiScale` dans `BepInEx/config/wow-much.adventure-guide.cfg`, ou remettez `-1` puis redémarrez ENT.

## 0.1.8 · Textes lisibles et langue automatique

- Les boutons dorés (**Mettre à jour**, **Tout mettre à jour**), la liste déroulante de langue et les infobulles affichent un texte foncé sur fond clair, ou clair sur fond sombre. Plus de texte clair sur fond blanc.
- ENT et le site s’affichent en français sur un système ou un navigateur en français, et en anglais dans tous les autres cas. Le choix reste modifiable dans **Paramètres**, et le site a un bouton FR/EN mémorisé.

## 0.1.7 · Mises à jour des mods visibles

- Un mod installé qui a une nouvelle version affiche une étiquette dorée « Mise à jour X » et un bouton **Mettre à jour** sur sa ligne, pour le mettre à jour seul.
- **Tout mettre à jour (N)** indique le nombre de mises à jour disponibles et n’installe que celles-ci. Le bouton est grisé quand tout est à jour, et son infobulle liste les mods concernés.
- À l’ouverture, la barre d’état annonce les mises à jour de mods disponibles. Dans **Détails**, le bouton devient « Mettre à jour vers X » ou « Vérifier / réparer ».

## 0.1.6 · Mise à jour facile et moins de fichiers

- Un bandeau annonce chaque nouvelle version d’ENT avec ses notes. **Mettre à jour maintenant** télécharge, vérifie le SHA-256, remplace ENT.exe sur place et redémarre. Option **Installer automatiquement les nouvelles versions au démarrage** et bouton **Rechercher une mise à jour** dans Paramètres.
- La mise à jour ne copie plus l’exécutable dans `%LOCALAPPDATA%` et ne le garde plus en cache. Si la nouvelle version ne démarre pas, l’ancienne est remise en place.
- Chaque mod garde au plus deux archives dans le dossier `ENT` du jeu : la version installée et celle de **Restaurer**. Les plus anciennes sont remplacées, et la désinstallation supprime les archives du mod.
- Le cache ne conserve que l’archive BepInEx utilisée. Le fichier de verrou, les dossiers de plugins vides, le dossier `.ent` vide et les restes des anciennes mises à jour sont supprimés. Le journal tient dans un seul fichier.

## 0.1.5 · Logos des mods

- Chaque mod a son logo dans ENT et sur le site. Adventure Guide conserve l’icône officielle de WoW_Much.
- Sur le site, les logos remplacent les anciennes illustrations des cartes de mods.

## 0.1.4 · Adventure Guide et boutons plus clairs

- Ajout du paquet BepInEx d’Adventure Guide par WoW_Much pour Erenshor 0.8. [Site officiel](https://erenshor.compendiums.org/adventure-guide) · [Thunderstore](https://thunderstore.io/c/erenshor/p/WoW_Much/AdventureGuide/)
- L’état affiche « Activé » ou « Désactivé ». Le bouton affiche l’action disponible, « Activer » ou « Désactiver ».

## 0.1.3 · Actions par mod

- Téléchargement et installation par ligne. Le bouton d’état active ou désactive un mod déjà installé.
- Archives ZIP conservées dans le dossier ENT à la racine du jeu.
- Compatibilité avec Steam 27151748 et fenêtre centrée dans la zone de travail de l’écran.

## 0.1.2 · Installation simplifiée

- Le catalogue affiche uniquement les mods disponibles et ceux déjà installés.
- Les mods compatibles se sélectionnent dès l’ouverture. La compatibilité reste vérifiée avec le build Steam.

## 0.1.1 · Quatre mods installables

- Enhanced Chat, Quest Item Advisor, Buff & Debuff Tooltips et Spell Queue sur le canal expérimental, pour le build Steam 27121488.
- Activation du canal expérimental depuis la liste des mods et téléchargement d’un ZIP depuis sa fiche.
- Installation automatique de BepInEx si nécessaire.

## 0.1.0 · Première compilation locale

- Interface Windows bilingue et détection de bibliothèques Steam sur plusieurs disques.
- Installation transactionnelle de paquets, inventaire de propriété, activation, désactivation et restauration.
- BepInEx 5.4.23.5 issu de la release officielle et disponible via le canal expérimental pour le build Steam 27121488.
- Cache de catalogue hors connexion et remplacement du gestionnaire avec restauration si le nouveau processus ne démarre pas.
- Site statique et automatisations de compilation, catalogue et publication. Les versions des mods et la première publication GitHub restent à fournir.

