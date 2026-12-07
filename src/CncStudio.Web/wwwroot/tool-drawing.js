// WEB-FERR-DESENHO-01: desenho técnico da ferramenta no cadastro da web.
// Fresa: corte + porca ER + flange e cone BT40 com as mesmas proporções do 3D (SceneMeshes.BtHolder).
// Torno: os mesmos contornos do 3D (LatheToolShape): pastilha 80° no cabo 25×25, rosca 60°, bedame, barra interna.
// Nada suposto: medida vazia sai com "?" e contorno tracejado; as cotas ficam fora do desenho.

export const LATHE_KINDS = ['torno-externa', 'torno-interna', 'bedame', 'bedame-interno', 'rosca-externa', 'rosca-interna'];
export const PARTING_KINDS = ['bedame', 'bedame-interno'];
const W = 360, H = 300;
const C = { bg: '#101b26', axis: '#415569', dim: '#8dbbd0', text: '#c9d8e4', coat: '#d6a93c', coatEdge: '#f3d27a', steel: '#9aa7b3', steelEdge: '#d4e0ea',
  holder: '#5f7182', holderEdge: '#a9bccb', nut: '#7c8b99', rib: '#55636f', insert: '#e3b341', part: '#2a3a4a', err: '#ff7b72', ok: '#3fb950' };

const fmt = v => Number.isFinite(+v) && +v > 0 ? (+v).toLocaleString('pt-BR', { maximumFractionDigits: 3 }) : '?';
const has = v => Number.isFinite(+v) && +v > 0;
const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
const n2 = v => Math.round(v * 100) / 100;

/** Confere a geometria de uma ferramenta: as mesmas regras do Salvar. Devolve { message, field } ou null. */
export function checkTool(t) {
  if (!t || !t.Kind) return { message: 'Escolha o tipo da ferramenta.', field: 'Kind' };
  const ok = v => Number.isFinite(v) && v > 0 && v <= 100000;
  if (!Number.isInteger(t.Number) || t.Number < 1 || t.Number > 9999) return { message: 'O número T vai de 1 a 9999.', field: 'Number' };
  if (LATHE_KINDS.includes(t.Kind)) {
    if (PARTING_KINDS.includes(t.Kind)) {
      if (!ok(t.InsertWidth)) return { message: 'Informe a largura do inserto.', field: 'InsertWidth' };
      if (t.InsertWidth > 50) return { message: 'A largura do inserto vai de 0 até 50 mm.', field: 'InsertWidth' };
    }
    if (!(Number.isFinite(t.CornerRadius) && t.CornerRadius >= 0 && t.CornerRadius <= 5)) return { message: 'O raio da ponta vai de 0 até 5 mm.', field: 'CornerRadius' };
    return null;
  }
  for (const [k, label] of [['Diameter', 'o Ø de corte'], ['CuttingLength', 'o comprimento de corte'], ['HolderDiameter', 'o Ø do porta-ferramenta'], ['HolderLength', 'o comprimento do porta-ferramenta']])
    if (!ok(t[k])) return { message: 'Informe ' + label + '.', field: k };
  if (t.Kind === 'fresa-toroidal' && !(Number.isFinite(t.CornerRadius) && t.CornerRadius > 0)) return { message: 'Informe o raio de canto.', field: 'CornerRadius' };
  if (t.Kind === 'fresa-toroidal' && t.CornerRadius > t.Diameter / 2) return { message: 'O raio de canto passa da metade do Ø de corte (' + fmt(t.Diameter / 2) + ' mm).', field: 'CornerRadius' };
  if (t.Kind === 'broca' && !(Number.isFinite(t.TipAngle) && t.TipAngle > 0 && t.TipAngle < 180)) return { message: 'O ângulo da ponta precisa estar entre 0° e 180°.', field: 'TipAngle' };
  return null;
}

// ---------- fresa ----------
const BT = { flangeR: 31.5, flangeT: 15.9, gaugeR: 22.225, taper: 62, stud: 16 };
const shankOf = d => Math.min(12, Math.max(4, d * 0.5)); // haste à vista entre o corte e a porca (como no 3D)

