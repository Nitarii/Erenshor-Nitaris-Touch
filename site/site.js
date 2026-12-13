"use strict";

// The page is written in English and shown in French when the browser prefers French. The FR/EN button
// overrides that choice and is remembered on this device.
const strings = {
  en: {
    nav: "Main navigation", navMods: "Mods", navInstall: "Setup", navHistory: "Changelog",
    intro: "Pick your Erenshor mods. ENT takes care of BepInEx and dependencies, then you launch the game from Steam.",
    download: "Download ENT.exe", modsTitle: "The mods", setupTitle: "From EXE to Steam",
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
    issueLink: "Open a GitHub issue", footer: "Independent community project.",
    builtWith: "Built with", homepage: "Official mod website", source: "Original package · Thunderstore",
    version: "Version", enlarge: "Enlarge the screenshot", pause: "Pause the slideshow", play: "Play the slideshow", close: "Close", previous: "Previous screenshot", next: "Next screenshot", colon: ": ", switchTo: "FR", switchLabel: "Afficher le site en français", switchLang: "fr"
  },
  fr: {
    nav: "Navigation principale", navMods: "Mods", navInstall: "Installation", navHistory: "Historique",
    intro: "Choisissez vos mods pour Erenshor. ENT s’occupe de BepInEx et des dépendances, puis vous lancez votre jeu depuis Steam.",
    download: "Télécharger ENT.exe", modsTitle: "Les mods", setupTitle: "De l’EXE à Steam",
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
    issueLink: "Ouvrir un ticket GitHub", footer: "Projet communautaire indépendant.",
    builtWith: "Conçu avec", homepage: "Site officiel du mod", source: "Paquet d’origine · Thunderstore",
    version: "Version", enlarge: "Agrandir la capture", pause: "Mettre le défilement en pause", play: "Reprendre le défilement", close: "Fermer", previous: "Capture précédente", next: "Capture suivante", colon: " : ", switchTo: "EN", switchLabel: "Show the website in English", switchLang: "en"
  }
};

// Order of the hotbar and colour (OKLCH hue) of each mod. A mod missing here comes last, in the default colour.
const looks = {
  "better-ui": 250, "better-inventory": 50, "better-map": 190, "quest-helper": 18, "enhanced-chat": 278,
  "buff-debuff-tooltips": 340, "spell-queue": 155, "floating-text": 222, "community-patch": 305, "mod-menu": 125
};
// Shown instead of the catalog description when that one is too long for the page.
const summaries = {
  "better-inventory": {
    en: "A WoW-style character window, roomier bags, a bank showing several tabs at once and a redone auction house, with a search everywhere.",
    fr: "Fenêtre du personnage façon WoW, sacs agrandis, banque à plusieurs onglets à la fois et hôtel des ventes refait, avec une recherche partout."
  }
};

// Screenshots follow a naming rule: assets/shots/<id>-<n>.avif (16:9, 1920 wide at most), one per caption below.
//   ffmpeg -i shot.png -vf scale=1920:-2 -c:v libaom-av1 -still-picture 1 -crf 30 -cpu-used 3 -pix_fmt yuv420p <id>-<n>.avif
// A mod without an entry here shows its logo instead.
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
const shotUrl = (id, index) => `assets/shots/${id}-${index + 1}.avif`;

const catalog = globalThis.ENT_CATALOG;

function storedLanguage() {
  try {
    const saved = localStorage.getItem("ent-language");
    if (saved === "fr" || saved === "en") return saved;
  } catch { /* storage unavailable: use the browser language */ }
  const preferred = navigator.languages?.length ? navigator.languages[0] : navigator.language;
  return /^fr\b/i.test(preferred ?? "") ? "fr" : "en";
}

const $ = selector => document.querySelector(selector);
const calm = matchMedia("(prefers-reduced-motion: reduce)");
const ease = "cubic-bezier(.2,.8,.2,1)";
const rank = id => { const at = Object.keys(looks).indexOf(id); return at < 0 ? Infinity : at; };
const mods = (catalog?.components ?? []).filter(component => component.kind === "mod" && component.releases.length > 0)
  .sort((a, b) => rank(a.id) - rank(b.id) || 0);
