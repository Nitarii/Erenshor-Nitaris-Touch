# Mods ENT

Chaque mod officiel dispose de son propre projet ou de son propre dépôt. Le gestionnaire installe uniquement les ZIP référencés par le catalogue, après vérification de leur SHA-256.

Pour utiliser l’action **Package an ENT mod**, placez le résultat compilé dans `mods/<id>/payload` sur la branche sélectionnée. Le dossier contient les DLL et leurs ressources avec `LICENSE` ou l’avis de redistribution applicable. Les fichiers de la racine du ZIP seront placés directement sous `BepInEx/plugins/ENT/<id>`.

Pour produire également le ZIP Thunderstore, ajoutez `manifest.json`, `README.md`, `icon.png` (256 × 256) et éventuellement `CHANGELOG.md` dans `mods/<id>/thunderstore`. Les identifiants de dépendances Thunderstore sont fournis par l’auteur du paquet. Le ZIP Thunderstore reste un artefact séparé et sa publication est indépendante d’ENT.

## Mods du catalogue

Les ZIP sont publiés comme releases GitHub `mod-<id>-v<version>` et référencés par `distribution/catalog.json`, avec leur SHA-256.

| Mod | Version | Canal | Builds Steam |
| --- | --- | --- | --- |
| Enhanced Chat | 1.1.0 | expérimental | 27121488, 27151748 |
| Quest Item Advisor | 0.1.4 | expérimental | 27121488, 27151748 |
| Buff & Debuff Tooltips | 1.0.1 | expérimental | 27121488, 27151748 |
| Spell Queue | 1.0.2 | expérimental | 27121488, 27151748 |
| Better Map | 1.1.1 | expérimental | 27151748 |
| Community Patch | 1.0.1 | expérimental | 27151748 |
| Better UI | 1.0.0 | expérimental | 27151748 |
| Adventure Guide (WoW_Much) | 2026.1201.0 | stable | 27151748 |

Adventure Guide reste attribué à WoW_Much. ENT redistribue le paquet BepInEx d’origine publié sur [Thunderstore](https://thunderstore.io/c/erenshor/p/WoW_Much/AdventureGuide/), accompagné de la licence MIT du [dépôt source](https://github.com/glockyco/erenshor-data-mining).

No Post-Cast Delay n’est pas publié. Le délai identifié sur le build 27121488 correspond à la recharge globale du jeu, ce qui sort du périmètre prévu pour ce mod.