function btOutline(zb, nutR, holderLen, toolR) {
  // Contorno (raio, altura) do BT40 com porca ER, igual a SceneMeshes.BtHolder
  let ln = Math.min(holderLen * 0.45, Math.min(42, Math.max(12, nutR * 1.3)));
  ln = Math.min(holderLen, Math.max(Math.min(10, holderLen), ln));
  const rn = Math.min(nutR, Math.max(toolR + 1.5, nutR * 0.64));
  const bodyR = nutR * 0.88, flangeR = Math.max(BT.flangeR, nutR * 1.15);
  const neckTop = Math.max(bodyR, Math.min(flangeR * 0.78, bodyR * 1.55));
  const zF = zb + Math.max(holderLen, ln + 4), tf = BT.flangeT, gauge = Math.min(BT.gaugeR, flangeR * 0.72);
  const zTop = zF + tf + BT.taper, rTaper = gauge - BT.taper * 7 / 48;
  const rStud = Math.max(3, Math.min(6.5, rTaper * 0.6)), rKnob = rStud * 1.3;
  return {
    nut: [[0, zb], [rn, zb], [nutR, zb + ln * 0.38], [nutR, zb + ln], [0, zb + ln]],
    ribs: Array.from({ length: 6 }, (_, k) => zb + ln * 0.5 + k * ln * 0.5 / 7),
    ribH: ln * 0.5 / 7 * 0.45,
    body: [[0, zb + ln], [bodyR, zb + ln], [neckTop, zF], [flangeR, zF], [flangeR, zF + tf * 0.3], [flangeR - Math.min(1.8, flangeR * 0.06), zF + tf * 0.42],
      [flangeR, zF + tf * 0.54], [flangeR, zF + tf], [gauge, zF + tf], [rTaper, zTop], [rStud, zTop], [rStud, zTop + BT.stud * 0.6],
      [rKnob, zTop + BT.stud * 0.6], [rKnob, zTop + BT.stud], [0, zTop + BT.stud]],
    zFlange: zF, top: zTop + BT.stud, flangeR, nutR, ln,
  };
}

// Polígono de revolução (meio contorno) espelhado no eixo, em coordenadas de tela
function revolved(half, map) {
  const right = half.map(([r, z]) => map(r, z)), left = half.slice().reverse().map(([r, z]) => map(-r, z));
  return right.concat(left).map(p => n2(p[0]) + ',' + n2(p[1])).join(' ');
}

function dimV(x, y1, y2, label, side) {
  // Cota vertical: linha com setas e texto ao lado (side = -1 à esquerda, 1 à direita)
  const a = 4, tx = x + side * 6, mid = (y1 + y2) / 2;
  return '<path d="M' + n2(x) + ' ' + n2(y1) + 'V' + n2(y2) + 'M' + n2(x - a / 2) + ' ' + n2(y1 + a) + 'L' + n2(x) + ' ' + n2(y1) + 'L' + n2(x + a / 2) + ' ' + n2(y1 + a) +
    'M' + n2(x - a / 2) + ' ' + n2(y2 - a) + 'L' + n2(x) + ' ' + n2(y2) + 'L' + n2(x + a / 2) + ' ' + n2(y2 - a) + '" stroke="' + C.dim + '" fill="none" stroke-width="1"/>' +
    '<text x="' + n2(tx) + '" y="' + n2(mid + 4) + '" fill="' + C.dim + '" font-size="12" text-anchor="' + (side < 0 ? 'end' : 'start') + '">' + esc(label) + '</text>';
}
function dimH(x1, x2, y, label) {
  const a = 4, w = Math.abs(x2 - x1), inside = w > 16;
  const arrows = inside
    ? 'M' + n2(x1 + a) + ' ' + n2(y - a / 2) + 'L' + n2(x1) + ' ' + n2(y) + 'L' + n2(x1 + a) + ' ' + n2(y + a / 2) + 'M' + n2(x2 - a) + ' ' + n2(y - a / 2) + 'L' + n2(x2) + ' ' + n2(y) + 'L' + n2(x2 - a) + ' ' + n2(y + a / 2)
    : 'M' + n2(x1 - a) + ' ' + n2(y - a / 2) + 'L' + n2(x1) + ' ' + n2(y) + 'L' + n2(x1 - a) + ' ' + n2(y + a / 2) + 'M' + n2(x2 + a) + ' ' + n2(y - a / 2) + 'L' + n2(x2) + ' ' + n2(y) + 'L' + n2(x2 + a) + ' ' + n2(y + a / 2);
  return '<path d="M' + n2(Math.min(x1, x2) - (inside ? 0 : 8)) + ' ' + n2(y) + 'H' + n2(Math.max(x1, x2) + (inside ? 0 : 8)) + arrows + '" stroke="' + C.dim + '" fill="none" stroke-width="1"/>' +
    '<text x="' + n2((x1 + x2) / 2) + '" y="' + n2(y + 15) + '" fill="' + C.dim + '" font-size="12" text-anchor="middle">' + esc(label) + '</text>';
}
const ext = (x1, y1, x2, y2) => '<path d="M' + n2(x1) + ' ' + n2(y1) + 'L' + n2(x2) + ' ' + n2(y2) + '" stroke="' + C.axis + '" stroke-width=".8"/>';

