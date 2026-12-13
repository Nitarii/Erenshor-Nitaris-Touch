"use strict";

// The page is written in English and shown in French when the browser prefers French. The FR/EN button
// overrides that choice and is remembered on this device.
const strings = {
  en: {
    nav: "Main navigation", navMods: "Mods", navInstall: "Setup", navHistory: "Changelog",
    intro: "Pick your Erenshor mods. ENT takes care of BepInEx and dependencies, then you launch the game from Steam.",
    download: "Download ENT.exe", modsTitle: "The mods", setupEyebrow: "Setup", setupTitle: "From EXE to Steam",
    setupText: "A single executable. No ENT account. Installed mods keep working offline.",
    step1Title: "Open ENT.exe",
    step1: "ENT looks for Erenshor in your Steam libraries. You can also point it to the game folder.",
    step2Title: "Pick the mods you want",
    step2: "Close the game and click Download next to a mod. ENT installs it with BepInEx. The buttons next to the mod then let you update, disable or uninstall it, and “Update all” installs every available update at once.",
    step3Title: "Launch Erenshor",
    step3: "Use Steam or the button in ENT. You can close the manager before playing. ENT updates itself in one click when a new version is out.",
    historyTitle: "Changelog", historyEmpty: "The first GitHub release is being prepared.", releases: "All GitHub releases",
    issueTitle: "Report a problem",
    issueText: "Include the Steam build, the ENT version and the steps to reproduce the problem. Logs are available from Settings.",
    issueLink: "Open a GitHub issue", footer: "Independent community project.", credits: "Image credits",
    creditsText: "Public domain, Open Access collection.",
    available: "Available", homepage: "Official mod website", source: "Original package · Thunderstore",
    version: "Version", shots: "screenshots", open: "See it in action", close: "Close", previous: "Previous screenshot", next: "Next screenshot", switchTo: "FR", switchLabel: "Afficher le site en français", switchLang: "fr"
  },
  fr: {
    nav: "Navigation principale", navMods: "Mods", navInstall: "Installation", navHistory: "Historique",
    intro: "Choisissez vos mods pour Erenshor. ENT s’occupe de BepInEx et des dépendances, puis vous lancez votre jeu depuis Steam.",
    download: "Télécharger ENT.exe", modsTitle: "Les mods", setupEyebrow: "Configuration", setupTitle: "De l’EXE à Steam",
    setupText: "Un seul exécutable. Aucun compte auprès d’ENT. Les mods déjà installés restent utilisables hors connexion.",
    step1Title: "Ouvrez ENT.exe",
    step1: "ENT recherche Erenshor dans vos bibliothèques Steam. Vous pouvez aussi indiquer son dossier.",
    step2Title: "Sélectionnez les mods disponibles",
    step2: "Fermez le jeu et cliquez sur Télécharger à côté d’un mod. ENT l’installe avec BepInEx. Les boutons à côté du mod permettent ensuite de le mettre à jour, le désactiver ou le désinstaller, et « Tout mettre à jour » installe toutes les mises à jour disponibles d’un coup.",
    step3Title: "Lancez Erenshor",
    step3: "Utilisez Steam ou le bouton dans ENT. Vous pouvez fermer le gestionnaire avant de jouer. ENT se met à jour en un clic quand une nouvelle version sort.",
    historyTitle: "Historique", historyEmpty: "La première publication GitHub est en préparation.", releases: "Toutes les publications GitHub",
    issueTitle: "Signaler un problème",
    issueText: "Indiquez le build Steam, la version d’ENT et les étapes pour reproduire le problème. Les journaux sont accessibles dans Paramètres.",
    issueLink: "Ouvrir un ticket GitHub", footer: "Projet communautaire indépendant.", credits: "Crédits des illustrations",
    creditsText: "Domaine public, collection Open Access.",
    available: "Disponible", homepage: "Site officiel du mod", source: "Paquet d’origine · Thunderstore",
    version: "Version", shots: "captures", open: "Voir en images", close: "Fermer", previous: "Capture précédente", next: "Capture suivante", switchTo: "EN", switchLabel: "Show the website in English", switchLang: "en"
  }
};

