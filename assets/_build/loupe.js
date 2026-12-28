// The hero object: an open linen tester (folding loupe) standing on a sheet, magnifying the weave
// and a pencil stroke that runs out from under it. A small orthographic ray marcher.
// field(x, y, w, h, dark) returns ink coverage from 0 (empty ground) to 1.
const H = 6.6;
const LENS = 3.7;
const yaw = (29 * Math.PI) / 180;
const pitch = (40 * Math.PI) / 180;
const [sy, cy, sp, cp] = [Math.sin(yaw), Math.cos(yaw), Math.sin(pitch), Math.cos(pitch)];
const D = [sy * cp, cy * cp, -sp];
const R = [cy, -sy, 0];
const U = [sy * sp, cy * sp, cp];

const clamp = (v, lo = 0, hi = 1) => Math.min(hi, Math.max(lo, v));
const smooth = (a, b, v) => {
  const t = clamp((v - a) / (b - a));
  return t * t * (3 - 2 * t);
};
const hash = (x, y) => {
  let n = (Math.imul(x | 0, 374761393) + Math.imul(y | 0, 668265263)) | 0;
  n = Math.imul(n ^ (n >>> 13), 1274126177);
  return ((n ^ (n >>> 16)) >>> 0) / 4294967296;
};

const box = (x, y, z, a, b, c) => {
  const [p, q, r] = [Math.abs(x) - a, Math.abs(y) - b, Math.abs(z) - c];
  return Math.hypot(Math.max(p, 0), Math.max(q, 0), Math.max(r, 0)) + Math.min(Math.max(p, q, r), 0);
};
const disc = (x, y, z, r, c) => Math.max(Math.hypot(x, y) - r, Math.abs(z) - c);

function sdf(x, y, z) {
  const base = Math.max(box(x, y, z - 0.35, 5, 5, 0.35), -box(x, y, z, 2.9, 2.9, 2));
  const back = Math.max(box(x, y - 4.8, z - H / 2, 4.3, 0.3, H / 2), -box(x, y - 4.8, z - H / 2, 2.6, 2, 1.7));
  const top = Math.max(box(x, y, z - H, 5, 5, 0.35), -disc(x, y, z - H, LENS, 2));
  const rim = Math.max(disc(x, y, z - H - 0.2, LENS + 0.55, 0.65), -disc(x, y, z - H, LENS, 3));
  const hinge = Math.min(
    Math.max(Math.hypot(y - 5, z - 0.5) - 0.55, Math.abs(x) - 4.7),
    Math.max(Math.hypot(y - 5, z - H) - 0.55, Math.abs(x) - 4.7),
  );
  return Math.min(base, back, top, rim, hinge);
}

function march(o, d, far) {
  let t = 0;
  for (let i = 0; i < 140 && t < far; i++) {
    const s = sdf(o[0] + d[0] * t, o[1] + d[1] * t, o[2] + d[2] * t);
    if (s < 0.004) return t;
    t += s * 0.95;
  }
  return Infinity;
}

const L = (() => {
  // Upper left, towards the viewer, up.
  const v = [-R[0] - 0.45 * sy, -R[1] - 0.45 * cy, 1.35];
  const n = Math.hypot(...v);
  return v.map((c) => c / n);
})();

// The pencil line on the sheet: through the window, out to the right, wiped away at its end.
const strokeY = (x) => 0.95 * Math.sin(x * 0.85 + 0.4) - 0.1 * x;
const strokeAt = (x, y, half) => (x > -2.3 && x < 15 ? smooth(half + 0.08, half - 0.08, Math.abs(y - strokeY(x)) * 0.86) : 0);
const weave = (x, y, p) => {
  const [a, b] = [Math.floor(x / p), Math.floor(y / p)];
  const [u, v] = [x / p - a, y / p - b];
  const over = (a + b) % 2 === 0;
  return over ? smooth(0.5, 0.15, Math.abs(u - 0.5)) : smooth(0.5, 0.15, Math.abs(v - 0.5));
};

