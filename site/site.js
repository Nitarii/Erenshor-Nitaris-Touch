"use strict";

const art = {
  "no-post-cast-delay": ["cast", "Astrolabe médiéval en laiton"],
  "quest-item-advisor": ["quest", "Livre d’heures enluminé"],
  "adventure-guide": ["guide", "Gravure représentant un château et un chemin"]
};
const catalog = globalThis.ENT_CATALOG;
if (catalog) {
  const list = document.querySelector("#mod-list");
  for (const component of catalog.components.filter(component => component.kind === "mod")) {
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
    const status = component.releases.some(release => release.channel === "stable")
      ? "Disponible" : component.releases.length ? "Expérimental" :
        component.id === "adventure-guide" ? "Source en attente" : "Prévu";
    byline.textContent = component.author + " · " + status;
    const name = document.createElement("h3");
    name.textContent = component.name;
    const description = document.createElement("p");
    description.textContent = component.description.fr;
    body.append(byline, name, description);
    card.append(body);
    list.append(card);
  }
  if (catalog.manager) {
    const manager = catalog.manager;
    const download = document.querySelector("#download");
    const uri = new URL(manager.url);
    if (uri.protocol === "https:" && uri.hostname === "github.com" &&
        uri.pathname.startsWith("/Nitarii/Erenshor-Nitaris-Touch/releases/download/") &&
        uri.pathname.endsWith("/ENT.exe")) {
      download.href = uri.href;
      download.removeAttribute("aria-disabled");
      download.textContent = "Télécharger ENT.exe";
      document.querySelector("#version").textContent = "Version " + manager.version;
      const title = document.createElement("h3");
      title.textContent = "ENT " + manager.version;
      const note = document.createElement("p");
      note.textContent = manager.notes.fr;
      document.querySelector("#history").replaceChildren(title, note);
    }
  }
}