const shortName = mod => mod.name.replace(/^ENT\s*[–-]\s*/, "").split(",")[0];
const newest = mod => mod.releases.map(release => release.version)
  .sort((a, b) => a.localeCompare(b, "en", { numeric: true })).at(-1);

let current = storedLanguage();
let mod = null, index = 0;

// Low-poly ground, like the game's landscapes. Changing the colour spreads facet by facet from a point,
// then the canvas stays still: nothing runs while nobody clicks.
const ground = (() => {
  const canvas = $("#facets"), context = canvas.getContext("2d");
  let facets = [], hue = 250, frame = 0;
  // Same landscape at every visit and size: the randomness comes from the cell, not from Math.random.
  const noise = (x, y) => { const n = Math.sin(x * 127.1 + y * 311.7) * 43758.5453; return n - Math.floor(n); };
  function fill(facet, color, lift) {
    context.fillStyle = context.strokeStyle = `oklch(${(facet.light + lift).toFixed(3)} .085 ${color})`;
    context.beginPath();
    for (const [x, y] of facet.points) context.lineTo(x, y);
    context.closePath();
    context.fill();
    context.stroke();
  }
  function build() {
    const ratio = Math.min(devicePixelRatio, 1.5);
    canvas.width = innerWidth * ratio;
    canvas.height = innerHeight * ratio;
    context.scale(ratio, ratio);
    context.lineWidth = 1;
    const size = Math.max(110, innerWidth / 13);
    const at = (x, y) => [(x + (noise(x, y) - .5) * .75 - .5) * size, (y + (noise(y + 40, x) - .5) * .75 - .5) * size];
    facets = [];
    for (let y = 0; y <= innerHeight / size + 1; y++) for (let x = 0; x <= innerWidth / size + 1; x++) {
      const [a, b, c, d] = [at(x, y), at(x + 1, y), at(x + 1, y + 1), at(x, y + 1)];
      for (const [i, points] of (noise(x, y + 9) > .5 ? [[a, b, c], [a, c, d]] : [[a, b, d], [b, c, d]]).entries()) {
        facets.push({ points, x: (points[0][0] + points[1][0] + points[2][0]) / 3, y: (points[0][1] + points[1][1] + points[2][1]) / 3,
          light: .31 + noise(x * 2 + i, y * 3) * .075 });
      }
    }
    cancelAnimationFrame(frame);
    for (const facet of facets) fill(facet, hue, 0);
  }
  function paint(next, from) {
    const before = hue;
    hue = next;
    cancelAnimationFrame(frame);
    if (calm.matches || !from) { for (const facet of facets) fill(facet, hue, 0); return; }
    const start = performance.now(), speed = Math.hypot(innerWidth, innerHeight) / 620;
    const step = now => {
      let running = false;
      for (const facet of facets) {
        const age = (now - start - Math.hypot(facet.x - from.x, facet.y - from.y) / speed) / 420;
        if (age < 1) running = true;
        if (age < 0) fill(facet, before, 0);
        else fill(facet, hue, age < 1 ? (1 - age) ** 2 * .17 : 0);
      }
      if (running) frame = requestAnimationFrame(step);
    };
    frame = requestAnimationFrame(step);
  }
  let wait = 0;
  addEventListener("resize", () => { clearTimeout(wait); wait = setTimeout(build, 80); });
  build();
  return { paint };
})();

function logoFor(id) {
  // Logos follow a naming rule: assets/logos/<id>.svg, else <id>.png.
  const logo = new Image(128, 128);
  logo.alt = "";
  logo.addEventListener("error", () => { logo.src = `assets/logos/${id}.png`; }, { once: true });
  logo.src = `assets/logos/${id}.svg`;
  return logo;
}

const preload = (id, at = 0) => { if (shots[id]?.[at]) new Image().src = shotUrl(id, at); };

