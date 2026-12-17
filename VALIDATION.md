# Validation d’ENT

## Steam 27450925 · 17 décembre 2026

Essais sur des copies isolées du jeu (sauvegardes et PlayerPrefs à part, identifiant Steam 480), BepInEx 5.4.23.6 avec son point d’entrée par défaut, chaque mod avec tous les autres installés. Le code du jeu change dans la gestion des SimPlayers (groupes, équipement, rôle de tank) ; aucun élément utilisé par un mod n’a disparu (`scripts/game-diff.ps1`). 25 zones ont changé.

| Composant | Vérification sur 27450925 |
| --- | --- |
| Quest Helper 1.2.2 | Données du monde régénérées. Smoke réussi seul et avec la suite. |
| Better Map 1.1.3 | Cartes régénérées : 17 zones aux repères modifiés, nouvelle carte du Plan de Fernalla. Cartes, repères, zoom et minicarte à Stowaway, Glowmere et Azure. |
| Better UI 1.4.2 | Smoke complet avec la suite, PlayerPrefs du joueur en 3840 × 2160. Un premier passage a vu 4 barres de nom sur 7 revenir après le mur (monstres en mouvement) ; le second, 7 sur 7. |
| Better Inventory 1.2.3 | Sacs, banque, enchères et inspection. Le test vide maintenant lui-même des emplacements du SimPlayer inspecté : ce build les équipe tous. |
| Enhanced Chat 1.2.0, Spell Queue 1.0.3, Floating Text 1.0.1, Buff & Debuff Tooltips 1.0.1 | Smokes réussis avec la suite. |
| Community Patch 1.2.0 | Ciblage Tab. Caméra en conditions réelles (clics et touches) réussie sur 27415222 ; ses méthodes n’ont pas changé depuis. |
| Mod Menu 1.0.0 | Boutons, fenêtre, réglages et avertissements avec le catalogue validant ce build. |

## ENT 0.1.22 · Steam 27415222 · 15 décembre 2026

Essais sur une copie d’Erenshor avec un profil Unity distinct et l’identifiant Steam de test 480. Les ZIP ont été vérifiés avec les SHA-256 du catalogue. BepInEx 5.4.23.6 avec Doorstop 4.6.0 a chargé les dix plugins de la suite.

| Composant | Vérification sur 27415222 |
| --- | --- |
| Enhanced Chat 1.2.0 | Rendu, routage, saisie et filtres de la touche Échap. |
| Buff & Debuff Tooltips 1.0.1 | Hooks sur les icônes du joueur et de la cible, contenu bilingue, durée et affichage au survol. |
| Spell Queue 1.0.3 | Sorts lancés en jeu, mise en file, interruption et recharge globale. |
| Community Patch 1.2.0 | Ciblage Tab et Maj+Tab, ordre des ennemis, combat et cible unique. Correctif de caméra chargé, essai interactif de la caméra en attente. |
| Better Inventory 1.2.3 | Sacs, banque, enchères et inspection. |
| Quest Helper 1.2.1 | Index régénéré sur ce build, dont Glowmere. Guide, onglet À rendre, traceur, navigation et infobulles testés avec la suite. |
| Floating Text 1.0.1 | Bulles, couleurs, filtrage des messages, disparition en combat et au changement de zone. |
| Mod Menu 1.0.0 | Boutons dans les menus principal et Échap, réglages, avertissements et mise à jour disponible dans le catalogue. |
| Better UI 1.4.2 | Smoke complet réussi avec toute la suite, sur les PlayerPrefs du joueur en 3840 × 2160 : modules, cadres, barres de nom, mode édition, fenêtres et poignées. Le cadre de cible ne recouvre plus la minicarte avec la disposition d’origine du jeu. Les quatre échecs restants en profil vierge 1920 × 1080 (minuteur d’effet, poignées Skills, Spellbook et Trade) se produisent aussi sur l’ancien build 27151748 : les éléments du HUD n’y ont pas de canvas actif. Ce sont des artefacts du profil de test, pas du jeu. |
| Better Map 1.1.2 | L’image native de la carte du monde reste disponible après le chargement des zones. Cartes, repères, zoom et minicarte vérifiés à Stowaway, Glowmere et Azure. |

Le lanceur vérifie l’installation des paquets locaux sur le plus récent build du catalogue et sur le build historique 27121488. Les tests de transaction couvrent aussi la synchronisation du registre quand le catalogue valide un build après l’installation d’un mod.

