# Mods ENT

Chaque mod officiel dispose de son propre projet ou de son propre dépôt. Le gestionnaire installe uniquement les ZIP référencés par le catalogue, après vérification de leur SHA-256.

Pour utiliser l’action **Package an ENT mod**, placez le résultat compilé dans `mods/<id>/payload` sur la branche sélectionnée. Le dossier contient les DLL et leurs ressources avec `LICENSE` ou l’avis de redistribution applicable. Les fichiers de la racine du ZIP seront placés directement sous `BepInEx/plugins/ENT/<id>`.

Pour produire également le ZIP Thunderstore, ajoutez `manifest.json`, `README.md`, `icon.png` (256 × 256) et éventuellement `CHANGELOG.md` dans `mods/<id>/thunderstore`. Les identifiants de dépendances Thunderstore sont fournis par l’auteur du paquet. Le ZIP Thunderstore reste un artefact séparé et sa publication est indépendante d’ENT.

## Mods du catalogue

Les ZIP sont publiés comme releases GitHub `mod-<id>-v<version>` et référencés par `distribution/catalog.json`, avec leur SHA-256.

| Mod | Version | Canal | Builds Steam |
| --- | --- | --- | --- |
| Enhanced Chat | 1.1.0 | expérimental | 27121488, 27151748 |
| Buff & Debuff Tooltips | 1.0.1 | expérimental | 27121488, 27151748 |
| Spell Queue | 1.0.3 | expérimental | 27121488, 27151748, 27265121, 27322019 |
| Better Map | 1.1.1 | expérimental | 27151748 |
| Community Patch | 1.0.1 | expérimental | 27151748 |
| Better UI | 1.4.1 | expérimental | 27151748 |
| Quest Helper | 1.0.0 | expérimental | 27151748 |
| Floating Text | 1.0.0 | expérimental | 27322019 |

Depuis ENT 0.1.15, Quest Item Advisor et Adventure Guide (WoW_Much) ne sont plus au catalogue : ENT – Quest Helper les remplace. Leurs releases GitHub restent en ligne. S’ils sont installés, ENT continue de les afficher et peut les désinstaller.

No Post-Cast Delay n’est pas publié. Le délai identifié sur le build 27121488 correspond à la recharge globale du jeu, ce qui sort du périmètre prévu pour ce mod.