// Screenshots follow a naming rule: assets/shots/<id>-<n>.webp (1600 × 900), one per caption below.
// A mod without an entry here keeps a plain card.
const shots = {
  "enhanced-chat": [
    { en: ["Right-click a name", "Whisper, copy, ignore or invite to your group, straight from the chat."], fr: ["Clic droit sur un pseudo", "Chuchotez, copiez, ignorez ou invitez dans le groupe, directement depuis le chat."] },
    { en: ["Commands that complete themselves", "Type a slash and pick from the suggestions with Tab or a click."], fr: ["Des commandes qui se complètent", "Tapez un slash et choisissez parmi les suggestions avec Tab ou d’un clic."] },
    { en: ["A chat set up your way", "Lock, resize, fade the tabs: every option is one click away."], fr: ["Un chat à votre goût", "Verrouillage, taille, onglets estompés : chaque option est à un clic."] }
  ],
  "quest-helper": [
    { en: ["Quest tracker", "Your objectives stay on screen, with one-click navigation."], fr: ["Suivi des quêtes", "Vos objectifs restent à l’écran, avec la navigation en un clic."] },
    { en: ["The full walkthrough", "Steps, who drops what and where, rewards and quest chains."], fr: ["La marche à suivre complète", "Étapes, qui donne quoi et où, récompenses et suites de quêtes."] },
    { en: ["! and ? markers", "Spot at a glance who has a quest for you and who is waiting for one."], fr: ["Marqueurs ! et ?", "Repérez d’un coup d’œil qui a une quête pour vous et qui en attend une."] }
  ],
  "buff-debuff-tooltips": [
    { en: ["Every bonus, in numbers", "Hover an effect to read exactly what it gives you."], fr: ["Chaque bonus, en chiffres", "Survolez un effet pour lire exactement ce qu’il vous apporte."] },
    { en: ["Live timer and source", "See the time left and who cast it."], fr: ["Temps restant et origine", "Voyez le temps restant et qui a lancé l’effet."] },
    { en: ["Debuffs too", "Know how much damage you take, and how often."], fr: ["Les malus aussi", "Sachez combien de dégâts vous subissez, et à quel rythme."] }
  ],
  "spell-queue": [
    { en: ["Press early, lose nothing", "A spell pressed just before the cast ends follows as soon as the game allows it."], fr: ["Appuyez en avance, sans rien perdre", "Un sort pressé juste avant la fin de l’incantation part dès que le jeu le permet."] },
    { en: ["Tune the timing", "400 ms by default, from 0 to 1000 ms to suit your rhythm."], fr: ["Réglez la marge", "400 ms par défaut, de 0 à 1000 ms selon votre rythme."] }
  ],
  "better-map": [
    { en: ["Every zone in detail", "Vendors, quests, exits and creatures, with filters in the legend."], fr: ["Chaque zone en détail", "Marchands, quêtes, sorties et créatures, avec des filtres dans la légende."] },
    { en: ["The whole world", "Click a region to open its map."], fr: ["Le monde entier", "Cliquez sur une région pour ouvrir sa carte."] },
    { en: ["Find anything", "Search a name, a vendor or a place across every zone."], fr: ["Trouvez tout", "Cherchez un nom, un marchand ou un lieu dans toutes les zones."] }
  ],
  "community-patch": [
    { en: ["A camera that behaves", "Look around freely: your character keeps facing the way it was."], fr: ["Une caméra bien élevée", "Regardez autour de vous : votre personnage garde son orientation."] },
    { en: ["One switch per fix", "Keep the fixes you want, turn off the others."], fr: ["Un interrupteur par correctif", "Gardez les correctifs voulus, désactivez les autres."] }
  ],
  "better-ui": [
    { en: ["A modern interface", "Group with heal timers, enemy nameplates, damage and healing meters, minimap and clock."], fr: ["Une interface moderne", "Groupe avec durée des soins, barres des ennemis, compteurs de dégâts et de soins, minicarte et horloge."] },
    { en: ["Every bar where you look", "Your frame, your target, the cast bar and the keys on the hotbar."], fr: ["Chaque barre sous vos yeux", "Votre cadre, votre cible, la barre d’incantation et les touches sur la barre de sorts."] },
    { en: ["Move everything", "In edit mode, drag and resize each part of the screen."], fr: ["Déplacez tout", "En mode édition, glissez et redimensionnez chaque élément de l’écran."] }
  ],
  "better-inventory": [
    { en: ["Character and bags", "Equipment columns, gear score and two extra bag rows."], fr: ["Personnage et sacs", "Équipement en colonnes, score d’équipement et deux rangées de sac en plus."] },
    { en: ["A redone auction house", "Search as you type and sort by clicking a column."], fr: ["Un hôtel des ventes refait", "Cherchez pendant la saisie et triez d’un clic sur une colonne."] },
    { en: ["Seven bank tabs at once", "See your whole stash without flipping pages."], fr: ["Sept onglets de banque à la fois", "Voyez vos réserves sans tourner les pages."] }
  ],
  "mod-menu": [
    { en: ["Right in the Escape menu", "A Mods button, next to the game’s own options."], fr: ["Directement dans le menu Échap", "Un bouton Mods, à côté des options du jeu."] },
    { en: ["Settings without leaving the game", "Turn mods and modules on or off; changes are saved at once."], fr: ["Réglez sans quitter le jeu", "Activez ou désactivez mods et modules ; les réglages sont enregistrés aussitôt."] }
  ],
  "floating-text": [
    { en: ["Conversations come alive", "Speech bubbles over players, in your chat colours."], fr: ["Les conversations prennent vie", "Des bulles au-dessus des joueurs, aux couleurs de votre chat."] },
    { en: ["Your messages too", "What you say shows above your own character."], fr: ["Vos messages aussi", "Ce que vous dites s’affiche au-dessus de votre personnage."] }
  ]
};
const shotUrl = (id, index) => `assets/shots/${id}-${index + 1}.webp`;