## ENT 0.1.18 · menu Mods en jeu · avertissements de version · BepInEx 5.4.23.6

Vérifications effectuées les 10 et 11 décembre 2026.

- **En jeu**, sur une copie isolée (sauvegardes propres, app id 480, succès bloqués), avec BepInEx 5.4.23.6, Better UI, Quest Helper, Community Patch et Mod Menu, à 1920 × 1080 et 3840 × 2160 (`mods/mod-menu/tests/run-smoke.ps1 -Windowed -BepInExZip …`) :
  - **Menu Échap :** le bouton **Mods (!)** est placé sous Options. Ce qui suit descend d’un rang, le panneau et ses cadres s’allongent, et rien ne se chevauche.
  - **Menu principal :** le bouton rejoint la rangée du bas, après Options. Les cinq boutons se partagent la largeur de la rangée sans toucher la case « Use Gamepad ».
  - **Fenêtre :** elle liste chaque mod, avec ses modules et ses réglages, y compris le fichier de réglages propre à Quest Helper. Les positions déplacées à la souris sont masquées. Les textes existent en anglais et en français.
  - **Comportement :** les touches du jeu sont bloquées pendant que la fenêtre est ouverte, et Échap revient au menu Échap. Un réglage changé est écrit dans le `.cfg` du mod.
  - **Avertissements :** une version de mod non validée pour le build, une mise à jour de mod disponible et ENT en retard sont signalés au menu principal et dans la fenêtre.
  - **BepInEx 5.4.23.6 :** il charge tous les mods, et ils restent actifs après le chargement d’une zone.
- **ENT :**
  - le bandeau orange s’affiche pour un build Steam fictif (27999999) ;
  - les lignes des mods concernés indiquent « ⚠ Non validé pour ce build » ;
  - l’en-tête affiche « BepInEx 5.4.23.5 (ENT) → 5.4.23.6 ».
- **Mise à jour de BepInEx :**
  - `scripts/update-bepinex.ps1` a vérifié le ZIP officiel de la 5.4.23.6 : fichiers, version, démarrage Doorstop, `HideManagerGameObject` et `Preloader.Entrypoint` ;
  - `Tests verify-loader-upgrade` réussit : de la 5.4.23.5 à la 5.4.23.6 par « Tout mettre à jour », le mod, ses réglages et `BepInEx.cfg` sont gardés, et la désinstallation complète laisse le jeu propre ;
  - la suite complète des tests ENT réussit avec la 5.4.23.6.

## ENT 0.1.17 · mods actifs après la connexion · tests isolés des sauvegardes

Vérifications effectuées le 6 décembre 2026.

- **Origine.** Signalé par Nitari : après relance du jeu, les mods ne faisaient plus rien. Le point d’entrée par défaut de BepInEx 5.4.23 (`UnityEngine.CoreModule.dll / Application / .cctor`) crée les mods avant la première scène. Leur objet commun n’appartient à aucune scène, et Unity le libère avec les ressources inutilisées au chargement de l’écran de connexion. Les patchs Harmony continuent de fonctionner, mais pas les Update. Adventure Guide (`hideFlags = HideAndDontSave`) protégeait cet objet pour tous les mods. Les anciens tests en jeu utilisaient un autre point d’entrée (`MainMenu.Start`), qui cachait le problème.
- **Tests d’intégration.** Les tests ENT passent. Nouveaux tests :
  - le réglage est actif après une installation propre ;
  - il est aussi actif avec un BepInEx externe ;
  - un `BepInEx.cfg` existant réglé à `false` est corrigé au démarrage d’ENT (`Maintain`) ;
  - seule la ligne de la section `[Chainloader]` change ; le même nom de clé dans une autre section n’est pas touché ;
  - une section ou une clé manquante est ajoutée ;
  - le BOM et les fins de ligne CRLF ou LF sont conservés ;
  - un fichier déjà correct n’est pas réécrit.
- **Preuve en jeu.** Copie isolée sur Steam 27151748, sans rendu graphique, app id 480, succès bloqués, avec le point d’entrée par défaut, Quest Helper compilé **sans** sa propre protection et les 7 autres mods du catalogue :
  - avec le réglage d’ENT, les 9 plugins tournent encore après le chargement des zones, `RESULT: PASS` ;
  - sans le réglage, les 9 plugins sont arrêtés, `RESULT: FAIL (10)` : c’est le problème signalé.

  Quest Helper 1.0.1 normal : `RESULT: PASS` seul (104 µs par image) et avec la suite (102 µs).
