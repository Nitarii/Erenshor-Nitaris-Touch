"use strict";

const art = {
  "spell-queue": ["cast", "Astrolabe médiéval en laiton"],
  "quest-item-advisor": ["quest", "Livre d’heures enluminé"]
};
const catalog = globalThis.ENT_CATALOG;
if (catalog) {
  const list = document.querySelector("#mod-list");
  for (const component of catalog.components.filter(component => component.kind === "mod" && component.releases.length > 0)) {
    const card = document.createElement("article");
    card.className = "mod";
    if (art[component.id]) {
      const [image, alt] = art[component.id];
      const illustration = document.createElement("img");
      illustration.src = "assets/" + image + ".jpg";
      illustration.alt = alt;
      illustration.className = image;
      illustration.loading = "lazy";
      card.append(illustration);
    }
    const body = document.createElement("div");
    body.className = "mod-body";
    const byline = document.createElement("p");
    byline.className = "byline";
    byline.textContent = component.author + " · Disponible";
    const name = document.createElement("h3");
    name.textContent = component.name;
    const description = document.createElement("p");
    description.textContent = component.description.fr;
    body.append(byline, name, description);
    const sources = document.createElement("p");
    for (const [label, url] of [["Site officiel du mod", component.homepage], ["Paquet d’origine · Thunderstore", component.sourcePage]]) {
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
  const cachedDownload = document.querySelector('#download[aria-disabled="true"]');
  if (cachedDownload) {
    cachedDownload.href = "https://github.com/Nitarii/Erenshor-Nitaris-Touch/releases/latest/download/ENT.exe";
    cachedDownload.removeAttribute("aria-disabled");
    cachedDownload.textContent = "Télécharger ENT.exe";
  }

  if (catalog.manager) {
    const manager = catalog.manager;
    const uri = new URL(manager.url);
    if (uri.protocol === "https:" && uri.hostname === "github.com" &&
        uri.pathname.startsWith("/Nitarii/Erenshor-Nitaris-Touch/releases/download/") &&
        uri.pathname.endsWith("/ENT.exe")) {
      document.querySelector("#version").textContent = "Version " + manager.version;
      const title = document.createElement("h3");
      title.textContent = "ENT " + manager.version;
      const note = document.createElement("p");
      note.textContent = manager.notes.fr;
      document.querySelector("#history").replaceChildren(title, note);
    }
  }
}