function millSvg(t, kind) {
  // Medida vazia: desenha com uma proporção só para mostrar a forma (tracejado), e a cota diz "?"
  const D = has(t.Diameter) ? +t.Diameter : NaN, Lc = has(t.CuttingLength) ? +t.CuttingLength : NaN;
  const Hd = has(t.HolderDiameter) ? +t.HolderDiameter : NaN, Hl = has(t.HolderLength) ? +t.HolderLength : NaN;
  const d = D || 10, face = kind === 'fresa-facear';
  const r = d / 2, lc = Lc || (face ? r * 0.6 : d * 2.5), hl = Hl || 45, nutR = Math.max((Hd || (face ? d * 0.5 : Math.max(d * 1.8, 20))) / 2, face ? 0 : r);
  const shank = face ? 0 : shankOf(d), zb = lc + shank;
  const bt = btOutline(zb, nutR, hl, r);
  const total = bt.top, maxR = Math.max(bt.flangeR, r, nutR);
  // Espaço: cotas à esquerda (60 px) e à direita (70 px), título em cima, legenda embaixo
  const left = 70, right = W - 78, topY = 30, botY = H - 62;
  const k = Math.min(3.2, (botY - topY) / total, (right - left) / (2 * maxR));
  const cx = (left + right) / 2, tipY = botY;
  const map = (x, z) => [cx + x * k, tipY - z * k];
  const dashed = v => Number.isFinite(v) ? '' : ' stroke-dasharray="3 3"';
  let g = '<path d="M' + cx + ' ' + (topY - 6) + 'V' + (tipY + 6) + '" stroke="' + C.axis + '" stroke-dasharray="6 3 1 3"/>';
  // Porta-ferramenta (corpo, flange e cone) e porca ER
  g += '<polygon points="' + revolved(bt.body, map) + '" fill="' + C.holder + '" stroke="' + C.holderEdge + '" stroke-width="1.1"' + dashed(Hl) + '/>';
  g += '<polygon points="' + revolved(bt.nut, map) + '" fill="' + C.nut + '" stroke="' + C.holderEdge + '" stroke-width="1.1"' + dashed(Hd) + '/>';
  for (const z of bt.ribs) { const [x0, y0] = map(-nutR, z + bt.ribH), [x1] = map(nutR, z); g += '<rect x="' + n2(x0) + '" y="' + n2(y0) + '" width="' + n2(x1 - x0) + '" height="' + n2(Math.max(1, bt.ribH * k)) + '" fill="' + C.rib + '"/>'; }
  // Corte
  const coat = ['fresa', 'fresa-esferica', 'fresa-toroidal', 'broca'].includes(kind);
  const fill = face ? C.holder : coat ? C.coat : C.steel, edge = face ? C.holderEdge : coat ? C.coatEdge : C.steelEdge;
  let cut;
  if (kind === 'fresa-esferica') {
    const steps = 12, pts = [[0, 0]];
    for (let i = 1; i <= steps; i++) { const a = Math.PI / 2 * i / steps; pts.push([r * Math.sin(a), r - r * Math.cos(a)]); }
    cut = pts.concat([[r, lc], [0, lc]]);
  } else if (kind === 'fresa-toroidal') {
    const rc = Math.min(r, has(t.CornerRadius) ? +t.CornerRadius : 0), pts = [[0, 0], [r - rc, 0]];
    for (let i = 1; i <= 8; i++) { const a = Math.PI / 2 * i / 8; pts.push([r - rc + rc * Math.sin(a), rc - rc * Math.cos(a)]); }
    cut = pts.concat([[r, lc], [0, lc]]);
  } else if (kind === 'broca') {
    const ang = Number.isFinite(+t.TipAngle) && t.TipAngle > 0 && t.TipAngle < 180 ? +t.TipAngle : 118;
    const h = r / Math.tan(ang / 2 * Math.PI / 180);
    cut = [[0, 0], [r, Math.min(h, lc * 0.9)], [r, lc], [0, lc]];
  } else if (kind === 'macho') {
    const ch = Math.min(lc * 0.3, d * 0.6);
    cut = [[0, 0], [r * 0.7, 0], [r, ch], [r, lc], [0, lc]];
  } else cut = [[0, 0], [r, 0], [r, lc], [0, lc]];
  g += '<polygon points="' + revolved(cut, map) + '" fill="' + fill + '" stroke="' + edge + '" stroke-width="1.1"' + dashed(D) + '/>';
  // Haste lisa até a porca
  if (shank > 0) { const [x0, y0] = map(-r, zb), [x1, y1] = map(r, lc); g += '<rect x="' + n2(x0) + '" y="' + n2(y0) + '" width="' + n2(x1 - x0) + '" height="' + n2(y1 - y0) + '" fill="' + C.steel + '" stroke="' + C.steelEdge + '" stroke-width="1"/>'; }
  // Detalhes: canais em hélice, filete do macho, pastilhas do cabeçote de facear
  const [, yTop] = map(0, lc), [, yTip] = map(0, 0);
  if (['fresa', 'fresa-esferica', 'fresa-toroidal', 'broca'].includes(kind)) {
    const n = Math.max(2, Math.round(lc / Math.max(2, d * 0.9))), start = kind === 'broca' || kind === 'fresa-esferica' ? r * 0.8 : r * 0.25;
    for (let i = 0; i < n; i++) {
      const z0 = start + (lc - start) * i / n, z1 = start + (lc - start) * (i + 1) / n;
      if (z1 > lc) break;
      const [a0, b0] = map(-r, z0), [a1, b1] = map(r, z1);
      g += '<path d="M' + n2(a0) + ' ' + n2(b0) + 'L' + n2(a1) + ' ' + n2(b1) + '" stroke="' + C.coatEdge + '" stroke-width="1" opacity=".75"/>';
    }
  } else if (kind === 'macho') {
    const pitch = Math.max(1.5, d * 0.15) * k, [xl] = map(-r, 0), [xr] = map(r, 0);
    for (let y = yTop + 2; y < yTip - 3; y += pitch) g += '<path d="M' + n2(xl) + ' ' + n2(y) + 'L' + n2(xr) + ' ' + n2(y + pitch * 0.5) + '" stroke="' + C.steelEdge + '" stroke-width=".8" opacity=".8"/>';
  } else if (face) {
    const teeth = Math.max(3, Math.min(8, Math.round(d / 12)));
    for (let i = 0; i < teeth; i++) {
      const x = -r + (2 * r) * (i + 0.5) / teeth, s = Math.min(6, 2 * r / teeth * 0.45);
      const [px, py] = map(x, 0);
      g += '<rect x="' + n2(px - s * k / 2) + '" y="' + n2(py - s * k) + '" width="' + n2(s * k) + '" height="' + n2(s * k) + '" fill="' + C.insert + '" stroke="#5c4a12" stroke-width=".6"/>';
    }
  }
  // Cotas: Ø de corte embaixo; Lc e comprimento do porta à direita; Ø do porta à esquerda (na porca)
  const [xl] = map(-r, 0), [xr] = map(r, 0), [xh] = map(Math.max(r, nutR, bt.flangeR), 0);
  const dimX = Math.max(xh, xr) + 12, [, yNut] = map(0, zb), [, yFl] = map(0, bt.zFlange);
  g += ext(xr + 2, yTip, dimX + 3, yTip) + ext(xr + 2, yTop, dimX + 3, yTop);
  g += dimV(dimX, yTop, yTip, 'Lc ' + fmt(Lc), 1);
  g += ext(map(nutR, 0)[0] + 2, yNut, dimX + 3, yNut) + ext(map(bt.flangeR, 0)[0] + 2, yFl, dimX + 3, yFl);
  g += dimV(dimX, yFl, yNut, 'Lp ' + fmt(Hl), 1);
  g += dimH(xl, xr, tipY + 12, 'Ø ' + fmt(D));
  const [nl] = map(-nutR, 0), yMidNut = map(0, zb + bt.ln * 0.7)[1];
  g += '<path d="M' + n2(nl - 2) + ' ' + n2(yMidNut) + 'H' + n2(left - 8) + '" stroke="' + C.dim + '" stroke-width="1"/><circle cx="' + n2(nl - 2) + '" cy="' + n2(yMidNut) + '" r="1.8" fill="' + C.dim + '"/>' +
    '<text x="' + n2(left - 11) + '" y="' + n2(yMidNut + 4) + '" fill="' + C.dim + '" font-size="12" text-anchor="end">Ø ' + fmt(Hd) + '</text>';
  const yCone = map(0, bt.zFlange + BT.flangeT + BT.taper * 0.5)[1];
  g += '<text x="' + n2(left - 11) + '" y="' + n2(yCone + 4) + '" fill="#6f8496" font-size="11" text-anchor="end">BT40 · ER</text>';
  return g;
}