- **Sauvegardes.** Les anciennes copies de test partageaient `AppData\LocalLow\Burgee Media\Erenshor` avec le jeu du joueur, et un test a réécrit un personnage. `scripts/new-test-game.ps1` donne maintenant à chaque copie son propre `globalgamemanagers`, avec l’éditeur renommé `ENTSmokeTest`. Ses sauvegardes vont dans `LocalLow\ENTSmokeTest` et ses PlayerPrefs dans `HKCU\Software\ENTSmokeTest`. Le plugin de test s’arrête si le chemin des sauvegardes contient encore « Burgee Media ». Pendant les quatre lancements de vérification : 0 fichier modifié dans les sauvegardes du joueur, registre du jeu inchangé.

## ENT 0.1.16 · remplacement des mods retirés

Vérifications effectuées le 6 décembre 2026.

- **Tests d’intégration.** Les tests ENT passent. Nouveaux tests :
  - un mod installé puis retiré du catalogue est reconnu comme remplacé par le mod du catalogue qui le cite dans ses conflits ;
  - ce mod de remplacement n’est plus signalé incompatible ;
  - un téléchargement corrompu laisse l’ancien mod en place ;
  - l’installation réussie retire l’ancien mod (fichiers et reçu) et installe le nouveau dans la même transaction.
- **Origine.** Capture d’ENT 0.1.15 envoyée par Nitari : Quest Item Advisor et Adventure Guide étaient affichés « Incompatibilité », car le résolveur refuse un composant absent du catalogue. Quest Helper était bloqué par son conflit avec eux.
- **Non testé.** L’affichage de la fenêtre avec ces mods installés n’a pas été capturé dans une copie de test.

## ENT 0.1.15 · Quest Helper 1.0.0 · retrait d’Adventure Guide et de Quest Item Advisor

Vérifications effectuées le 6 décembre 2026.

- **Tests d’intégration.** Les tests ENT passent avec le BepInEx de test. Le catalogue est valide avec 9 composants. Le code propre à Adventure Guide (échelle d’interface) est retiré. Le fichier `wow-much.adventure-guide.cfg` reste supprimable, pour qu’une installation existante se désinstalle avec ses réglages. Les tests qui utilisaient Quest Item Advisor utilisent maintenant Buff & Debuff Tooltips et Community Patch.
- **Mods retirés.** ENT affiche les mods installés à partir de son reçu, même absents du catalogue, et le résolveur reprend leur version installée. Quest Helper déclare un conflit avec `quest-item-advisor`, `adventure-guide` et leurs DLL (`ENT.QuestItemAdvisor`, `AdventureGuide`), installées par ENT ou à la main.
- **Quest Helper, test en jeu.** Copie isolée sur Steam 27151748, sans rendu graphique, app id 480, succès bloqués :
  - seul, `RESULT: PASS` en 64 µs par image ;
  - avec Enhanced Chat 1.1.0, Buff & Debuff Tooltips 1.0.1, Spell Queue 1.0.2, Better Map 1.1.1, Community Patch 1.0.1, Better UI 1.0.1 et Better Inventory 1.0.0, `RESULT: PASS` en 64 µs par image.

  Couverture : 203 quêtes, 969 personnages, 48 zones, 225 objets demandés sur 244 avec une source. Testés : marqueurs, suivi automatique, flèche et tracé au sol, navigation entre zones, guide, recherche, français, infobulle d’objet, sortie du traceur à la fin d’une quête, état par personnage, corrections de `overrides.txt`.
- **Non testé.** Une vraie partie avec rendu graphique.

## ENT 0.1.14 · réglages des mods · Community Patch 1.0.1

Vérifications effectuées le 6 décembre 2026.