const catalog = globalThis.ENT_CATALOG;

function storedLanguage() {
  try {
    const saved = localStorage.getItem("ent-language");
    if (saved === "fr" || saved === "en") return saved;
  } catch { /* storage unavailable: use the browser language */ }
  const preferred = navigator.languages?.length ? navigator.languages[0] : navigator.language;
  return /^fr\b/i.test(preferred ?? "") ? "fr" : "en";
}

function render(language) {
  const t = strings[language];
  document.documentElement.lang = language;
  for (const element of document.querySelectorAll("[data-i18n]")) element.textContent = t[element.dataset.i18n];
  for (const element of document.querySelectorAll("[data-i18n-label]")) element.setAttribute("aria-label", t[element.dataset.i18nLabel]);
  const toggle = document.querySelector("#language");
  toggle.textContent = t.switchTo;
  toggle.lang = t.switchLang;
  toggle.setAttribute("aria-label", t.switchLabel);
  if (!catalog) return;

  const list = document.querySelector("#mod-list");
  list.replaceChildren();
  for (const component of catalog.components.filter(component => component.kind === "mod" && component.releases.length > 0)) {
    const card = document.createElement("article");
    card.className = "mod";
    {
      // Logos follow a naming rule: assets/logos/<id>.svg, else <id>.png, else no logo.
      const logo = document.createElement("img");
      logo.src = "assets/logos/" + component.id + ".svg";
      logo.alt = "";
      logo.width = logo.height = 112;
      logo.className = "logo";
      logo.loading = "lazy";
      logo.addEventListener("error", () => {
        if (logo.src.endsWith(".svg")) logo.src = "assets/logos/" + component.id + ".png";
        else logo.remove();
      });
      card.append(logo);
    }
    const body = document.createElement("div");
    body.className = "mod-body";
    const byline = document.createElement("p");
    byline.className = "byline";
    byline.textContent = component.author + " · " + t.available;
    const name = document.createElement("h3");
    name.textContent = component.name;
    const description = document.createElement("p");
    description.textContent = component.description[language] ?? component.description.en;
    body.append(byline, name, description);
    const sources = document.createElement("p");
    for (const [label, url] of [[t.homepage, component.homepage], [t.source, component.sourcePage]]) {
      if (!url || new URL(url).protocol !== "https:") continue;
      const link = document.createElement("a");
      link.href = url;
      link.textContent = label;
      if (sources.hasChildNodes()) sources.append(" · ");
      sources.append(link);
    }
    if (sources.hasChildNodes()) body.append(sources);
    if (shots[component.id]) {
      // The title is the real button; its ::after covers the card, so links inside stay clickable.
      const open = document.createElement("button");
      open.type = "button";
      open.className = "mod-open";
      open.setAttribute("aria-haspopup", "dialog");
      open.textContent = component.name;
      open.addEventListener("click", () => gallery.open(component, card));
      name.replaceChildren(open);
      const hint = document.createElement("p");
      hint.className = "mod-hint";
      hint.textContent = `${t.open} · ${shots[component.id].length} ${t.shots}`;
      body.append(hint);
      card.classList.add("has-shots");
      card.style.setProperty("--shot", `url("${shotUrl(component.id, 0)}")`);
    }
    card.append(body);
    list.append(card);
  }

  if (catalog.manager) {
    const manager = catalog.manager;
    const uri = new URL(manager.url);
    if (uri.protocol === "https:" && uri.hostname === "github.com" &&
        uri.pathname.startsWith("/Nitarii/Erenshor-Nitaris-Touch/releases/download/") &&
        uri.pathname.endsWith("/ENT.exe")) {
      document.querySelector("#version").textContent = t.version + " " + manager.version;
      const title = document.createElement("h3");
      title.textContent = "ENT " + manager.version;
      const note = document.createElement("p");
      note.textContent = manager.notes[language] ?? manager.notes.en;
      document.querySelector("#history").replaceChildren(title, note);
    }
  }
}