// ---------- torno ----------
// Vista de cima do suporte (X para cima = raio, Z para a direita), ponta na origem, cabo cortado com linha de quebra.
// Pastilha, sede, grampo e parafuso desenhados como no catálogo; medidas ilustrativas (cabo 25×25, barra Ø16, pastilha 12,7).
const SHANK = 25, BAR = 16, CROP = 44, PCROP = 30; // bedame: só a lâmina (o cabo fica fora da vista)
function turningInsert() {
  const side = 12.7 / Math.sin(80 * Math.PI / 180), b = Math.PI / 4, h = 40 * Math.PI / 180;
  const a = [side * Math.cos(b + h), side * Math.sin(b + h)], c = [side * Math.cos(b - h), side * Math.sin(b - h)];
  return [[0, 0], c, [a[0] + c[0], a[1] + c[1]], a];
}
// Pastilha de rosca deitada (tipo 16ER/IR, lado 16,5 mm): triângulo de lados retos; cada canto é um dente de 60° com um
// recorte de cada lado. Dente ativo na origem, apontando para a peça (−X); centro em (THREAD_R, 0).
const THREAD_R = 9.53;
function threadInsert(scale = 1) {
  const R = THREAD_R * scale, c = [THREAD_R, 0], dirs = [Math.PI, Math.PI / 3, -Math.PI / 3];
  const corner = a => [c[0] + Math.cos(a) * R, c[1] + Math.sin(a) * R];
  const along = (a, d, w, perp) => [c[0] + Math.cos(a) * d + Math.cos(perp) * w, c[1] + Math.sin(a) * d + Math.sin(perp) * w];
  if (scale !== 1) return dirs.map(corner);
  const pts = [];
  dirs.forEach((a, i) => {
    const prev = corner(dirs[(i + 2) % 3]), next = corner(dirs[(i + 1) % 3]), cp = corner(a);
    const toward = (q, L) => { const dx = q[0] - cp[0], dz = q[1] - cp[1], n = Math.hypot(dx, dz); return [cp[0] + dx / n * L, cp[1] + dz / n * L]; };
    const side = q => { const px = a + Math.PI / 2, v = [Math.cos(px), Math.sin(px)]; return (q[0] - cp[0]) * v[0] + (q[1] - cp[1]) * v[1] > 0 ? px : px + Math.PI; };
    const wp = side(prev), wn = side(next);
    pts.push(toward(prev, 4.6), along(a, R - 3.5, 1.15, wp), along(a, R - 2.6, 1.5, wp), along(a, R - 0.12, 0.12, wp),
      along(a, R - 0.12, 0.12, wn), along(a, R - 2.6, 1.5, wn), along(a, R - 3.5, 1.15, wn), toward(next, 4.6));
  });
  return pts;
}
// Estrela do parafuso torx (centro x, z e raio em mm)
function torx(x, z, r) {
  const pts = [];
  for (let i = 0; i < 12; i++) { const a = i * Math.PI / 6, rr = i % 2 ? r * 0.62 : r; pts.push([x + Math.cos(a) * rr, z + Math.sin(a) * rr]); }
  return pts;
}
const rect = (x0, x1, z0, z1) => [[x0, z0], [x1, z0], [x1, z1], [x0, z1]];
// Superfície da rosca na peça: fundo (X = 0) em Z = k·passo, flancos a 60° e crista plana
function threadSurface(z0, z1, pitch, depth) {
  const run = depth / Math.tan(60 * Math.PI / 180), pts = [];
  for (let k = Math.floor(z0 / pitch) - 1; k * pitch <= z1 + pitch; k++) {
    const z = k * pitch;
    pts.push([0, z - 0.05], [0, z + 0.05], [depth, z + 0.05 + run], [depth, z + pitch - 0.05 - run]);
  }
  return pts.filter(p => p[1] >= z0 && p[1] <= z1);
}

