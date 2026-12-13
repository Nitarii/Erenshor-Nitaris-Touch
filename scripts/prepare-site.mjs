import { createHash } from "node:crypto";
import { cp, mkdir, readFile, writeFile } from "node:fs/promises";
import { resolve, dirname } from "node:path";
import { fileURLToPath } from "node:url";

const root = resolve(dirname(fileURLToPath(import.meta.url)), "..");
const output = resolve(root, "artifacts/site");
const input = process.argv[2] ?? resolve(root, "distribution/catalog.json");
const catalog = JSON.parse(await readFile(input, "utf8"));
if (catalog.schema !== 1 || !Array.isArray(catalog.components)) {
  throw new Error("Catalogue ENT invalide");
}
await mkdir(output, { recursive: true });
await cp(resolve(root, "site"), output, { recursive: true });
await cp(resolve(root, "src/ENT/ent.ico"), resolve(output, "assets/ent.ico"));
const catalogScript = "globalThis.ENT_CATALOG = " + JSON.stringify(catalog) + ";\n";
const siteScript = await readFile(resolve(root, "site/site.js"), "utf8");
const styles = await readFile(resolve(root, "site/style.css"), "utf8");
let page = await readFile(resolve(root, "site/index.html"), "utf8");

// Keep catalog.js available for older cached HTML, and version the scripts and styles referenced by the new page.
await writeFile(resolve(output, "catalog.js"), catalogScript);
for (const [name, extension, content] of [["catalog", "js", catalogScript], ["site", "js", siteScript], ["style", "css", styles]]) {
  const sha = createHash("sha256").update(content).digest("hex").slice(0, 12);
  const filename = `${name}.${sha}.${extension}`;
  await writeFile(resolve(output, filename), content);
  page = page.replace(`"${name}.${extension}"`, `"${filename}"`);
}
await writeFile(resolve(output, "index.html"), page);
console.log(output);