const gallery = (() => {
  const dialog = document.querySelector("#gallery");
  const $ = selector => dialog.querySelector(selector);
  const image = $(".g-image"), thumbs = $(".g-thumbs"), stage = $(".g-stage");
  const calm = matchMedia("(prefers-reduced-motion: reduce)");
  let mod = null, index = 0, origin = null;

  // Morphs the clicked card into the window where the browser supports it.
  function morph(from, to, change) {
    if (!document.startViewTransition || calm.matches) { change(); return; }
    if (from) from.style.viewTransitionName = "gallery";
    const transition = document.startViewTransition(() => {
      if (from) from.style.viewTransitionName = "";
      change();
      if (to) to.style.viewTransitionName = "gallery";
    });
    transition.finished.finally(() => { if (to) to.style.viewTransitionName = ""; });
  }

  function show(next, direction = 0) {
    const list = shots[mod.id], t = strings[current];
    index = (next + list.length) % list.length;
    const [title, text] = list[index][current];
    image.src = shotUrl(mod.id, index);
    image.alt = `${mod.name} – ${title}`;
    stage.style.setProperty("--shot", `url("${shotUrl(mod.id, index)}")`);
    $(".g-caption strong").textContent = title;
    $(".g-caption span").textContent = text;
    $(".g-count").textContent = `${index + 1} / ${list.length}`;
    [...thumbs.children].forEach((thumb, i) => thumb.setAttribute("aria-current", String(i === index)));
    $(".g-close").setAttribute("aria-label", t.close);
    $(".g-prev").setAttribute("aria-label", t.previous);
    $(".g-next").setAttribute("aria-label", t.next);
    if (direction && !calm.matches) {
      image.animate([{ opacity: 0, transform: `translateX(${direction * 48}px) scale(.985)` }, { opacity: 1, transform: "none" }],
        { duration: 340, easing: "cubic-bezier(.2,.8,.2,1)" });
    }
  }

  function open(component, card) {
    mod = component;
    origin = card;
    $("h2").textContent = component.name;
    $(".g-logo").src = `assets/logos/${component.id}.png`;
    thumbs.replaceChildren(...shots[component.id].map((shot, i) => {
      const thumb = document.createElement("button");
      thumb.type = "button";
      const picture = document.createElement("img");
      picture.src = shotUrl(component.id, i);
      picture.alt = "";
      thumb.append(picture);
      thumb.setAttribute("aria-label", shot[current][0]);
      thumb.addEventListener("click", () => { if (i !== index) show(i, i > index ? 1 : -1); });
      return thumb;
    }));
    show(0);
    morph(card, dialog, () => dialog.showModal());
  }

  const close = () => { if (dialog.open) morph(dialog, origin, () => dialog.close()); };
  $(".g-close").addEventListener("click", close);
  $(".g-prev").addEventListener("click", () => show(index - 1, -1));
  $(".g-next").addEventListener("click", () => show(index + 1, 1));
  dialog.addEventListener("cancel", event => { event.preventDefault(); close(); });
  dialog.addEventListener("click", event => { if (event.target === dialog) close(); });
  dialog.addEventListener("keydown", event => {
    if (event.key === "ArrowLeft") show(index - 1, -1);
    else if (event.key === "ArrowRight") show(index + 1, 1);
    else return;
    event.preventDefault();
  });
  let startX = null;
  stage.addEventListener("pointerdown", event => { startX = event.target.closest("button") ? null : event.clientX; });
  stage.addEventListener("pointerup", event => {
    if (startX === null) return;
    const moved = event.clientX - startX;
    startX = null;
    if (Math.abs(moved) > 45) show(index + (moved < 0 ? 1 : -1), moved < 0 ? 1 : -1);
  });
  return { open };
})();

let current = storedLanguage();
render(current);
document.querySelector("#language").addEventListener("click", () => {
  current = current === "en" ? "fr" : "en";
  try { localStorage.setItem("ent-language", current); } catch { /* private mode: the choice lasts for this page only */ }
  render(current);
});