/** Desenho do torno em mm: pastilha, corpo, detalhes (furos e parafusos) e a peça em volta da ponta. */
export function latheDrawing(kind, width) {
  const parting = PARTING_KINDS.includes(kind), thread = kind.startsWith('rosca');
  const inner = kind.endsWith('interna') || kind === 'bedame-interno';
  let insert, holders, circles = [], stars = [], shim = null, breakZ = false, part, caption, legend;
  if (parting) {
    const w = Math.max(0.5, has(width) ? +width : 3), th = Math.max(0.4, w - 2 * Math.min(0.2, w * 0.1)), z0 = -w / 2 - th / 2, z1 = z0 + th;
    insert = [[0, -w], [14, -w], [14, 0], [0, 0]];
    holders = [rect(1.5, PCROP, z0, z1)];
    part = [[-10, -24], [7, -24], [7, -w], [0, -w], [0, 0], [7, 0], [7, 24], [-10, 24]];
    caption = 'Bedame: lâmina com inserto, dentro do canal';
  } else if (thread) {
    insert = threadInsert();
    // Cabo 25×25 deitado, paralelo à peça (ao longo de Z), com a cabeça inclinada; a pastilha fica na ponta da cabeça
    // com o dente ativo para a peça
    holders = [[[4.2, -6.5], [4.2, 7], [9, 12], [9, CROP + 12], [34, CROP + 12], [34, 12], [16, -6.5]]];
    breakZ = true;
    shim = threadInsert(1.06);
    circles = [[THREAD_R, 0, 2.3]];
    stars = [torx(THREAD_R, 0, 1.25)];
    const surface = threadSurface(-16, CROP + 12, 3.6, 2.4);
    part = [[-10, -16], ...surface, [-10, CROP + 12]];
    caption = 'Rosca: pastilha de 3 dentes 60° na cabeça do suporte';
  } else {
    insert = turningInsert();
    holders = [[[2.0, 1.8], [24, 1.0], [CROP, 1.0], [CROP, 26], [24, 26], [2.4, 14.0]]];
    circles = [[7, 7, 2.6], [13.2, 13.2, 2.4], [13.2, 13.2, 1.0]];
    part = [[-10, -24], [2.5, -24], [2.5, -2.2], [0, 0], [0, 24], [-10, 24]];
    caption = 'Desbaste: pastilha rômbica 80° presa por grampo';
  }
  legend = parting ? 'ponta (canto do lado da face) · largura L ' + fmt(width) : thread ? 'ponta da rosca · perfil 60°' : null;
  let clamp = !parting && !thread ? [[5.4, 8.6], [8.6, 5.4], [14.8, 11.6], [11.6, 14.8]] : null;
  let bar = null;
  if (inner) {
    const flip = pts => pts.map(([x, z]) => [-x, z]);
    insert = flip(insert); part = flip(part); circles = circles.map(([x, z, r]) => [-x, z, r]); stars = stars.map(flip); shim = shim && flip(shim); clamp = clamp && flip(clamp);
    const reach = Math.max(...insert.map(p => -p[0])), c = -(reach * 0.45 + BAR / 2), zStart = parting ? -Math.max(0.5, has(width) ? +width : 3) / 2 : Math.min(3.5, Math.min(...insert.map(p => p[1])) + 2.5);
    holders = [rect(c - BAR / 2, c + BAR / 2, zStart, CROP)];
    bar = { c, zStart }; breakZ = false;
    if (parting) circles = [];
    caption = parting ? 'Bedame interno na barra Ø16' : thread ? 'Rosca interna: pastilha de 3 dentes na barra Ø16' : 'Barra interna Ø16 com pastilha 80°';
  }
  return { insert, holders, circles, stars, shim, breakZ, clamp, part, caption, legend, inner, bar };
}