- **Tests d’intégration.** `scripts/build.ps1` passe. Nouveaux tests : lecture d’un fichier BepInEx (booléen, nombre avec limites et virgule française, valeurs imposées, valeurs multiples traitées en texte, clé avec espace, valeur contenant `=`), enregistrement qui ne réécrit que la ligne modifiée en gardant BOM, CRLF et une valeur changée par le jeu entre-temps, refus d’une valeur hors limites sans rien écrire. Pour chaque mod installé par la suite, le GUID `[BepInPlugin]` est lu dans sa DLL et son fichier de réglages est trouvé, ainsi que les fichiers déclarés par sa release (Enhanced Chat, Quest Item Advisor).
- **Vrais fichiers.** Les sept fichiers de réglages de l’installation de Nitari (Better Map, Buff & Debuff Tooltips, Community Patch, Enhanced Chat, Spell Queue, Adventure Guide, BepInEx) sont lus sans erreur, en lecture seule.
- **Interface.** Copie de test `ENT_SIDE_BY_SIDE` pilotée par automatisation d’interface Windows, captures PrintWindow : **Détails** de Community Patch affiche la case « Keep player guild on load » cochée avec sa description ; Better Map et Buff & Debuff Tooltips affichent leurs champs aux couleurs du thème avec limites et valeurs par défaut. Aucun enregistrement n’a été fait sur l’installation réelle.
- **Community Patch.** Au lancement réel du 5 décembre (22:35), le personnage est resté dans sa guilde, mais le jeu avait chargé les guildes avant le personnage : le correctif n’a pas eu à agir et a écrit un avertissement inutile, supprimé en 1.0.1. Le cas où le personnage arrive avant les guildes n’a pas encore été observé avec le correctif.

## ENT 0.1.13 · mods pilotés par le catalogue

Vérifications effectuées le 5 décembre 2026.

- **Tests d’intégration.** `scripts/build.ps1` passe. La suite hors ligne n’a plus de liste de mods : elle installe chaque mod du catalogue compatible avec le build de test et dont l’archive est dans `distribution/packages`, servie comme sa release GitHub (Enhanced Chat, Quest Item Advisor, Buff & Debuff Tooltips et Spell Queue en build 27121488).
- **Installation publique (`Tests install-public-mods`).** Elle prend le build le plus récent du catalogue (27151748) et installe depuis GitHub les six mods publiés, dont Better Map et Adventure Guide, sans liste codée en dur. `seed-outdated …-verify` passe aussi, avec des versions lues dans le catalogue.
- **`scripts/add-mod.ps1`.** Essai avec un mod factice `demo-mod` 1.0.0 : ZIP créé dans `distribution/packages`, JSON de release, assembly détecté, entrée ajoutée au catalogue, logo copié, catalogue validé. Le catalogue et les fichiers ont ensuite été restaurés.
- **Logo téléchargé.** Une compilation de test sans `better-map.png` intégré (vérifié dans les ressources de l’exécutable) affiche quand même le logo de Better Map, chargé depuis `nitarii.github.io`.
- **Site.** Les six logos s’affichent par la règle de nommage, y compris le PNG de repli d’Adventure Guide.
- **Non testé.** La publication déclenchée par un push sur `main` qui ne modifie que le catalogue : elle sera exercée par le prochain mod publié.

## ENT 0.1.12 · bouton Actualiser

Vérifications effectuées le 5 décembre 2026. Les tests d’intégration de `scripts/build.ps1` passent.

- Sur le jeu de test `seed-outdated`, le bouton **↻ Actualiser** apparaît entre le dossier du jeu et **Paramètres** (capture PrintWindow). Un plugin copié à la main dans `BepInEx/plugins` apparaît dans « Mods externes » après un clic, sans redémarrer, et disparaît au clic suivant une fois retiré (automatisation d’interface Windows). La barre d’état affiche ensuite « 3 mises à jour de mods disponibles ».

## ENT 0.1.11 et Better Map 1.1.0

Vérifications effectuées le 5 décembre 2026. Les tests d’intégration de `scripts/build.ps1` passent avec le catalogue contenant Better Map.

- **Copie isolée du jeu (Steam 27151748, rendu D3D11 en batchmode).** Le test du mod réussit dans Stowaway, Port Azure, Elderstone et un portail sans image du jeu, avec Adventure Guide et les autres mods ENT chargés : carte de zone, carte du monde, recherche, fenêtre déplaçable et redimensionnable, Échap, icônes de la minicarte (rotation, infobulles, coût par image de 0,001 à 0,011 ms), boutons réduits et nom de zone sur la bordure. Aucun préfixe n’est un transpiler. Steam est coupé et les succès bloqués pendant ces essais (app id 480).
- **Logo.** Généré par `scripts/build-logos.ps1` (SVG pour le site, PNG embarqué dans ENT.exe).
- **Non testé.** Installation de Better Map par ENT depuis la release publique (à vérifier avec `Tests install-public-mods` après publication).

## ENT 0.1.10 · disposition compacte

Vérifications effectuées le 5 décembre 2026. Les tests d’intégration de `scripts/build.ps1` passent.

