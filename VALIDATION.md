# Validation d’ENT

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