function latheSvg(t, kind) {
  const d = latheDrawing(kind, t.InsertWidth);
  const all = d.insert.concat(...d.holders, d.part);
  const minZ = Math.min(...all.map(p => p[1])), maxZ = Math.max(...all.map(p => p[1]));
  const minX = Math.min(...all.map(p => p[0])), maxX = Math.max(...all.map(p => p[0]));
  const left = 14, right = W - 14, topY = 50, botY = H - 50;
  const k = Math.min(6, (right - left) / (maxZ - minZ), (botY - topY) / (maxX - minX));
  const ox = left + (right - left - (maxZ - minZ) * k) / 2 - minZ * k, oy = topY + (botY - topY - (maxX - minX) * k) / 2 + maxX * k;
  const S = ([x, z]) => [ox + z * k, oy - x * k];
  const pts = p => p.map(q => S(q).map(n2).join(',')).join(' ');
  const poly = (p, fill, edge, w = 1.2) => '<polygon points="' + pts(p) + '" fill="' + fill + '" stroke="' + edge + '" stroke-width="' + w + '" stroke-linejoin="round"/>';
  let g = '<defs><pattern id="hatch" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><rect width="6" height="6" fill="#1b2a38"/><path d="M0 0V6" stroke="#34506a" stroke-width="1.3"/></pattern>' +
    '<linearGradient id="ins" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#f4cf63"/><stop offset="1" stop-color="#c8962a"/></linearGradient>' +
    '<linearGradient id="stl" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#7d8f9f"/><stop offset=".5" stop-color="#9fb0bf"/><stop offset="1" stop-color="#6c7e8e"/></linearGradient></defs>';
  // Peça (material em corte) em volta da ponta
  g += poly(d.part, 'url(#hatch)', '#6f8ba5', 1.1);
  const [lx, ly] = S(d.inner ? [Math.max(...d.part.map(p => p[0])) - 2, minZ + 2] : [Math.min(...d.part.map(p => p[0])) + 2, minZ + 2]);
  g += '<text x="' + n2(lx) + '" y="' + n2(ly + (d.inner ? 10 : -3)) + '" fill="#7f97ad" font-size="11">' + (d.inner ? 'parede do furo' : 'peça') + '</text>';
  // Corpo do suporte (cabo ou barra), com linha de quebra no corte
  for (const h of d.holders) g += poly(h, 'url(#stl)', C.holderEdge);
  if (d.bar) {
    const [bx, by0] = S([d.bar.c + BAR / 2, CROP]), [, by1] = S([d.bar.c - BAR / 2, CROP]), m = (by0 + by1) / 2;
    g += '<path d="M' + n2(bx) + ' ' + n2(by0) + 'Q' + n2(bx + 6) + ' ' + n2((by0 + m) / 2) + ' ' + n2(bx) + ' ' + n2(m) + 'Q' + n2(bx - 6) + ' ' + n2((m + by1) / 2) + ' ' + n2(bx) + ' ' + n2(by1) + '" stroke="' + C.bg + '" stroke-width="3" fill="none"/>';
    const [, cy] = S([d.bar.c, 0]), [x0] = S([0, d.bar.zStart]), [x1] = S([0, CROP]);
    g += '<path d="M' + n2(x0 + 4) + ' ' + n2(cy) + 'H' + n2(x1 - 4) + '" stroke="#3f5163" stroke-dasharray="8 3 2 3" stroke-width=".9"/>';
  } else if (d.breakZ) {
    const zc = Math.max(...d.holders[0].map(p => p[1])), xs = d.holders[0].filter(p => p[1] === zc).map(p => p[0]);
    const [bx, by0] = S([Math.max(...xs), zc]), [, by1] = S([Math.min(...xs), zc]), m = (by0 + by1) / 2;
    g += '<path d="M' + n2(bx) + ' ' + n2(by0) + 'Q' + n2(bx + 6) + ' ' + n2((by0 + m) / 2) + ' ' + n2(bx) + ' ' + n2(m) + 'Q' + n2(bx - 6) + ' ' + n2((m + by1) / 2) + ' ' + n2(bx) + ' ' + n2(by1) + '" stroke="' + C.bg + '" stroke-width="3" fill="none"/>';
  } else {
    const crop = Math.max(...d.holders[0].map(p => p[0])), zs = d.holders[0].filter(p => p[0] === crop).map(p => p[1]), [x0, y] = S([crop, Math.min(...zs)]), [x1] = S([crop, Math.max(...zs)]), m = (x0 + x1) / 2;
    g += '<path d="M' + n2(x0) + ' ' + n2(y) + 'Q' + n2((x0 + m) / 2) + ' ' + n2(y - 6) + ' ' + n2(m) + ' ' + n2(y) + 'Q' + n2((m + x1) / 2) + ' ' + n2(y + 6) + ' ' + n2(x1) + ' ' + n2(y) + '" stroke="' + C.bg + '" stroke-width="3" fill="none"/>';
  }
  // Pastilha, grampo e parafusos
  if (d.shim) g += poly(d.shim, '#3a4652', '#7d8c99', 1);
  g += poly(d.insert, 'url(#ins)', '#fff0b3', 1.3);
  if (d.clamp) g += poly(d.clamp, '#59697a', '#c3d2de', 1);
  for (const [x, z, r] of d.circles) { const [cx, cy] = S([x, z]); g += '<circle cx="' + n2(cx) + '" cy="' + n2(cy) + '" r="' + n2(r * k) + '" fill="' + (r < 1.5 ? '#26323d' : '#4a5967') + '" stroke="#c3d2de" stroke-width=".9"/>'; }
  for (const st of d.stars) g += poly(st, '#1d252d', '#8796a3', 0.6);
  // Ponta e legenda (fora do desenho)
  const [tx, ty] = S([0, 0]);
  g += '<circle cx="' + n2(tx) + '" cy="' + n2(ty) + '" r="3.2" fill="' + C.err + '" stroke="#101b26" stroke-width="1"/>';
  const legend = d.legend || ('ponta' + (has(t.CornerRadius) ? ' · raio R ' + fmt(t.CornerRadius) : ' · raio vazio (0,4 na simulação)'));
  g += '<circle cx="16" cy="36" r="3.2" fill="' + C.err + '"/><text x="24" y="40" fill="' + C.dim + '" font-size="12">' + esc(legend) + '</text>';
  g += '<text x="' + (W - 12) + '" y="' + (H - 34) + '" fill="#6f8496" font-size="11" text-anchor="end">' + esc(d.caption) + ' · ilustração</text>';
  return g;
}