// Shows one screenshot of the selected mod, on the page and in the enlarged view.
let request = 0;
async function show(next, direction = 0) {
  const list = shots[mod.id] ?? [], ticket = ++request;
  index = list.length ? (next + list.length) % list.length : 0;
  const [title, text] = list[index]?.[current] ?? [shortName(mod), ""];
  [...$("#features").children].forEach((feature, i) => feature.setAttribute("aria-current", String(i === index)));
  $("#gallery-title").textContent = title;
  $("#gallery-text").textContent = text;
  $("#screen").setAttribute("aria-label", `${strings[current].enlarge}${strings[current].colon}${title}`);
  const source = list.length ? shotUrl(mod.id, index) : `assets/logos/${mod.id}.png`;
  const pictures = [$("#shot"), $("#large")];
  if (pictures.every(picture => picture.getAttribute("src") === source)) return;
  // Decoded first, so the previous picture stays until the new one is ready.
  const picture = new Image();
  picture.src = source;
  await picture.decode().catch(() => {});
  if (ticket !== request) return;
  for (const target of pictures) {
    const started = target.hasAttribute("src") && target.getAttribute("src") !== source;
    target.src = source;
    if (started && !calm.matches) target.animate([{ opacity: .2, transform: `translateX(${direction * 36}px) scale(1.03)` }, { opacity: 1, transform: "none" }], { duration: 420, easing: ease });
  }
  list.forEach((_, i) => preload(mod.id, i));
}

function describe() {
  const t = strings[current];
  $("#mod-name").textContent = shortName(mod);
  $("#mod-text").textContent = (summaries[mod.id] ?? mod.description)[current] ?? mod.description.en;
  const meta = $("#mod-meta");
  meta.replaceChildren(`${t.version} ${newest(mod)}`);
  for (const [label, url] of [[t.homepage, mod.homepage], [t.source, mod.sourcePage]]) {
    if (!url || new URL(url).protocol !== "https:") continue;
    const link = document.createElement("a");
    link.href = url;
    link.textContent = label;
    meta.append(", ", link);
  }
  $("#features").replaceChildren(...(shots[mod.id] ?? []).map((shot, i) => {
    const feature = document.createElement("button"), title = document.createElement("strong"), text = document.createElement("span"), line = document.createElement("i");
    feature.type = "button";
    title.textContent = shot[current][0];
    line.textContent = shot[current][1];
    text.append(line);
    feature.append(title, text);
    feature.addEventListener("click", () => show(i, Math.sign(i - index)));
    return feature;
  }));
}

function select(next, slot) {
  if (next === mod) return;
  const direction = mod ? Math.sign(mods.indexOf(next) - mods.indexOf(mod)) : 0;
  const first = !mod;
  mod = next;
  const hue = looks[mod.id] ?? 250, box = slot?.getBoundingClientRect();
  document.documentElement.style.setProperty("--hue", hue);
  ground.paint(hue, first || !box ? null : { x: box.left + box.width / 2, y: box.top + box.height / 2 });
  [...$("#hotbar").children].forEach((other, i) => other.setAttribute("aria-current", String(mods[i] === mod)));
  describe();
  if (!first) {
    history.replaceState(null, "", "#" + mod.id);
    if (!calm.matches) for (const part of [$(".about"), $("#features")]) part.animate([{ opacity: 0, transform: `translateX(${direction * 22}px)` }, { opacity: 1, transform: "none" }], { duration: 380, easing: ease });
  }
  show(0, direction);
}

function render() {
  const t = strings[current];
  document.documentElement.lang = current;
  for (const element of document.querySelectorAll("[data-i18n]")) element.textContent = t[element.dataset.i18n];
  for (const element of document.querySelectorAll("[data-i18n-label]")) element.setAttribute("aria-label", t[element.dataset.i18nLabel]);
  const toggle = $("#language");
  toggle.textContent = t.switchTo;
  toggle.lang = t.switchLang;
  toggle.setAttribute("aria-label", t.switchLabel);
  for (const [name, label] of [[".close", t.close], [".prev", t.previous], [".next", t.next]]) $("#gallery " + name).setAttribute("aria-label", label);

  labelPause();

  const manager = catalog?.manager;
  if (manager) {
    const uri = new URL(manager.url);
    if (uri.protocol === "https:" && uri.hostname === "github.com" &&
        uri.pathname.startsWith("/Nitarii/Erenshor-Nitaris-Touch/releases/download/") &&
        uri.pathname.endsWith("/ENT.exe")) {
      $("#version").textContent = `${t.version} ${manager.version}, Windows x64`;
      const title = document.createElement("h3");
      title.textContent = "ENT " + manager.version;
      const note = document.createElement("p");
      note.textContent = manager.notes[current] ?? manager.notes.en;
      $("#history").replaceChildren(title, note);
    }
  }
  if (mod) { describe(); show(index); }
}

