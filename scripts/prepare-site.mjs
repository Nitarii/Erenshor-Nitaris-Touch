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
await writeFile(resolve(output, "catalog.js"), "globalThis.ENT_CATALOG = " + JSON.stringify(catalog) + ";\n");
console.log(output);