export function field(px, py, w, h, dark, unit, cx, cyy) {
  const a = (px - cx * w) / unit;
  const b = (cyy * h - py) / unit;
  const o = [0, 1, 2].map((i) => R[i] * a + U[i] * b - D[i] * 40 + (i === 2 ? 2.6 : 0));
  const ground = -o[2] / D[2];
  const t = march(o, D, ground);

  // Through the glass: the sheet under the window, enlarged about its centre.
  const tl = (H + 0.5 - o[2]) / D[2];
  const [lx, ly] = [o[0] + D[0] * tl, o[1] + D[1] * tl];
  const rl = Math.hypot(lx, ly);
  if (rl < LENS && t > tl) {
    const [gx, gy] = [lx / 2.5, ly / 2.5];
    const s = strokeAt(gx, gy, 0.34);
    const glint = smooth(0.35, 0, Math.abs(rl - 3.05)) * smooth(0.5, 0.9, (-lx * 0.8 + ly * 0.6) / (rl || 1));
    const cloth = 0.1 + 0.3 * weave(gx, gy, 0.5) + 0.16 * smooth(2.4, 3.7, rl);
    const c = Math.max(s, cloth * (1 - s));
    return dark ? clamp(s > 0.5 ? 0.98 : 0.04 + 0.22 * weave(gx, gy, 0.5) + 0.7 * glint) : clamp(c * (1 - glint));
  }

  if (t < ground) {
    const p = [0, 1, 2].map((i) => o[i] + D[i] * t);
    const e = 0.01;
    const n = [
      sdf(p[0] + e, p[1], p[2]) - sdf(p[0] - e, p[1], p[2]),
      sdf(p[0], p[1] + e, p[2]) - sdf(p[0], p[1] - e, p[2]),
      sdf(p[0], p[1], p[2] + e) - sdf(p[0], p[1], p[2] - e),
    ];
    const len = Math.hypot(...n) || 1;
    const nn = n.map((c) => c / len);
    const q = p.map((c, i) => c + nn[i] * 0.05);
    const lit = march(q, L, 24) === Infinity ? 1 : 0.18;
    let open = 0;
    for (const s of [0.4, 0.9, 1.6]) open += clamp(sdf(q[0] + nn[0] * s, q[1] + nn[1] * s, q[2] + nn[2] * s) / s) / 3;
    // Matte cast metal, and a screw at each front corner of the plates.
    let albedo = 0.86 + 0.08 * (hash(Math.round(p[0] * 9), Math.round(p[1] * 9 + p[2] * 31)) - 0.5);
    if (nn[2] > 0.9) {
      const screw = Math.hypot(Math.abs(p[0]) - 4.25, p[1] + 4.25);
      if (screw < 0.42) albedo *= Math.abs(p[0] - p[1] - (p[0] > 0 ? 8.5 : 0)) < 0.16 ? 0.1 : 0.55;
    }
    const direct = (Math.max(0, nn[0] * L[0] + nn[1] * L[1] + nn[2] * L[2]) * lit) ** 0.75;
    const Y = clamp(albedo * (0.15 + 0.85 * direct) * 1.12 * (0.35 + 0.65 * open));
    return dark ? 0.04 + 0.84 * Y : clamp(1.0 - Y);
  }

  const [gx, gy] = [o[0] + D[0] * ground, o[1] + D[1] * ground];
  const inside = Math.abs(gx) < 2.9 && Math.abs(gy) < 2.9;
  const fade = smooth(14.5, 7, gx);
  const s = strokeAt(gx, gy, 0.34) * (hash(Math.round(px), Math.round(py)) < fade ? 1 : 0);
  if (s > 0.5) return 0.98;
  const shaded = march([gx, gy, 0.03], L, 24) !== Infinity;
  const contact = smooth(1.1, 0, sdf(gx, gy, 0.05));
  const reach = smooth(15, 4, Math.hypot(gx, gy));
  if (dark) return inside ? 0.05 + (shaded ? 0.05 : 0.2) * weave(gx, gy, 0.5) : 0;
  const shadow = Math.max(shaded ? 0.44 * reach : 0, 0.6 * contact);
  return clamp(inside ? shadow * 0.8 + 0.22 * weave(gx, gy, 0.5) : shadow);
}