- **Captures (PrintWindow, écran à 175 %) sur le jeu de test `seed-outdated`.** À la taille d’ouverture, l’en-tête tient sur une ligne : titre, dossier du jeu avec build Steam et **Parcourir**, puis **Paramètres**. Les cinq mods s’affichent sans défilement, avec une grande marge libre. La barre du bas réunit **Tout mettre à jour (3)**, l’état, la progression et **Lancer Erenshor**.
- **Largeur minimale (860).** Le titre s’efface, le dossier du jeu garde la largeur. Les quatre boutons des lignes restent entiers, et seules les descriptions sont tronquées, avec le texte complet en infobulle.
- La copie de test a été compilée avec `-p:DefineConstants=ENT_SIDE_BY_SIDE` pour tourner à côté d’un ENT déjà ouvert. Les builds publiés n’utilisent pas cette option.

## ENT 0.1.9 · position du traceur d’Adventure Guide

Vérifications effectuées le 5 décembre 2026. Les tests d’intégration de `scripts/build.ps1` passent.

- **Cause.** Lecture de l’IL d’Adventure Guide 2026.1201.0 : avec `UiScale = -1`, l’échelle calculée au démarrage du plugin (résolution Unity par défaut, 1024×768) diffère de celle recalculée au chargement de la première zone (2160p : 2,00). Ce changement relance la réinitialisation des fenêtres, qui replace le traceur et le guide à leur position par défaut et l’enregistre dans `imgui.ini`. Le journal BepInEx d’une vraie partie contient « UI scale changed to 2,00 ».
- **Tests d’intégration.** Réécriture de la config (valeur automatique remplacée sur place, section `[General]` ajoutée ou complétée, échelle du joueur conservée), installation qui crée la config, démarrage d’ENT qui corrige une installation existante, désinstallation avec suppression des réglages.
- **Copie isolée.** Sur Steam 27151748 sans rendu graphique, BepInEx lit la config minimale créée par ENT et la complète en gardant `UiScale = 2`. Adventure Guide n’y démarre pas entièrement, car cette copie contient encore Enhanced Chat 1.0.0.
- **Non testé.** Le traceur déplacé puis retrouvé à sa place après redémarrage, dans une vraie partie installée par ENT 0.1.9.

## Mods · Quest Item Advisor 0.1.4

Vérifications effectuées le 5 décembre 2026.

- **Nouveauté.** Les quêtes terminées ne sont plus affichées. Les quêtes pas encore faites, en cours ou répétables restent ; si aucune ne reste pour un objet, l’encadré n’est pas ajouté.
- **Copie isolée.** Sur Steam 27151748 sans rendu graphique, le test du mod réussit avec et sans Adventure Guide, avec Enhanced Chat 1.1.0, Spell Queue 1.0.2 et Buff & Debuff Tooltips 1.0.1 chargés. Le journal BepInEx ne contient aucune alerte ni erreur.
- **ENT.** Le gestionnaire embarque Quest Item Advisor 0.1.4.
- **Non testé.** Le rendu dans une vraie partie.

## Mods · Enhanced Chat 1.1.0

Vérifications effectuées le 5 décembre 2026.

- **Nouveautés.** Les onglets au-dessus du chat s’estompent quand la souris est hors de la fenêtre (15 % par défaut, réglable dans Options du chat). Les fenêtres se redimensionnent par le bord droit, le bord haut ou le coin supérieur droit.
- **Copie isolée.** Sur Steam 27151748 sans rendu graphique, un plugin de test charge l’interface du jeu et vérifie le fondu, le redimensionnement, la taille minimale, la limite d’écran, l’enregistrement de la taille et le verrouillage. Le journal BepInEx ne contient aucune alerte ni erreur.
- **ENT.** Le gestionnaire embarque Enhanced Chat 1.1.0.
- **Non testé.** Le rendu et la souris réelle dans une vraie partie.

## Mods · Quest Item Advisor 0.1.3, Buff & Debuff Tooltips 1.0.1

Vérifications effectuées le 5 décembre 2026.

- **Langue.** Erenshor n’a pas de traduction : le jeu est en anglais. Le réglage automatique des deux mods suit désormais le jeu (anglais) au lieu de la langue de Windows. `Language = French` reste disponible.
- **Partie réelle.** Avec Enhanced Chat 1.0.1, Spell Queue 1.0.2, Buff & Debuff Tooltips, Quest Item Advisor et Adventure Guide 2026.1201.0, en jeu avec rendu graphique : L ouvre et ferme le guide, y compris après avoir ouvert le chat avec Entrée, tapé du texte et fermé avec Échap. Suivre une quête affiche le traceur. K ouvre aussi le livre de sorts du jeu, qui utilise la même touche.
- **Copie isolée.** Les tests d’Enhanced Chat et de Quest Item Advisor réussissent avec et sans Adventure Guide, sur Steam 27151748 sans rendu graphique. Le journal BepInEx ne contient aucune alerte ni erreur.
- **ENT.** Les tests d’intégration hors ligne passent. Le gestionnaire embarque Quest Item Advisor 0.1.3 et Buff & Debuff Tooltips 1.0.1.

