# Erenshor – Nitari’s Touch

**ENT Mod Manager 0.1.22** · Nitari · Windows x64, français et anglais. ENT et le site sont en français sur un système en français, en anglais sinon (modifiable dans Paramètres et par le bouton FR/EN du site).

ENT gère les paquets de mods d’Erenshor dans le dossier du jeu. Le fichier `ENT.exe.sha256` permet de vérifier l’intégrité de l’exécutable autonome. [Télécharger ENT.exe](https://github.com/Nitarii/Erenshor-Nitaris-Touch/releases/latest/download/ENT.exe) · [Publications GitHub](https://github.com/Nitarii/Erenshor-Nitaris-Touch/releases) · [Site ENT](https://nitarii.github.io/Erenshor-Nitaris-Touch/)

## Installer des mods

1. Ouvrir `ENT.exe`. Vérifier le dossier détecté ou utiliser **Parcourir** pour indiquer le dossier contenant `Erenshor.exe`.
2. Fermer Erenshor.
3. Cliquer sur **Télécharger** en face du mod pour le télécharger et l’installer. ENT installe BepInEx si nécessaire. Le bouton devient **Désinstaller**, et le bouton **Activer** ou **Désactiver** permet de changer son état.
4. Lancer Erenshor depuis Steam ou depuis le bouton d’ENT. ENT peut être fermé quand le jeu tourne.

## Mettre à jour les mods

Quand un mod installé a une nouvelle version compatible, sa ligne affiche `1.0.0 → 1.0.1` et un bouton doré **Mettre à jour** pour ce mod seul. **Tout mettre à jour (N)**, en bas de la fenêtre, installe en une fois les N mises à jour disponibles, BepInEx compris s’il est géré par ENT. Ce bouton est grisé quand tout est à jour. L’état activé ou désactivé de chaque mod est conservé, et **Restaurer** dans **Détails** revient à la version précédente.

**Réglages des mods.** Dans **Détails**, la section **Réglages** affiche les réglages BepInEx du mod : une case à cocher par option activable (par exemple chaque correctif du Community Patch), une liste pour les valeurs imposées, un champ sinon, avec la description et la valeur par défaut. **Enregistrer les réglages** ne réécrit que les valeurs modifiées dans `BepInEx/config`, et refuse une valeur hors limites. Les changements s’appliquent au prochain lancement du jeu. Un mod crée son fichier de réglages au premier lancement du jeu avec lui.

## Mettre à jour ENT

Quand une nouvelle version est publiée, un bandeau l’annonce à l’ouverture d’ENT avec ses notes. **Mettre à jour maintenant** télécharge le nouvel `ENT.exe`, vérifie son SHA-256, le met à la place de l’ancien et redémarre ENT. Les mods installés ne sont pas touchés. Si la nouvelle version ne démarre pas, l’ancienne est remise en place.

Dans **Paramètres**, l’option **Installer automatiquement les nouvelles versions au démarrage** applique les mises à jour sans rien demander, et **Rechercher une mise à jour** relance la vérification. Un `ENT.exe` téléchargé à la main peut aussi être appliqué avec `ENT.exe --apply-update <fichier> <sha256>`.

Les versions 0.1.0 à 0.1.5 passent à la 0.1.6 avec leur bouton de mise à jour habituel. La 0.1.6 supprime ensuite ce que l’ancien mécanisme laissait derrière lui.

Les versions du [catalogue](mods/README.md) et leur compatibilité sont actualisées indépendamment du lanceur. Les archives sont enregistrées dans le dossier `ENT` à la racine du jeu : seulement la version installée et la précédente. La désinstallation d’un mod supprime ses archives. BepInEx charge les DLL actives depuis `BepInEx/plugins/ENT`.

**Better Map** remplace l’agrandissement de la minicarte par une carte interactive : votre zone en direct, les autres zones, la carte du monde cliquable, la recherche et le nombre de joueurs par zone. La minicarte affiche aussi marchands, banque, quêtes, sorties et groupe. Les images de zones fournies sont celles du jeu et appartiennent aux auteurs d’Erenshor.

**ENT – Quest Helper** remplace Quest Item Advisor et Adventure Guide de WoW_Much, retirés du catalogue en 0.1.15. Il apporte le guide des quêtes, les sources des objets dans leur infobulle, une flèche de navigation, des marqueurs avec les temps de réapparition, et le traceur. Appuyez sur **L** en jeu pour ouvrir le guide.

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
- **Publish ENT and catalog** vérifie le SHA-256 et publie les ZIP de `distribution/packages` et le paquet original d’Adventure Guide. Il se lance seul quand un push sur `main` modifie le catalogue ou les paquets. Un tag `ent-vX.Y.Z` ou l’option manuelle `manager` publie également l’EXE. Le catalogue est l’asset `catalog.json` de la release `catalog`.
- **Package an ENT mod** génère un ZIP ENT et son SHA-256, peut publier une release de mod indépendante et peut produire séparément un ZIP Thunderstore. Voir [mods](mods/README.md).
- **Deploy ENT website** génère et déploie le site statique. Sélectionner **GitHub Actions** comme source dans **Settings → Pages** une fois le dépôt accessible.

Le catalogue et le téléchargement sont mis à jour indépendamment du code du gestionnaire. L’application continue à proposer le catalogue embarqué ou le dernier catalogue validé mis en cache si GitHub est indisponible. Les mods sont toujours téléchargés depuis leur release GitHub : il faut une connexion pour en installer un, mais les mods installés fonctionnent hors ligne et **Restaurer** utilise l’archive gardée dans le dossier `ENT` du jeu.

## Ajouter un mod ou une nouvelle version

ENT lit la liste des mods dans le catalogue en ligne : ajouter un mod ou une version ne demande **ni recompilation ni nouvelle version d’ENT**. Les joueurs le voient au prochain démarrage d’ENT ou après **↻ Actualiser**.

```powershell
# Nouveau mod (dossier compilé à installer dans BepInEx/plugins/ENT/<id>)
./scripts/add-mod.ps1 -Id loot-filter -Version 1.0.0 -Payload mods/loot-filter/payload `
    -Name 'ENT – Loot Filter' -DescriptionFr 'Filtre le butin.' -DescriptionEn 'Filters loot.' `
    -NotesFr 'Première version.' -NotesEn 'First release.' -Builds 27151748 -Logo .\loot-filter.png

# Nouvelle version d’un mod existant (nom, description, builds et canal repris du catalogue)
./scripts/add-mod.ps1 -Id spell-queue -Version 1.0.3 -Payload mods/spell-queue/payload -NotesFr 'Correctifs.' -NotesEn 'Fixes.'

git add distribution site/assets/logos
git commit -m "Publish loot-filter 1.0.0"
git push
```

Le script crée le ZIP dans `distribution/packages`, calcule son SHA-256, détecte les assemblies .NET, écrit l’entrée du catalogue et la valide comme ENT. `-Zip` remplace `-Payload` pour un ZIP déjà prêt. Options : `-Channel experimental`, `-Configs nitari.ent.<mod>.cfg`, `-Author`, `-Homepage`, `-Assemblies`.

Le push sur `main` lance **Publish ENT and catalog**, qui crée la release `mod-<id>-v<version>` et publie le catalogue. Les tests installent automatiquement chaque mod du catalogue dont l’archive est dans `distribution/packages`, sans liste à tenir à jour.

**Logo.** Un PNG 256 × 256 dans `site/assets/logos/<id>.png` (option `-Logo`) sert au site et à ENT, qui le télécharge depuis le site. Un SVG du même nom est préféré sur le site. Sans logo, ENT affiche un symbole. Les logos présents à la compilation d’ENT sont aussi intégrés à l’exécutable pour l’affichage hors ligne.

**Règles du catalogue.** Le format `plugin-zip` installe le contenu sous `BepInEx/plugins/ENT/<id>`. Les dépendances se déclarent par plage `min` incluse / `before` exclue, les incompatibilités par identifiant de composant ou nom d’assembly externe. Seuls les fichiers de réglages `nitari.ent.*.cfg` peuvent être déclarés. Après une mise à jour Steam, ENT signale les versions dont la compatibilité reste à vérifier. ENT ignore les champs du catalogue qu’il ne connaît pas, ce qui permet d’en ajouter plus tard sans bloquer les versions installées.

## Après une mise à jour d’Erenshor

Une seule commande vérifie, régénère, teste et publie toute la suite pour le nouveau build Steam (fermer Erenshor avant) :

```powershell
./scripts/update-for-game.ps1            # tout sauf la publication, puis un résumé
./scripts/update-for-game.ps1 -Publish   # pareil, puis publication si tout a réussi
```

Le script :

1. lit le build Steam installé et s’arrête si toutes les dernières versions le valident déjà ;
2. compare le code du jeu avec le dernier build enregistré dans `.local/game-builds` (`scripts/game-diff.ps1`). Si un mod utilise un élément que le jeu a supprimé, il le signale et la publication est bloquée ;
3. régénère les données du monde de **Quest Helper** (nouvelle version à chaque build) et les cartes de **Better Map** (nouvelle version seulement si elles changent) ;
4. lance le test en jeu de chaque mod avec tous les autres installés (`scripts/test-suite.ps1`), puis celui de **Better UI** avec les réglages du joueur en 4K ;
5. avec `-Publish`, publie les nouvelles versions (`add-mod.ps1`), ajoute le build aux autres mods (`add-build.ps1`), complète `VALIDATION.md`, puis commit et push. ENT n’a pas besoin de nouvelle version : les joueurs voient les mises à jour après **↻ Actualiser**.

Chaque lancement du jeu se fait dans une copie isolée (`scripts/new-test-game.ps1`) : sauvegardes et PlayerPrefs à part, identifiant Steam 480, jamais le personnage ni les succès du joueur. Le résumé est écrit dans `.local/update-<build>.txt`. Après une correction, relancer avec `-SkipBake` évite de régénérer les données. `-Interactive` ajoute le test de la caméra de Community Patch, où il faut cliquer une fois dans la fenêtre du jeu.

## Mettre à jour BepInEx

ENT installe BepInEx depuis la release officielle (`github.com/BepInEx/BepInEx`) indiquée dans le catalogue. Le dossier du jeu affiche `BepInEx 5.4.23.5 (ENT) → 5.4.23.6` quand une version plus récente est validée pour ce build Steam : **Tout mettre à jour** l’installe en gardant les mods, leurs réglages et `BepInEx.cfg`. Un BepInEx installé sans ENT n’est pas remplacé ; ENT indique seulement la version conseillée. Le menu **Mods** en jeu le signale aussi.

**Vérification automatique.** Le workflow **Watch BepInEx releases** compare chaque lundi la dernière version stable de BepInEx 5 au catalogue. S’il en trouve une plus récente, il ouvre une issue avec les étapes. Pour vérifier à la main :

```powershell
./scripts/update-bepinex.ps1 -Check          # compare GitHub et le catalogue
./scripts/update-bepinex.ps1                 # adopte la dernière version (ou -Version 5.4.23.6)
.sdk/dotnet.exe run --project tests/Tests/Tests.csproj -c Release -- verify-loader-upgrade <ancien zip> <nouveau zip>
mods/mod-menu/tests/run-smoke.ps1 -BepInExZip <nouveau zip>   # en jeu, sur une copie isolée
git add distribution; git commit -m "BepInEx 5.4.23.6"; git push
```

Le script télécharge le ZIP officiel et calcule son SHA-256. Il vérifie que la version convient à ENT :
- le paquet ne contient que les fichiers Doorstop et `BepInEx/core`, seuls acceptés par ENT ;
- `BepInEx.dll` porte le bon numéro de version ;
- Doorstop démarre `BepInEx.Preloader.dll` ;
- les réglages dont dépendent les mods ENT existent toujours : `[Preloader.Entrypoint]` et `[Chainloader] HideManagerGameObject`.

S’il manque quelque chose, il s’arrête et explique ce qu’il faut adapter dans ENT. Sinon il ajoute la version au catalogue pour les mêmes builds, en gardant les anciennes, puis le valide. ENT ne demande pas de recompilation : le push publie le catalogue.

**Après une mise à jour d’Erenshor**, ENT et le menu **Mods** en jeu préviennent que les mods installés ne sont pas validés pour le nouveau build. ENT affiche aussi les versions plus récentes en attente, par exemple `1.0.2 → 1.0.4`.

Une fois les mods testés sur une copie isolée du jeu mis à jour (`mods/better-ui/tests/run-smoke.ps1 -Suite`, `mods/mod-menu/tests/run-smoke.ps1`), `./scripts/add-build.ps1 -Build <build>` ajoute ce build à la dernière version de chaque mod et de BepInEx, sans nouvelle version. `-Except <id>` laisse de côté un mod qui doit d’abord être corrigé ; il est alors republié avec `add-mod.ps1 -Builds <build>`. Le push sur `main` publie le catalogue, et **Tout mettre à jour** installe les versions validées.

## Protection des fichiers et diagnostic

Le registre d’ENT et son journal transactionnel se trouvent sous `<jeu>/.ent`. Les mods désactivés sont rangés hors du dossier parcouru par BepInEx. Dans `%LOCALAPPDATA%/Nitari/ENT`, ENT ne garde que `settings.json`, le dernier `catalog.json` validé, un journal `ent.log` limité à 512 Ko et l’archive BepInEx utilisée. Les téléchargements temporaires sont supprimés après chaque opération. **Restaurer** réinstalle la version précédente depuis l’archive gardée dans le dossier `ENT` du jeu, ou la retélécharge si besoin. Le verrou `.ent/operation.lock` n’existe que pendant une opération, et les dossiers vides laissés par une désactivation ou une désinstallation sont supprimés.

ENT vérifie les empreintes des fichiers qu’il possède avant de les remplacer ou les supprimer. Il réutilise un chargeur externe 5.x qui présente une configuration Doorstop compatible et les assemblies attendus. Pour les fichiers externes isolés, il réutilise uniquement ceux strictement identiques aux fichiers du ZIP. Il conserve le chargeur et les bibliothèques nécessaires quand un mod externe est détecté. La suppression des configurations est limitée aux noms de fichiers `nitari.ent.*.cfg` déclarés et attribués à ENT.

Pour retirer toute la suite, utiliser **Retirer la suite ENT** dans **Paramètres**, puis **Supprimer ENT.exe** pour retirer aussi le gestionnaire, ses réglages, son cache et le raccourci bureau qui le cible. Pendant une mise à jour, seuls `ENT.exe.download` puis `ENT.exe.old` existent à côté d’ENT.exe. Ils disparaissent dès que la nouvelle version a démarré. Windows doit permettre l’écriture dans le dossier où se trouve ENT.exe.

Voir [VALIDATION.md](VALIDATION.md) pour les vérifications réellement effectuées. Les notices des composants distribués figurent dans [THIRD-PARTY-NOTICES.txt](distribution/THIRD-PARTY-NOTICES.txt).

