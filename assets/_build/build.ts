// Rebuilds every image except the demo: bun assets/_build/build.ts
// Needs Bun and Chrome (CHROME_BIN overrides the path). The demo is recorded by demo.ps1.
import { mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { pathToFileURL } from "node:url";
import { deflateSync } from "node:zlib";
import { Browser } from "./cdp.ts";
import { field } from "./loupe.js";

process.env.CHROME_BIN ??= "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe";
const here = import.meta.dir;
const assets = join(here, "..");
const at = (...p: string[]) => join(assets, ...p);
for (const d of ["art", "brand", "demo", "readme", "social"]) mkdirSync(at(d), { recursive: true });

const INK = "#0C0B0B", ULTRA = "#12078F", PALE = "#C5C2EB", OFFWHITE = "#EEEAE4";

// The symbol, on a 16-unit grid: a linen tester half folded, seen from the side. Two plates and the
// arm between them, each plate with its opening.
const SYMBOL = "M2 2H6V5H2ZM8 2H14V5L5 11H8V14H2V11L11 5H8ZM10 11H14V14H10Z";

// --- 1-bit art: 4x4 ordered dither, then nearest-neighbour 2x ---

const BAYER = [[1, 9, 3, 11], [13, 5, 15, 7], [4, 12, 2, 10], [16, 8, 14, 6]];
const crcTable = Array.from({ length: 256 }, (_, n) => {
  for (let k = 0; k < 8; k++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1;
  return n >>> 0;
});
function chunk(type: string, data: Buffer) {
  const body = Buffer.concat([Buffer.from(type), data]);
  let c = 0xffffffff;
  for (const b of body) c = crcTable[(c ^ b) & 255] ^ (c >>> 8);
  const out = Buffer.alloc(body.length + 8);
  out.writeUInt32BE(data.length, 0);
  body.copy(out, 4);
  out.writeUInt32BE((c ^ 0xffffffff) >>> 0, body.length + 4);
  return out;
}
/** A PNG with one opaque ink on transparency. */
function plate(file: string, w: number, h: number, ink: string, dark: boolean, unit: number, cx: number, cy: number) {
  const [W, H] = [w * 2, h * 2];
  const row = Math.ceil(W / 8) + 1;
  const raw = Buffer.alloc(row * H);
  for (let y = 0; y < h; y++)
    for (let x = 0; x < w; x++) {
      if (1 - field(x, y, w, h, dark, unit, cx, cy) >= BAYER[y % 4][x % 4] / 17) continue;
      for (const Y of [y * 2, y * 2 + 1])
        for (const X of [x * 2, x * 2 + 1]) raw[Y * row + 1 + (X >> 3)] |= 128 >> (X & 7);
    }
  const head = Buffer.alloc(13);
  head.writeUInt32BE(W, 0);
  head.writeUInt32BE(H, 4);
  head.set([1, 3, 0, 0, 0], 8);
  writeFileSync(file, Buffer.concat([
    Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
    chunk("IHDR", head),
    chunk("PLTE", Buffer.concat([Buffer.alloc(3), Buffer.from(ink.slice(1), "hex")])),
    chunk("tRNS", Buffer.from([0, 255])),
    chunk("IDAT", deflateSync(raw, { level: 9 })),
    chunk("IEND", Buffer.alloc(0)),
  ]));
}
plate(at("art/loupe-light.png"), 460, 440, ULTRA, false, 23, 0.47, 0.56);
plate(at("art/loupe-dark.png"), 460, 440, PALE, true, 23, 0.47, 0.56);
plate(at("art/loupe-social.png"), 700, 640, PALE, true, 34, 0.5, 0.56);

// --- Symbol, lockup, avatar ---

const mark = (fill: string, ground = "") =>
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16">${ground && `<path fill="${ground}" d="M0 0H16V16H0Z"/>`}<path fill="${fill}" d="${SYMBOL}"/></svg>\n`;
writeFileSync(at("brand/symbol.svg"), mark(ULTRA));
writeFileSync(at("brand/symbol-light.svg"), mark(ULTRA));
writeFileSync(at("brand/symbol-dark.svg"), mark(PALE));
writeFileSync(at("brand/symbol-mono.svg"), mark("currentColor"));
const font = readFileSync(at("fonts/unbounded.woff2")).toString("base64");
for (const [name, fill, text] of [["light", ULTRA, INK], ["dark", PALE, OFFWHITE]])
  writeFileSync(at(`brand/lockup-${name}.svg`), `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 640 96"><style>@font-face{font-family:Unbounded;font-weight:200 900;src:url(data:font/woff2;base64,${font})}</style><path fill="${fill}" transform="scale(6)" d="${SYMBOL}"/><text x="112" y="67" fill="${text}" font-family="Unbounded" font-weight="800" font-size="54" letter-spacing="-2.4">WinZoomDraw</text></svg>\n`);

const tmp = mkdtempSync(join(here, ".tmp-"));
const browser = await Browser.launch();
try {
  const page = await browser.page();
  const shoot = async (url: string, out: string, w: number, h: number, scale = 1) => {
    await page.viewport(w, h, scale);
    await page.goto(url);
    writeFileSync(out, await page.screenshot({ x: 0, y: 0, width: w, height: h }));
    console.log(out.slice(assets.length + 1));
  };
  const html = (name: string, text: string) => {
    const f = join(tmp, name);
    writeFileSync(f, text);
    return pathToFileURL(f).href;
  };
  for (const s of [512, 1024])
    for (const [suffix, fill] of [["", ULTRA], ["-light", ULTRA], ["-dark", PALE], ["-mono", INK]])
      await shoot(html("m.html", `<style>*{margin:0}svg{display:block;width:100vw}</style>${mark(fill)}`), at(`brand/symbol${suffix}-${s}.png`), s, s);
  const inset = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="-6 -6 28 28"><path fill="${OFFWHITE}" d="${SYMBOL}"/></svg>`;
  await shoot(html("a.html", `<style>*{margin:0}body{background:${ULTRA}}svg{display:block;width:100vw}</style>${inset}`), at("brand/avatar-1024.png"), 1024, 1024);

  // Layouts keep SYMBOL as a placeholder; a filled copy sits one level deeper, so paths gain a "../".
  const layout = (name: string) =>
    html(name, readFileSync(join(here, name), "utf8").replace('d="SYMBOL"', `d="${SYMBOL}"`).replace('href="theme.css"', 'href="../theme.css"').replaceAll('src="../', 'src="../../'));
  const hero = layout("hero.html");
  for (const theme of ["light", "dark"]) await shoot(`${hero}?theme=${theme}`, at(`readme/hero-${theme}.png`), 800, 440, 2);
  await shoot(layout("social.html"), at("social/social-preview.png"), 1280, 640);
  // What demo.ps1 needs: the sheet, its captions, and where the row to circle is.
  await shoot(layout("caption.html"), at("demo/captions.png"), 960, 300);
  await shoot(layout("scene.html"), at("demo/scene.png"), 1920, 1080);
  const row = await page.eval<number>("(() => { const r = document.querySelectorAll('tr')[6].getBoundingClientRect(); return (r.top + r.bottom) / 2 })()");
  writeFileSync(at("demo/row.txt"), `${row}\n`);
} finally {
  await browser.close();
  rmSync(tmp, { recursive: true, force: true });
}
