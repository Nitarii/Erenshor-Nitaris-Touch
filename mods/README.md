# Mods ENT

Chaque mod officiel dispose de son propre projet ou de son propre dépôt. Le gestionnaire installe uniquement les ZIP référencés par le catalogue, après vérification de leur SHA-256.

Pour utiliser l’action **Package an ENT mod**, placez le résultat compilé dans `mods/<id>/payload` sur la branche sélectionnée. Le dossier contient les DLL et leurs ressources avec `LICENSE` ou l’avis de redistribution applicable. Les fichiers de la racine du ZIP seront placés directement sous `BepInEx/plugins/ENT/<id>`.

Pour produire également le ZIP Thunderstore, ajoutez `manifest.json`, `README.md`, `icon.png` (256 × 256) et éventuellement `CHANGELOG.md` dans `mods/<id>/thunderstore`. Les identifiants de dépendances Thunderstore sont fournis par l’auteur du paquet. Le ZIP Thunderstore reste un artefact séparé et sa publication est indépendante d’ENT.

## Mods du catalogue

Les ZIP sont publiés comme releases GitHub `mod-<id>-v<version>` et référencés par `distribution/catalog.json`, avec leur SHA-256.

Les mods sont distribués sur le canal expérimental. Le [catalogue](../distribution/catalog.json) indique, pour chaque version, les builds Steam validés.

| Mod | Fonction |
| --- | --- |
| Enhanced Chat | Saisie, autocomplétion et invitations depuis le chat. |
| Buff & Debuff Tooltips | Détails des effets, de leur source et de leur durée. |
| Spell Queue | Mise en file d’un sort saisi à la fin de l’incantation précédente. |
| Better Map | Carte de zone interactive, carte du monde et repères sur la minicarte. |
| Community Patch | Correctifs du jeu, dont la caméra libre et le ciblage avec Tab. |
| Better UI | Interface de combat, barres de nom, compteurs et positionnement des fenêtres. |
| Better Inventory | Sacs, banque, enchères et inspection des SimPlayers. |
| Quest Helper | Journal, traceur, navigation et sources des objets de quête. |
| Floating Text | Bulles de discussion au-dessus des personnages. |

ENT installe automatiquement **Mod Menu**, qui affiche les mods, leurs réglages principaux et les avertissements de compatibilité dans le jeu. Le chargeur **BepInEx** est géré avec les mods quand ENT l’a installé.

Depuis ENT 0.1.15, Quest Item Advisor et Adventure Guide (WoW_Much) ne sont plus au catalogue : ENT – Quest Helper les remplace. Leurs releases GitHub restent en ligne. S’ils sont installés, ENT continue de les afficher et peut les désinstaller.

No Post-Cast Delay n’est pas publié. Le délai identifié sur le build 27121488 correspond à la recharge globale du jeu, ce qui sort du périmètre prévu pour ce mod.