// The slideshow timer is the CSS bar under the current feature (see "timer" in style.css).
const labelPause = () => $("#pause").setAttribute("aria-label", strings[current][document.body.classList.contains("paused") ? "play" : "pause"]);
$("#pause").addEventListener("click", () => { document.body.classList.toggle("paused"); labelPause(); });
$("#features").addEventListener("animationend", event => { if (event.animationName === "timer") show(index + 1, 1); });

// Hotbar: a click or the key written on the slot. Keys are read by position, so they work unshifted on AZERTY.
const slots = mods.map((item, i) => {
  const slot = document.createElement("button"), tile = document.createElement("span");
  slot.type = "button";
  slot.className = "slot";
  tile.className = "tile";
  tile.append(logoFor(item.id));
  slot.append(tile, shortName(item));
  if (i < 10) {
    const key = document.createElement("kbd");
    key.textContent = String((i + 1) % 10);
    key.setAttribute("aria-hidden", "true");
    slot.append(key);
  }
  slot.addEventListener("click", () => select(item, slot));
  for (const event of ["pointerenter", "focus"]) slot.addEventListener(event, () => preload(item.id), { once: true });
  return slot;
});
$("#hotbar").append(...slots);

const dialog = $("#gallery"), view = $(".view");
// The screenshot grows into the enlarged view where the browser supports it.
function morph(from, to, change) {
  if (!document.startViewTransition || calm.matches) { change(); return; }
  from.style.viewTransitionName = "shot";
  document.startViewTransition(() => {
    from.style.viewTransitionName = "";
    change();
    to.style.viewTransitionName = "shot";
  }).finished.finally(() => { to.style.viewTransitionName = ""; });
}
const close = () => { if (dialog.open) morph(view, $("#screen"), () => dialog.close()); };
const turn = step => { if ((shots[mod?.id] ?? []).length > 1) show(index + step, step); };
$("#screen").addEventListener("click", () => morph($("#screen"), view, () => dialog.showModal()));
$("#gallery .close").addEventListener("click", close);
$("#gallery .prev").addEventListener("click", () => turn(-1));
$("#gallery .next").addEventListener("click", () => turn(1));
dialog.addEventListener("cancel", event => { event.preventDefault(); close(); });
dialog.addEventListener("click", event => { if (event.target === dialog) close(); });
let startX = null;
view.addEventListener("pointerdown", event => { startX = event.target.closest("button") ? null : event.clientX; });
view.addEventListener("pointerup", event => {
  const moved = startX === null ? 0 : event.clientX - startX;
  startX = null;
  if (Math.abs(moved) > 45) turn(moved < 0 ? 1 : -1);
});

addEventListener("keydown", event => {
  if (event.ctrlKey || event.altKey || event.metaKey || document.querySelector(":popover-open")) return;
  const digit = /^(?:Digit|Numpad)(\d)$/.exec(event.code)?.[1];
  if (digit && !dialog.open) { const at = (Number(digit) + 9) % 10; if (mods[at]) select(mods[at], slots[at]); }
  else if (event.key === "ArrowLeft") turn(-1);
  else if (event.key === "ArrowRight") turn(1);
});

const linked = () => mods.findIndex(item => "#" + item.id === location.hash);
addEventListener("hashchange", () => { const at = linked(); if (at >= 0) select(mods[at], slots[at]); });
$("#language").addEventListener("click", () => {
  current = current === "en" ? "fr" : "en";
  try { localStorage.setItem("ent-language", current); } catch { /* private mode: the choice lasts for this page only */ }
  render();
});
render();
if (mods.length) select(mods[Math.max(0, linked())]);