## Mods · Enhanced Chat 1.0.1, Quest Item Advisor 0.1.2, Spell Queue 1.0.2

Vérifications effectuées le 5 décembre 2026 sur une copie isolée d’Erenshor Steam 27151748, lancée sans rendu graphique avec BepInEx 5.4.23.5. Les DLL testées sont celles des ZIP publiés.

- **Conflit corrigé.** Avec Enhanced Chat 1.0.0, Adventure Guide 2026.1201.0 ne démarrait pas : les deux mods modifient la touche Échap dans `GameManager.Update`, et Enhanced Chat retirait l’appel qu’Adventure Guide cherche. Avec la 1.0.1, Adventure Guide démarre, et les instructions finales contiennent son hook suivi du filtre d’Enhanced Chat.
- **Tests en jeu.** Les tests d’Enhanced Chat et de Quest Item Advisor réussissent avec et sans Adventure Guide. Le journal BepInEx ne contient aucune alerte ni erreur. Buff & Debuff Tooltips 1.0.0, inchangé, est chargé dans les mêmes essais.
- **Mesure.** Une actualisation de la description d’objet sans changement coûte environ 2 µs, contre environ 14 µs pour une reconstruction du texte.
- **Spell Queue.** Les 9 scénarios isolés de la file d’attente réussissent avec la 1.0.2, qui se charge en jeu.
- **ENT.** `scripts/build.ps1` passe. Le gestionnaire embarque désormais Enhanced Chat 1.0.1, Quest Item Advisor 0.1.2 et Spell Queue 1.0.2.
- **Non testé.** Une vraie partie avec rendu graphique, la saisie dans le chat et la touche Échap avec la fenêtre d’Adventure Guide ouverte.
## ENT 0.1.8 · lisibilité et langue

Vérifications effectuées le 5 décembre 2026. Les tests d’intégration de `scripts/build.ps1` passent.

- **Captures de fenêtres (PrintWindow) sur le jeu de test `seed-outdated`.** Les boutons dorés **Mettre à jour** et **Tout mettre à jour (2)** ont un texte foncé. La liste déroulante de langue, ouverte, affiche ses trois choix en texte foncé sur fond clair. Les fenêtres principale et Paramètres gardent un texte clair sur fond sombre. Le bouton **Tout mettre à jour** grisé reste dans le thème sombre.
- **Langue.** Sur ce Windows en français, le réglage par défaut « Langue de Windows (français, sinon anglais) » affiche ENT en français. Le site, servi localement, s’affiche en français pour un navigateur `fr-*` et en anglais pour toute autre langue. Le bouton FR/EN bascule la page et mémorise le choix.

## ENT 0.1.7 · mises à jour des mods

Vérifications effectuées le 5 décembre 2026. Les tests d’intégration de `scripts/build.ps1` passent.

- **Jeu de test.** `Ent.Tests seed-outdated` crée un jeu factice en build 27121488 et y installe les versions publiques Spell Queue 1.0.0, Quest Item Advisor 0.1.0 et Enhanced Chat 1.0.0. Mettre à jour Spell Queue seul laisse Quest Item Advisor en 0.1.0. La mise à jour suivante l’amène en 0.1.1. Les archives `1.0.0` et `1.0.1` restent toutes les deux pour **Restaurer**.
- **Interface sur ce jeu, pilotée par l’automatisation d’interface Windows.** Les lignes affichent `0.1.0 → 0.1.1` et `1.0.0 → 1.0.1`, l’étiquette « Mise à jour X » et le bouton **Mettre à jour**. La barre d’état indique « 2 mises à jour de mods disponibles » et le bouton du bas « Tout mettre à jour (2) ». **Mettre à jour** sur Spell Queue n’a changé que ce mod, et le compteur est passé à 1. **Tout mettre à jour** a terminé la dernière mise à jour puis s’est grisé. Sur un second jeu de test, **Tout mettre à jour (2)** a installé les deux mises à jour en un clic.

