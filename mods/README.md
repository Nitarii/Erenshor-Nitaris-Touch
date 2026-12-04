# Mods ENT

Chaque mod officiel dispose de son propre projet ou de son propre dépôt. Le gestionnaire consomme uniquement les ZIP publiés et leurs métadonnées.

Pour utiliser l’action **Package an ENT mod**, placez le résultat compilé dans `mods/<id>/payload` sur la branche sélectionnée. Le dossier contient les DLL et leurs ressources avec `LICENSE` ou l’avis de redistribution applicable. Les fichiers de la racine du ZIP seront placés directement sous `BepInEx/plugins/ENT/<id>`.

Pour produire également le ZIP Thunderstore, ajoutez `manifest.json`, `README.md`, `icon.png` (256 × 256) et éventuellement `CHANGELOG.md` dans `mods/<id>/thunderstore`. Les identifiants de dépendances Thunderstore sont fournis par l’auteur du paquet. Le ZIP Thunderstore reste un artefact séparé et sa publication est indépendante d’ENT.

No Post-Cast Delay et Quest Item Advisor sont annoncés. Aucun projet ni paquet de ces deux mods n’a été retrouvé dans les dossiers examinés. Adventure Guide reste attribué à WoW_Much. Le [dépôt source](https://github.com/glockyco/erenshor-data-mining) déclare une licence MIT. Son intégration attend un ZIP BepInEx vérifié, redistribuable avec ses notices et accessible indépendamment de Thunderstore.