/** SVG completo do cadastro: título, desenho, cotas e a faixa da conferência da geometria. */
export function toolSvg(t, title) {
  let body = '<rect width="' + W + '" height="' + H + '" fill="' + C.bg + '"/>';
  if (!t) return body + '<text x="' + W / 2 + '" y="' + H / 2 + '" text-anchor="middle" fill="' + C.dim + '" font-size="13">Toque em + Adicionar para cadastrar</text>';
  body += '<text x="12" y="20" fill="#e6edf3" font-size="13" font-weight="600">' + esc(title) + '</text>';
  if (!t.Kind) return body + '<text x="' + W / 2 + '" y="' + H / 2 + '" text-anchor="middle" fill="' + C.dim + '" font-size="13">Escolha o tipo da ferramenta</text>';
  body += LATHE_KINDS.includes(t.Kind) ? latheSvg(t, t.Kind) : millSvg(t, t.Kind);
  const problem = checkTool(t);
  body += '<rect x="0" y="' + (H - 26) + '" width="' + W + '" height="26" fill="' + (problem ? '#3a1d1d' : '#14301f') + '"/>' +
    '<text x="12" y="' + (H - 9) + '" fill="' + (problem ? C.err : C.ok) + '" font-size="12.5" font-weight="600">' + (problem ? '✕ ' + esc(problem.message) : '✓ Geometria OK') + '</text>';
  return body;
}

export const VIEWBOX = '0 0 ' + W + ' ' + H;