## ENT 0.1.6 · mise à jour sur place et nettoyage des fichiers

Vérifications effectuées le 5 décembre 2026 sur Windows x64 avec le SDK .NET 10.0.404.

- **Tests d’intégration.** `scripts/build.ps1` passe avec le vrai ZIP BepInEx 5.4.23.5. Les nouveaux contrôles portent sur plusieurs points. Le verrou d’opération disparaît après chaque opération, et aucun dossier `staging` ne subsiste. Le cache ne garde que l’archive BepInEx. Désactiver ou réactiver un mod ne laisse pas de dossier vide. Une mise à jour garde l’archive installée et la précédente, puis remplace les plus anciennes. La désinstallation supprime les archives du mod mais conserve un ZIP inconnu. Après retrait de la suite, il ne reste ni dossier `ENT`, ni `.ent`, ni `BepInEx/plugins/ENT`.
- **Nouveau mécanisme (`tests/test-self-update.ps1`).** Une 0.1.6 remplacée par une compilation 0.1.7 via `--apply-update` redémarre en 0.1.7. `ENT.exe.old` disparaît, et aucun autre fichier ne reste à côté d’ENT.exe. Un programme x64 qui ne signale pas son démarrage provoque la remise en place de l’original. Une empreinte SHA-256 fausse laisse l’original intact.
- **Passage depuis la 0.1.5 publique (`tests/test-legacy-update.ps1`).** Le worker de la 0.1.5 remplace l’exécutable par la 0.1.6, qui confirme son démarrage puis supprime le dossier `%LOCALAPPDATA%/Nitari/ENT/updates`. Les scénarios d’échec restaurent toujours la 0.1.5.
- **Interface.** Une compilation marquée 0.1.0, avec des données isolées, affiche le bandeau « ENT 0.1.5 est disponible » avec les notes du catalogue public et les boutons **Mettre à jour maintenant** et **Plus tard**. Le texte a été lu par l’automatisation d’interface Windows, sans capture d’écran. Au démarrage, le nettoyage a retiré de l’installation réelle `operation.lock` et les dossiers de plugins vides. Les mods désactivés, le registre et les archives sont restés intacts.
- **Non testé.** Le clic réel sur **Mettre à jour maintenant** contre GitHub n’a pas été essayé : il faudra une 0.1.7 publiée. Le téléchargement emprunte le même chemin vérifié que les mods, et le remplacement est celui testé via `--apply-update`.

## ENT 0.1.4 · publication du 5 décembre 2026

