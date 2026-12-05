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
    version: "Version", switchTo: "FR", switchLabel: "Afficher le site en français", switchLang: "fr"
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
    version: "Version", switchTo: "EN", switchLabel: "Show the website in English", switchLang: "en"
  }
};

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

let current = storedLanguage();
render(current);
document.querySelector("#language").addEventListener("click", () => {
  current = current === "en" ? "fr" : "en";
  try { localStorage.setItem("ent-language", current); } catch { /* private mode: the choice lasts for this page only */ }
  render(current);
});
