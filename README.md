# Erenshor – Nitari’s Touch

**ENT Mod Manager 0.1.4** · Nitari · Windows x64, français et anglais.

ENT gère les paquets de mods d’Erenshor dans le dossier du jeu. Le fichier `ENT.exe.sha256` permet de vérifier l’intégrité de l’exécutable autonome. [Télécharger ENT.exe](https://github.com/Nitarii/Erenshor-Nitaris-Touch/releases/latest/download/ENT.exe) · [Publications GitHub](https://github.com/Nitarii/Erenshor-Nitaris-Touch/releases) · [Site ENT](https://nitarii.github.io/Erenshor-Nitaris-Touch/)

## Installer des mods

1. Ouvrir `ENT.exe`. Vérifier le dossier détecté ou utiliser **Parcourir** pour indiquer le dossier contenant `Erenshor.exe`.
2. Fermer Erenshor.
3. Cliquer sur **Télécharger** en face du mod pour le télécharger et l’installer. ENT installe BepInEx si nécessaire. Le bouton devient **Désinstaller**, et le bouton **Activer** ou **Désactiver** permet de changer son état.
4. Lancer Erenshor depuis Steam ou depuis le bouton d’ENT. ENT peut être fermé quand le jeu tourne.

Le catalogue propose **Enhanced Chat 1.0.0**, **Quest Item Advisor 0.1.1**, **Buff & Debuff Tooltips 1.0.0** et **Spell Queue 1.0.1** pour les builds Steam 27121488 et 27151748. Les archives sont enregistrées dans le dossier `ENT` à la racine du jeu et conservées après désinstallation. BepInEx charge les DLL actives depuis `BepInEx/plugins/ENT`.

**Adventure Guide 2026.1201.0**, créé par **WoW_Much**, ajoute un guide de quêtes, des sources d’objets et la navigation en jeu. ENT installe le paquet BepInEx d’origine pour le build Steam 27151748. Appuyez sur **L** en jeu pour ouvrir le guide. [Site officiel](https://erenshor.compendiums.org/adventure-guide) · [Paquet Thunderstore](https://thunderstore.io/c/erenshor/p/WoW_Much/AdventureGuide/) · [Code source et licence MIT](https://github.com/glockyco/erenshor-data-mining)

## Compiler et tester

PowerShell 7, SDK .NET 10 sur Windows x64, et Node.js pour la génération du site.

```powershell
./scripts/build.ps1 -DownloadFixture
node scripts/prepare-site.mjs
```

Le script de compilation récupère le ZIP officiel de BepInEx par HTTPS, vérifie son SHA-256, exécute les tests d’intégration et produit `artifacts/ENT.exe`, son empreinte et les notices de licence. On peut réutiliser un ZIP déjà téléchargé avec `-BepInExZip`. Le site généré est consultable dans `artifacts/site/index.html`.

## Distribution GitHub

La source de publication prévue est le dépôt `Nitarii/Erenshor-Nitaris-Touch`, branche `main`.

- **Build and verify ENT** compile et vérifie chaque modification sur Windows.
- **Publish ENT and catalog** vérifie le SHA-256 et publie les ZIP embarqués et le paquet original d’Adventure Guide. Un tag `ent-vX.Y.Z` ou l’option manuelle `manager` publie également l’EXE. L’option `catalog` actualise le catalogue et les paquets sans republier l’EXE. Le catalogue est l’asset `catalog.json` de la release `catalog`.
- **Package an ENT mod** génère un ZIP ENT et son SHA-256, peut publier une release de mod indépendante et peut produire séparément un ZIP Thunderstore. Voir [mods](mods/README.md).
- **Deploy ENT website** génère et déploie le site statique. Sélectionner **GitHub Actions** comme source dans **Settings → Pages** une fois le dépôt accessible.

Le catalogue et le téléchargement sont mis à jour indépendamment du code du gestionnaire. L’application continue à proposer le catalogue embarqué ou le dernier catalogue validé mis en cache si GitHub est indisponible.

## Ajouter une version au catalogue

Dans `distribution/catalog.json`, renseigner l’identité et les descriptions bilingues du composant. Ajouter une entrée dans `releases` avec la version, l’URL d’un asset GitHub Release, son SHA-256, la liste des builds Steam vérifiés, le canal et le changelog bilingue. Le format `plugin-zip` installe le contenu sous `BepInEx/plugins/ENT/<id>`. Le catalogue déclare les noms d’assemblies effectivement livrés, les dépendances par plage `min` incluse / `before` exclue et les incompatibilités par identifiant de composant ou nom d’assembly externe. Les joueurs voient les mods qui disposent d’une archive ou qui sont déjà installés.

Pour une nouvelle version, la publication du catalogue vérifie chaque archive annoncée avant d’actualiser le flux distant. Un jeu dont le build est inconnu ne reçoit que les versions explicitement marquées compatibles avec tous les builds dans le manifeste. Réserver `"builds": ["*"]` aux paquets pour lesquels ce choix est justifié.

## Protection des fichiers et diagnostic

Le registre d’ENT et son journal transactionnel se trouvent sous `<jeu>/.ent`. Les mods désactivés sont rangés hors du dossier parcouru par BepInEx. Les archives vérifiées, les réglages et les journaux sont locaux dans `%LOCALAPPDATA%/Nitari/ENT`. Le gestionnaire garde la version précédente de chaque paquet et peut la réinstaller depuis le cache. Une restauration peut également retélécharger le ZIP si sa release existe encore.

ENT vérifie les empreintes des fichiers qu’il possède avant de les remplacer ou les supprimer. Il réutilise un chargeur externe 5.x qui présente une configuration Doorstop compatible et les assemblies attendus. Pour les fichiers externes isolés, il réutilise uniquement ceux strictement identiques aux fichiers du ZIP. Il conserve le chargeur et les bibliothèques nécessaires quand un mod externe est détecté. La suppression des configurations est limitée aux noms de fichiers `nitari.ent.*.cfg` déclarés et attribués à ENT.

Pour retirer toute la suite, utiliser **Retirer la suite ENT** dans **Paramètres**, puis **Supprimer ENT.exe** pour retirer aussi le gestionnaire, ses réglages, son cache et le raccourci bureau qui le cible. Les mises à jour du gestionnaire utilisent un processus temporaire et un remplacement avec sauvegarde. Windows doit permettre l’écriture dans le dossier où se trouve ENT.exe.

Voir [VALIDATION.md](VALIDATION.md) pour les vérifications réellement effectuées. Les notices des composants distribués figurent dans [THIRD-PARTY-NOTICES.txt](distribution/THIRD-PARTY-NOTICES.txt).