- Les workflows **Build and verify ENT**, **Publish ENT and catalog** et **Deploy ENT website** du commit `e7719b3` ont réussi. [Workflow de publication](https://github.com/Nitarii/Erenshor-Nitaris-Touch/actions/workflows/publish.yml)
- L’EXE public de la release `ent-v0.1.4` a été téléchargé. Sa version de fichier est 0.1.4.0, et son SHA-256 (`d0d2485a…4577c`) est identique à `ENT.exe.sha256` et à l’entrée `manager` du catalogue public. Le gestionnaire téléchargé démarre et ouvre sa fenêtre.
- Le catalogue public de la release `catalog` est identique à `distribution/catalog.json`, en dehors de l’entrée `manager` générée à la publication. Il annonce BepInEx 5.4.23.5, Enhanced Chat 1.0.0, Quest Item Advisor 0.1.1, Buff & Debuff Tooltips 1.0.0, Spell Queue 1.0.1 et Adventure Guide 2026.1201.0.
- La release `mod-adventure-guide-v2026.1201.0` contient le ZIP d’origine, son SHA-256 et la licence MIT. Le site déployé charge le catalogue 0.1.4 avec Adventure Guide.
- Sur une copie isolée du build Steam 27151748, lancée sans rendu graphique, BepInEx 5.4.23.5 a démarré et chargé les quatre mods : Enhanced Chat 1.0.0, Spell Queue 1.0.1, Buff & Debuff Tooltips 1.0.0 et Quest Item Advisor 0.1.1 (index de 226 rôles de quête). Le chargement s’est terminé sans erreur de plugin.
- Sur l’installation réelle, les quatre mods sont installés par ENT et désactivés. Le registre `.ent/receipt.json` est cohérent et aucun journal de transaction n’est en attente.

## ENT 0.1.0 · validation locale

Vérifications effectuées le 4 décembre 2026 sur Windows x64, avec SDK .NET 10.0.404. La compilation WPF a produit `artifacts/ENT.exe` en mode autonome, fichier unique, version de fichier 0.1.0.0. L’empreinte calculée sur le fichier livré correspond à `artifacts/ENT.exe.sha256`.

## Détection du jeu et du chargeur

- Détection Steam réussie sur le disque F: via le manifeste de l’application 2382520. Build 27121488 et Unity 2021.3.45f2 confirmés. Les exécutables PE et le runtime Mono indiquent Windows x64.
- Téléchargement HTTPS du ZIP Windows x64 BepInEx 5.4.23.5 depuis la release officielle et vérification de son empreinte. Le paquet contient HarmonyX et Unity Doorstop 4.5.0. [Release officielle](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5)
- La racine réelle du jeu présentait trois fichiers Doorstop et aucun dossier BepInEx fonctionnel. Une copie isolée des fichiers d’identification et de ces trois fichiers a permis d’installer puis de retirer BepInEx. Les empreintes des trois fichiers Doorstop réutilisés et des fichiers originaux de l’installation sont restées identiques après le test.
- La fenêtre Windows a été ouverte et inspectée. Elle présentait l’interface française, montrait le build Steam détecté et ouvrait la fiche d’Adventure Guide avec le crédit WoW_Much.

## Opérations sur les paquets

Les tests d’intégration combinent le vrai ZIP BepInEx et des paquets locaux réservés aux tests. Ils couvrent l’installation vierge, le chargeur externe complet ou partiel, HarmonyX, la détection des DLL externes, le blocage des doublons, la désactivation et la réactivation, les mises à jour individuelles et globales, le retrait des fichiers obsolètes, la préservation des configurations et la restauration hors connexion.

Les mêmes tests vérifient les dépendances manquantes et incompatibles, les téléchargements tronqués ou de contenu inattendu, le retour au catalogue embarqué hors connexion, le rejet des chemins ZIP sortants, la restauration après une écriture et la reprise à partir d’un journal interrompu. Ils couvrent aussi le blocage des opérations lorsqu’un processus Erenshor de test tourne, ainsi que la désinstallation individuelle et globale avec maintien des fichiers et composants externes.

## Mise à jour du gestionnaire

Le test de mise à jour a utilisé deux versions distinctes de l’exécutable sur des copies en dossier isolé. Le remplacement de la version 0.1.0 par une compilation 0.1.1, le redémarrage et la notification de démarrage ont réussi. Un exécutable de test qui se termine avant de signaler son démarrage a déclenché la restauration et le redémarrage de l’original. Un fichier invalide a été rejeté avant remplacement.

## Site et distribution

- La page générée a été vérifiée dans le navigateur à la largeur par défaut et à 390 px. Le CSS, le catalogue généré, l’icône et les quatre illustrations ont été servis en HTTP local. Les illustrations proviennent des collections Open Access du Cleveland Museum of Art et du Metropolitan Museum of Art. Les crédits individuels figurent dans le pied de page.
- Génération et inspection d’un ZIP ENT et d’un ZIP Thunderstore à partir d’un paquet de test. Les deux empreintes SHA-256 sont produites séparément.
- Les quatre workflows ont passé `actionlint`. Les scripts PowerShell ont passé la vérification de syntaxe. Le catalogue et le téléchargement de son archive BepInEx ont été vérifiés localement. Les téléchargements du gestionnaire et du chargeur sont des requêtes HTTPS sans compte auprès de GitHub.

La version 0.1.0 a été compilée et testée sur GitHub Actions. L’EXE et le catalogue publics ont été téléchargés et validés, et le SHA-256 de l’EXE correspondait également au fichier joint à la release. [CI Windows](https://github.com/Nitarii/Erenshor-Nitaris-Touch/actions/runs/47339511333) · [Workflow de publication](https://github.com/Nitarii/Erenshor-Nitaris-Touch/actions/runs/47339766620)

## Points restant à vérifier

- Une partie complète avec rendu graphique lancée depuis Steam, sans ENT ouvert, et le comportement des mods en jeu restent à tester. Adventure Guide n’a pas été chargé lors de l’essai du 5 décembre. Le canal du chargeur reste expérimental.
- No Post-Cast Delay n’est pas publié (voir [mods](mods/README.md)).
- La mise à jour complète d’une ancienne version d’ENT depuis la release publique reste à essayer sur un poste joueur. Le téléchargement de l’EXE depuis le catalogue public et sa vérification SHA-256 ont réussi.
- La création du raccourci et l’autosuppression d’ENT.exe n’ont pas fait l’objet d’un essai interactif sur ce poste.

