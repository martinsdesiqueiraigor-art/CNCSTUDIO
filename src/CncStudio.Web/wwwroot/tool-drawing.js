// WEB-FERR-DESENHO-01: desenho técnico da ferramenta no cadastro da web.
// Fresa: corte + porca ER + flange e cone BT40 com as mesmas proporções do 3D (SceneMeshes.BtHolder).
// Torno: os mesmos contornos do 3D (LatheToolShape): pastilha 80° no cabo 25×25, rosca 60°, bedame, barra interna.
// Nada suposto: medida vazia sai com "?" e contorno tracejado; as cotas ficam fora do desenho.

export const LATHE_KINDS = ['torno-externa', 'torno-interna', 'bedame', 'bedame-interno', 'rosca-externa', 'rosca-interna', 'bedame-face'];
export const PARTING_KINDS = ['bedame', 'bedame-interno', 'bedame-face'];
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
      if (!(Number.isFinite(t.CornerRadius) && t.CornerRadius >= 0 && t.CornerRadius <= t.InsertWidth / 2 + 1e-9))
        return { message: 'O raio do canto vai de 0 até metade da largura (' + fmt(t.InsertWidth / 2) + ' mm).', field: 'CornerRadius' };
      return null; // no bedame o limite do raio é só a largura
    }
    if (!(Number.isFinite(t.CornerRadius) && t.CornerRadius >= 0 && t.CornerRadius <= 5)) return { message: 'O raio da ponta vai de 0 até 5 mm.', field: 'CornerRadius' };
    // CODE-ROSCA-01: medidas do suporte de rosca digitadas (vazio = a da lista)
    for (const k of THREAD_FIELDS) if (t[k] !== undefined && t[k] !== null && !(Number.isFinite(t[k]) && t[k] > 0 && t[k] <= 1000))
      return { message: 'As medidas do suporte de rosca vão de 0 até 1000 mm.', field: k };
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
// WEB-FERR-ISO-01: pastilha pelo código ISO (forma e tamanho) e posição pelo estilo do suporte (ângulo de posição κ).
// Letra da forma → ângulo da ponta; os dois dígitos seguintes ≈ comprimento da aresta em mm (R: diâmetro).
const ISO_SHAPES = { C: 80, D: 55, K: 55, V: 35, S: 90, T: 60, W: 80, R: 0 };
export const ISO_NAMES = { C: 'rômbica 80°', D: 'rômbica 55°', K: 'paralelogramo 55°', V: 'rômbica 35°', S: 'quadrada 90°', T: 'triangular 60°', W: 'trigonal 80°', R: 'redonda' };
// Estilo do suporte (3ª letra, ex.: SDJCR → J) → ângulo de posição κ em graus
const HOLDER_KAPPA = { A: 90, B: 75, D: 45, E: 60, G: 90, H: 107.5, J: 93, K: 75, L: 95, M: 50, N: 63, Q: 107.5, R: 75, S: 45, T: 60, U: 93, V: 72.5, Y: 85 };
/** "DCMT11T308" → { shape, angle, edge, nose } ou null (código que não é de pastilha de torneamento). */
export function parseInsertIso(code) {
  // WEB-FERR-ISO-02: código curto das listas do cadastro (forma + tamanho, ex.: "D11"), igual ao Core
  const s = /^([CDKRSTVW])(\d{2})$/.exec(String(code || '').trim().toUpperCase());
  if (s) return +s[2] > 0 ? { code: s[0], short: true, shape: s[1], angle: ISO_SHAPES[s[1]], edge: +s[2], nose: null } : null;
  const m = /^([CDKRSTVW])([A-Z])([A-Z])([A-Z])(\d{2})([0-9T]\d)(\d{2})?/.exec(String(code || '').trim().toUpperCase());
  if (!m) return null;
  const edge = +m[5];
  if (!(edge > 0)) return null;
  return { code: m[0], shape: m[1], angle: ISO_SHAPES[m[1]], edge, nose: m[7] ? +m[7] / 10 : null };
}
/** "SDJCR2525M11", "S16Q-SCLCR09", "PCLNR" → { style, kappa } ou null. */
export function parseHolderCode(code) {
  // WEB-FERR-ISO-02: a lista do cadastro grava só o ângulo κ (ex.: "93", "107.5")
  const k = /^(\d{2,3}(?:[.,]\d)?)°?$/.exec(String(code || '').trim());
  if (k) { const kappa = +k[1].replace(',', '.'); return kappa >= 30 && kappa <= 120 ? { style: null, kappa, code: null } : null; }
  const m = /([A-Z])([CDKRSTVW])([ABDEGHJKLMNQRSTUVY])([A-Z])([RLN])/.exec(String(code || '').toUpperCase());
  return m ? { style: m[3], kappa: HOLDER_KAPPA[m[3]], code: m[0] } : null;
}
const u = deg => [Math.sin(deg * Math.PI / 180), Math.cos(deg * Math.PI / 180)]; // ângulo a partir de +Z girando para +X → [X, Z]
const addP = (a, b, k = 1) => [a[0] + b[0] * k, a[1] + b[1] * k];
function hull(points) {
  const p = points.map(q => [q[1], q[0]]).sort((a, b) => a[0] - b[0] || a[1] - b[1]); // trabalha em (Z, X)
  const cross = (o, a, b) => (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0]);
  const lo = [], up = [];
  for (const q of p) { while (lo.length >= 2 && cross(lo[lo.length - 2], lo[lo.length - 1], q) <= 0) lo.pop(); lo.push(q); }
  for (const q of p.slice().reverse()) { while (up.length >= 2 && cross(up[up.length - 2], up[up.length - 1], q) <= 0) up.pop(); up.push(q); }
  return lo.slice(0, -1).concat(up.slice(0, -1)).map(q => [q[1], q[0]]);
}
/** Pastilha (pontos [X, Z], ponta na origem) pela forma ISO e κ; sem suporte informado, a bissetriz fica a 45° como no 3D. */
function isoInsert(iso, kappa) {
  const a = iso.angle || 90, t1 = kappa ? 180 - kappa : 45 + a / 2, t2 = t1 - a, L = iso.edge;
  if (iso.shape === 'R') { const r = L / 2, c = [r, 0]; return { pts: Array.from({ length: 40 }, (_, i) => addP(c, u(i * 9 - 90 + 90), r)).map(q => [q[0], q[1]]), center: c, ic: L }; }
  if (iso.shape === 'T') { const pts = [[0, 0], addP([0, 0], u(t1), L), addP([0, 0], u(t2), L)]; return { pts, center: [(pts[1][0] + pts[2][0]) / 3, (pts[1][1] + pts[2][1]) / 3], ic: L / Math.sqrt(3) }; }
  if (iso.shape === 'W') {
    const sd = L, pts = [[0, 0]];
    let h = t1;
    for (let i = 0; i < 5; i++) { pts.push(addP(pts[pts.length - 1], u(h), sd)); h -= i % 2 === 0 ? 20 : 100; }
    const c = pts.reduce((m, q) => [m[0] + q[0] / pts.length, m[1] + q[1] / pts.length], [0, 0]);
    return { pts, center: c, ic: L * 1.46 };
  }
  const A = u(t1).map(v => v * L), B = u(t2).map(v => v * L), far = addP(A, B);
  return { pts: [[0, 0], B, far, A], center: [far[0] / 2, far[1] / 2], ic: L * Math.sin(a * Math.PI / 180) };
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
// CODE-BEDAME-RAIO-01: frente do bedame (aresta em X = 0, de Z 0 a w) com os dois cantos arredondados em r, do canto (r, 0) ao (r, w);
// a mesma conta do LatheToolShape.RoundedFront do Core (arco em passos de até 5°)
export function roundedFront(w, r) {
  r = Math.max(0, Math.min(+r || 0, w / 2));
  if (r < 1e-6) return [[0, 0], [0, w]];
  const n = 18, pts = [];
  for (let i = 0; i <= n; i++) { const a = (90 - 90 * i / n) * Math.PI / 180; pts.push([r - r * Math.cos(a), r - r * Math.sin(a)]); }
  for (let i = 0; i <= n; i++) { const a = (90 * i / n) * Math.PI / 180; pts.push([r - r * Math.cos(a), w - r + r * Math.sin(a)]); }
  return pts.filter((p, i, all) => i === 0 || Math.hypot(p[0] - all[i - 1][0], p[1] - all[i - 1][1]) > 1e-9);
}

export function latheDrawing(kind, width, isoCode, holderCode, cornerRadius = 0) {
  const parting = PARTING_KINDS.includes(kind), thread = kind.startsWith('rosca');
  const inner = kind.endsWith('interna') || kind === 'bedame-interno';
  let insert, holders, circles = [], part, caption, legend, isoCaption = null;
  if (kind === 'bedame-face') {
    // TORNO-BEDAME-FACE-01: lâmina paralela a Z, largura no raio, do X programado (aresta de maior Ø, na ponta) para dentro
    const w = Math.max(0.5, has(width) ? +width : 3), zs = PCROP + 6;
    const front = roundedFront(w, cornerRadius).map(([depth, along]) => [-along, depth]); // frente em Z = 0, de X 0 a −w
    insert = [...front.slice().reverse(), [0, 14], [-w, 14]];
    holders = [rect(-w, 0, 14, zs), rect(-w, CROP, zs, zs + SHANK)];
    part = [[-20, -14], [20, -14], [20, 6], [0, 6], ...front, [-w, 6], [-20, 6]]; // ponta no fundo do canal, 6 mm abaixo da face
    caption = 'Bedame de face: lâmina paralela ao eixo, dentro do canal na face';
  } else if (parting) {
    const w = Math.max(0.5, has(width) ? +width : 3), th = Math.max(0.4, w - 2 * Math.min(0.2, w * 0.1)), z0 = w / 2 - th / 2, z1 = z0 + th;
    // CODE-TORNO-02: o zero do bedame é o canto do lado da placa; o inserto vai de Z 0 a +L (para o lado da face)
    const front = roundedFront(w, cornerRadius);
    insert = [[14, 0], [14, w], ...front.slice().reverse()];
    holders = [rect(1.5, PCROP, z0, z1)];
    part = [[-10, -24], [7, -24], [7, 0], ...front, [7, w], [7, 24], [-10, 24]];
    caption = 'Bedame: lâmina com inserto, dentro do canal';
  } else if (thread) {
    // Referência aprovada (torno v2): pastilha triangular 60° deitada na ponta do cabo, com parafuso no centro
    insert = [[0, -0.2], [14.3, -8.4], [14.3, 8.4], [0, 0.2]];
    holders = [[[4.5, -1.4], [11.5, -6], [CROP, -6], [CROP, 19], [17, 19], [4.5, 1.4]]];
    circles = [[9.5, 0, 2.3], [9.5, 0, 1.0]];
    const surface = threadSurface(-24, 24, 4, 2.4);
    part = [[-10, -24], ...surface, [-10, 24]];
    caption = 'Rosca: pastilha triangular 60° deitada no suporte';
  } else if (parseInsertIso(isoCode)) {
    // Pastilha pelo código ISO; o suporte (cabo 25×25) fica atrás da pastilha, do lado +Z, com a cabeça envolvendo a sede
    const iso = parseInsertIso(isoCode), holder = parseHolderCode(holderCode), ins = isoInsert(iso, holder?.kappa);
    insert = ins.pts;
    // Cabeça: a sede envolve a pastilha atrás das arestas de corte (cantos de trás empurrados 3 mm para fora) e desce até o cabo
    const c0 = ins.center, out = (p, k) => { const d = Math.hypot(p[0] - c0[0], p[1] - c0[1]) || 1; return addP(p, [(p[0] - c0[0]) / d, (p[1] - c0[1]) / d], k); };
    const seat = insert.filter(p => Math.hypot(p[0], p[1]) > 1.5).map(p => out(p, Math.hypot(p[0], p[1]) > 0.75 * Math.max(...insert.map(q => Math.hypot(q[0], q[1]))) ? 3 : -0.8));
    const zMin = Math.max(0.8, Math.min(...insert.map(p => p[1])) + 1), xTop = Math.max(Math.max(...insert.map(p => p[0])) + 2, 18);
    holders = [hull([...seat, [xTop, zMin], [xTop, zMin + SHANK]]), rect(xTop - 0.5, CROP, zMin, zMin + SHANK)];
    circles = [[ins.center[0], ins.center[1], Math.max(1.6, ins.ic * 0.2)], [ins.center[0], ins.center[1], Math.max(0.7, ins.ic * 0.08)]];
    part = [[-10, -24], [2.5, -24], [2.5, -2.2], [0, 0], [0, 24], [-10, 24]];
    isoCaption = 'Pastilha ' + (iso.short ? iso.shape + ' ' + iso.edge + ' mm' : iso.code.slice(0, 4)) + ' ' + ISO_NAMES[iso.shape] + (holder ? ' · suporte ' + (holder.code ? holder.code + ' (κ ' + String(holder.kappa).replace('.', ',') + '°)' : 'κ ' + String(holder.kappa).replace('.', ',') + '°') : ' · suporte não informado'); caption = isoCaption;
  } else {
    insert = turningInsert();
    holders = [[[2.0, 1.8], [24, 1.0], [CROP, 1.0], [CROP, 26], [24, 26], [2.4, 14.0]]];
    circles = [[7, 7, 2.6], [13.2, 13.2, 2.4], [13.2, 13.2, 1.0]];
    part = [[-10, -24], [2.5, -24], [2.5, -2.2], [0, 0], [0, 24], [-10, 24]];
    caption = 'Desbaste: pastilha rômbica 80° presa por grampo';
  }
  const rr = +cornerRadius > 0 ? ' · R ' + fmt(cornerRadius) : '';
  legend = kind === 'bedame-face' ? (rr ? 'ponta teórica (maior Ø) · L ' + fmt(width) + rr : 'ponta (aresta de maior Ø) · largura L ' + fmt(width))
    : parting ? (rr ? 'ponta teórica (lado da placa) · L ' + fmt(width) + rr : 'ponta (canto do lado da placa) · largura L ' + fmt(width)) : thread ? 'ponta da rosca · perfil 60°' : null;
  let clamp = !parting && !thread && !isoCaption ? [[5.4, 8.6], [8.6, 5.4], [14.8, 11.6], [11.6, 14.8]] : null;
  let bar = null;
  if (inner) {
    const flip = pts => pts.map(([x, z]) => [-x, z]);
    insert = flip(insert); part = flip(part); circles = circles.map(([x, z, r]) => [-x, z, r]); clamp = clamp && flip(clamp);
    const reach = Math.max(...insert.map(p => -p[0])), c = -(reach * 0.45 + BAR / 2), zStart = parting ? Math.max(0.5, has(width) ? +width : 3) / 2 : Math.min(3.5, Math.min(...insert.map(p => p[1])) + 2.5);
    holders = [rect(c - BAR / 2, c + BAR / 2, zStart, CROP)];
    bar = { c, zStart };
    if (parting) circles = [];
    caption = parting ? 'Bedame interno na barra Ø16' : thread ? 'Rosca interna: pastilha 60° na barra Ø16' : isoCaption ? isoCaption.replace('Pastilha', 'Barra Ø16 · pastilha') : 'Barra interna Ø16 com pastilha 80°';
  }
  return { insert, holders, circles, clamp, part, caption, legend, inner, bar };
}

function latheSvg(t, kind) {
  if (kind === 'rosca-externa' || kind === 'rosca-interna') return threadSvg(t, kind === 'rosca-interna');
  const d = latheDrawing(kind, t.InsertWidth, t.IsoCode, t.HolderCode, PARTING_KINDS.includes(kind) ? t.CornerRadius : 0);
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
  } else {
    const hb = d.holders.reduce((a, b) => Math.max(...b.map(p => p[0])) > Math.max(...a.map(p => p[0])) ? b : a), crop = Math.max(...hb.map(p => p[0])), zs = hb.filter(p => p[0] === crop).map(p => p[1]), [x0, y] = S([crop, Math.min(...zs)]), [x1] = S([crop, Math.max(...zs)]), m = (x0 + x1) / 2;
    g += '<path d="M' + n2(x0) + ' ' + n2(y) + 'Q' + n2((x0 + m) / 2) + ' ' + n2(y - 6) + ' ' + n2(m) + ' ' + n2(y) + 'Q' + n2((m + x1) / 2) + ' ' + n2(y + 6) + ' ' + n2(x1) + ' ' + n2(y) + '" stroke="' + C.bg + '" stroke-width="3" fill="none"/>';
  }
  // Pastilha, grampo e parafusos
  g += poly(d.insert, 'url(#ins)', '#fff0b3', 1.3);
  if (d.clamp) g += poly(d.clamp, '#59697a', '#c3d2de', 1);
  for (const [x, z, r] of d.circles) { const [cx, cy] = S([x, z]); g += '<circle cx="' + n2(cx) + '" cy="' + n2(cy) + '" r="' + n2(r * k) + '" fill="' + (r < 1.5 ? '#26323d' : '#4a5967') + '" stroke="#c3d2de" stroke-width=".9"/>'; }
  // Ponta e legenda (fora do desenho)
  const [tx, ty] = S([0, 0]);
  g += '<circle cx="' + n2(tx) + '" cy="' + n2(ty) + '" r="3.2" fill="' + C.err + '" stroke="#101b26" stroke-width="1"/>';
  const isoNose = parseInsertIso(t.IsoCode)?.nose;
  const legend = d.legend || ('ponta' + (has(t.CornerRadius) ? ' · raio R ' + fmt(t.CornerRadius) : isoNose ? ' · raio vazio (0,4 na simulação; código ISO: R ' + fmt(isoNose) + ')' : ' · raio vazio (0,4 na simulação)'));
  g += '<circle cx="16" cy="36" r="3.2" fill="' + C.err + '"/><text x="24" y="40" fill="' + C.dim + '" font-size="12">' + esc(legend) + '</text>';
  g += '<text x="' + (W - 12) + '" y="' + (H - 34) + '" fill="#6f8496" font-size="11" text-anchor="end">' + esc(d.caption) + ' · ilustração</text>';
  return g;
}

/** SVG completo do cadastro: título, desenho, cotas e a faixa da conferência da geometria. */
export function toolSvg(t, title, problem = undefined) {
  let body = '<rect width="' + W + '" height="' + H + '" fill="' + C.bg + '"/>';
  if (!t) return body + '<text x="' + W / 2 + '" y="' + H / 2 + '" text-anchor="middle" fill="' + C.dim + '" font-size="13">Toque em + Adicionar para cadastrar</text>';
  body += '<text x="12" y="20" fill="#e6edf3" font-size="13" font-weight="600">' + esc(title) + '</text>';
  if (!t.Kind) return body + '<text x="' + W / 2 + '" y="' + H / 2 + '" text-anchor="middle" fill="' + C.dim + '" font-size="13">Escolha o tipo da ferramenta</text>';
  body += LATHE_KINDS.includes(t.Kind) ? latheSvg(t, t.Kind) : millSvg(t, t.Kind);
  if (problem === undefined) problem = checkTool(t);
  const warn = problem && problem.warn;
  body += '<rect x="0" y="' + (H - 26) + '" width="' + W + '" height="26" fill="' + (warn ? '#3a2f12' : problem ? '#3a1d1d' : '#14301f') + '"/>' +
    '<text x="12" y="' + (H - 9) + '" fill="' + (warn ? '#e3b341' : problem ? C.err : C.ok) + '" font-size="12.5" font-weight="600">' + (warn ? '! ' + esc(problem.message) : problem ? '✕ ' + esc(problem.message) : '✓ Geometria OK') + '</text>';
  return body;
}

export const VIEWBOX = '0 0 ' + W + ' ' + H;

// ---------- rosca (CODE-ROSCA-01) ----------
// Lista do cadastro: a mesma do Core (ThreadHolder.Catalog). Valores típicos de catálogo; no cadastro todos podem ser mudados.
export const THREAD_HOLDERS = [
  { code: 'SER2525M16', internal: false, insert: 16, ThreadShank: 25, ThreadL: 150, ThreadL1: 22, ThreadB: 32 },
  { code: 'SER2020K16', internal: false, insert: 16, ThreadShank: 20, ThreadL: 125, ThreadL1: 20, ThreadB: 25 },
  { code: 'SNR0010K11', internal: true, insert: 11, ThreadBarDiameter: 10, ThreadF: 7, ThreadL: 125, ThreadL1: 15, ThreadDmin: 13 },
  { code: 'SNR0016Q16', internal: true, insert: 16, ThreadBarDiameter: 16, ThreadF: 11, ThreadL: 180, ThreadL1: 25, ThreadDmin: 20 },
  { code: 'SNR0025S16', internal: true, insert: 16, ThreadBarDiameter: 25, ThreadF: 17, ThreadL: 250, ThreadL1: 32, ThreadDmin: 30 },
  { code: 'SNR0032T16', internal: true, insert: 16, ThreadBarDiameter: 32, ThreadF: 22, ThreadL: 300, ThreadL1: 40, ThreadDmin: 40 },
];
export const THREAD_FIELDS = ['ThreadShank', 'ThreadB', 'ThreadBarDiameter', 'ThreadF', 'ThreadL', 'ThreadL1', 'ThreadDmin'];
export const THREAD_EXT_FIELDS = [['ThreadShank', 'Cabo'], ['ThreadL', 'L'], ['ThreadL1', 'L1'], ['ThreadB', 'B']];
export const THREAD_INT_FIELDS = [['ThreadBarDiameter', 'Ød'], ['ThreadF', 'f'], ['ThreadL', 'L'], ['ThreadL1', 'L1'], ['ThreadDmin', 'Dmin']];
export const findThreadHolder = code => { const k = String(code || '').replace(/\s/g, '').toUpperCase(); return THREAD_HOLDERS.find(h => h.code === k) || null; };
export const threadInsertSize = code => { const m = /^(\d{2})[EN][RL]/.exec(String(code || '').replace(/\s/g, '').toUpperCase()); return m && [11, 16, 22, 27].includes(+m[1]) ? +m[1] : null; };
const threadEdge = size => ({ 11: 6.35, 22: 12.7, 27: 15.875 }[size] || 9.525) * Math.sqrt(3);

/** Suporte que o desenho usa: o da lista pelo código (sem código, o desenho padrão), com as medidas digitadas por cima. */
export function threadHolderOf(t, internal) {
  const listed = findThreadHolder(t.HolderCode);
  const base = listed && listed.internal === internal ? listed : findThreadHolder(internal ? 'SNR0016Q16' : 'SER2525M16');
  const h = { ...base, standard: !(listed && listed.internal === internal) };
  for (const k of THREAD_FIELDS) if (Number.isFinite(t[k]) && t[k] > 0) h[k] = t[k];
  const size = threadInsertSize(t.IsoCode); if (size) h.insert = size;
  return h;
}

function threadSvg(t, internal) {
  const h = threadHolderOf(t, internal), edge = threadEdge(h.insert);
  const ER = internal ? 'NR' : 'ER';
  let g = '<defs><pattern id="hatch" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><rect width="6" height="6" fill="#1b2a38"/><path d="M0 0V6" stroke="#34506a" stroke-width="1.3"/></pattern>' +
    '<linearGradient id="tst" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#b9c6d1"/><stop offset=".45" stop-color="#93a3b1"/><stop offset="1" stop-color="#66788a"/></linearGradient>' +
    '<linearGradient id="tcy" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#6d7e8e"/><stop offset=".3" stop-color="#c8d3dc"/><stop offset=".55" stop-color="#9aabb9"/><stop offset="1" stop-color="#55677a"/></linearGradient>' +
    '<linearGradient id="tgo" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#ffe08a"/><stop offset=".6" stop-color="#e4b33f"/><stop offset="1" stop-color="#b9861e"/></linearGradient>' +
    '<marker id="tar" viewBox="0 0 10 10" refX="5" refY="5" markerWidth="6" markerHeight="6" orient="auto-start-reverse"><path d="M0 1L10 5L0 9z" fill="' + C.dim + '"/></marker></defs>';
  // vistas como o catálogo: eixo da ferramenta na horizontal, ponta à esquerda; u ao longo da ferramenta, w para o lado (espelhado: flip)
  const view = (k, ox, oy, flip) => ({ k, S: ([u, w]) => [ox + u * k, oy + (flip ? w : -w) * k] });
  const P = (v, p, fill, stroke, w = 1) => '<polygon points="' + p.map(q => v.S(q).map(n2).join(',')).join(' ') + '" fill="' + fill + '" stroke="' + stroke + '" stroke-width="' + w + '" stroke-linejoin="round"/>';
  const Ci = (v, c, r, fill, stroke) => { const [x, y] = v.S(c); return '<circle cx="' + n2(x) + '" cy="' + n2(y) + '" r="' + n2(r * v.k) + '" fill="' + fill + '" stroke="' + stroke + '" stroke-width=".8"/>'; };
  const Li = (v, a, b, c, w, dash) => { const [x1, y1] = v.S(a), [x2, y2] = v.S(b); return '<line x1="' + n2(x1) + '" y1="' + n2(y1) + '" x2="' + n2(x2) + '" y2="' + n2(y2) + '" stroke="' + c + '" stroke-width="' + w + '"' + (dash ? ' stroke-dasharray="' + dash + '"' : '') + '/>'; };
  const Tx = (v, p, s, a = 'middle', c = '#9fb6cc') => { const [x, y] = v.S(p); return '<text x="' + n2(x) + '" y="' + n2(y) + '" fill="' + c + '" font-size="10" text-anchor="' + a + '">' + esc(s) + '</text>'; };
  const Dm = (v, a, b, label, off) => {
    const [x1, y1] = v.S(a), [x2, y2] = v.S(b), L = Math.hypot(x2 - x1, y2 - y1) || 1, nx = -(y2 - y1) / L * off, ny = (x2 - x1) / L * off;
    const ang = Math.atan2(y2 - y1, x2 - x1) * 180 / Math.PI, rot = ang > 90 || ang < -90 ? ang + 180 : ang, mx = (x1 + x2) / 2 + nx, my = (y1 + y2) / 2 + ny;
    return '<g stroke="' + C.dim + '" stroke-width=".8" fill="none"><line x1="' + n2(x1) + '" y1="' + n2(y1) + '" x2="' + n2(x1 + nx * 1.15) + '" y2="' + n2(y1 + ny * 1.15) + '" stroke-dasharray="2 2"/><line x1="' + n2(x2) + '" y1="' + n2(y2) + '" x2="' + n2(x2 + nx * 1.15) + '" y2="' + n2(y2 + ny * 1.15) + '" stroke-dasharray="2 2"/>' +
      '<line x1="' + n2(x1 + nx) + '" y1="' + n2(y1 + ny) + '" x2="' + n2(x2 + nx) + '" y2="' + n2(y2 + ny) + '" marker-start="url(#tar)" marker-end="url(#tar)"/></g>' +
      '<text x="' + n2(mx) + '" y="' + n2(my - 3) + '" fill="' + C.dim + '" font-size="10" font-weight="600" text-anchor="middle" transform="rotate(' + n2(rot) + ' ' + n2(mx) + ' ' + n2(my) + ')" paint-order="stroke" stroke="' + C.bg + '" stroke-width="3">' + esc(label) + '</text>';
  };
  const screw = (v, c, r) => Ci(v, c, r, '#59636e', '#1d2329') + Ci(v, c, r * 0.55, '#2a3138', '#161b20');
  const R = d => [Math.cos(d * Math.PI / 180), Math.sin(d * Math.PI / 180)];
  // pastilha laydown com dente 60° na ponta (bissetriz "dir"), lados saindo do canto atrás do dente em ea e eb (mesma regra do Core)
  const insert = (v, tip, dir, ea, eb) => {
    const [bx, by] = R(dir + 180), tooth = 1.5, half = tooth * Math.tan(Math.PI / 6), n = [-by, bx];
    const A = [tip[0] + bx * tooth, tip[1] + by * tooth], B = [A[0] + R(ea)[0] * edge, A[1] + R(ea)[1] * edge], Cc = [A[0] + R(eb)[0] * edge, A[1] + R(eb)[1] * edge];
    const cen = [(A[0] + B[0] + Cc[0]) / 3, (A[1] + B[1] + Cc[1]) / 3], lerp = (a, b, s) => [a[0] + (b[0] - a[0]) * s, a[1] + (b[1] - a[1]) * s];
    const sideB = (B[0] - A[0]) * n[0] + (B[1] - A[1]) * n[1] > 0, fa = [A[0] + n[0] * half, A[1] + n[1] * half], fb = [A[0] - n[0] * half, A[1] - n[1] * half];
    const pts = [tip, sideB ? fa : fb, lerp(B, A, 1 / edge), lerp(B, Cc, 1 / edge), lerp(Cc, B, 1 / edge), lerp(Cc, A, 1 / edge), sideB ? fb : fa];
    return { g: P(v, pts, 'url(#tgo)', '#6b4e10', 1.1) + P(v, [A, B, Cc].map(c => lerp(cen, c, 0.6)), 'none', '#a8801f', 0.8) + screw(v, cen, edge * 0.14), A, B, C: Cc, cen };
  };
  const crop = (v, a, b) => { const [x1, y1] = v.S(a), [x2, y2] = v.S(b); return '<line x1="' + n2(x1) + '" y1="' + n2(y1) + '" x2="' + n2(x2) + '" y2="' + n2(y2) + '" stroke="' + C.bg + '" stroke-width="4"/>'; };
  if (!internal) {
    const S0 = h.ThreadShank, B = h.ThreadB, L1 = h.ThreadL1, step = L1 + 1.5, end = step + 8, top = S0 * 1.15;
    // vista de cima à esquerda e de lado à direita, lado a lado
    const k = Math.min(318 / (2 * (end + 4) + 12), 170 / Math.max(B, top + 2)), ox = 22, oy = 62 + (170 - B * k) / 2;
    const v = view(k, ox, oy, true);
    g += P(v, [[step, B - S0], [end, B - S0], [end, B], [step, B]], 'url(#tst)', '#2b333c') + crop(v, [end, B - S0], [end, B]);
    g += P(v, [[2.6, 0.4], [L1, 0.4], [step, B - S0], [step, B], [9.5, B], [2.6, B - 7]], 'url(#tst)', '#2b333c');
    const ins = insert(v, [0, 0], 180, 0, 60);
    g += P(v, [ins.A, ins.B, ins.C].map(c => [ins.cen[0] + (c[0] - ins.cen[0]) * 1.08 + 0.3, ins.cen[1] + (c[1] - ins.cen[1]) * 1.08 + 0.4]), '#2c343c', '#1d2329', 0.8) + ins.g;
    g += Ci(v, [ins.C[0] - 1.6, ins.C[1] + 2.6], 1.6, '#59636e', '#1d2329') + Ci(v, [0, 0], 3.2 / k, C.err, C.bg);
    g += Dm(v, [0, B], [L1, B], 'L1 ' + fmt(L1), -10) + Dm(v, [0, 0], [0, B], 'B ' + fmt(B), -12) + Dm(v, [end, B - S0], [end, B], fmt(S0), 10) + Tx(v, [end, B + 6], 'L ' + fmt(h.ThreadL) + ' →', 'end', '#c9d5df');
    // vista de lado: altura do cabo, assento a 10°, face de cima da pastilha na altura do centro
    const sv = view(k, ox + (end + 14) * k, oy + B * k, false), q = S0 / 25, tan = Math.tan(10 * Math.PI / 180), c0 = S0 - 0.7;
    g += P(sv, [[step, 0], [end, 0], [end, S0], [step, S0]], 'url(#tst)', '#2b333c') + crop(sv, [end, 0], [end, S0]);
    g += P(sv, [[6.5, 0], [step, 0], [step, S0], [step - 1.5, S0 + 3.8 * q], [step - 6, S0 + 2.6 * q], [step - 6.3, c0 - 0.6], [3.6, c0 - 3], [1.8, 15 * q]], 'url(#tst)', '#2b333c');
    g += P(sv, [[1.3, c0 - 3.9], [16.8, c0 - 1.2], [16.6, c0], [1.1, c0 - 2.7]], '#2c343c', '#1d2329', 0.8);
    g += P(sv, [[0, c0], [16.2, c0 + 16.2 * tan], [15.9, c0 + 16.2 * tan - 3.5], [0.6, c0 - 2.6]], 'url(#tgo)', '#6b4e10', 1.1);
    g += screw(sv, [13.2, c0 - 8.5 * q], 3 * q);
    g += Ci(sv, [0, c0], 3.2 / k, C.err, C.bg) + Li(sv, [-3, c0], [end + 2, c0], '#c9d5df', 0.7, '8 3 2 3') + Tx(sv, [end + 1, c0 + 1.5], 'centro', 'end') + Tx(v, [end / 2, -4], 'de cima') + Tx(sv, [end / 2, -5], 'de lado');
    g += Dm(sv, [0, 0], [0, S0], fmt(S0), 12) + Tx(sv, [step - 4, S0 + 5], '10°', 'start', '#f4cf63');
  } else {
    const f = h.ThreadF, r = h.ThreadBarDiameter / 2, dmin = h.ThreadDmin, L1 = h.ThreadL1, lo = -f, up = -f + dmin, end = L1 + 18;
    const k = Math.min(318 / (end + 16), 196 / (Math.max(dmin, 2 * r) + 16)), ox = 28 + 14 * k, oy = 150 - (lo + up) / 2 * k;
    const v = view(k, ox, oy, true);
    const teeth = (w0, s) => { const o = []; for (let u = -12; u <= Math.min(15, L1); u += 2.5) o.push([u, w0], [u + 0.4, w0], [u + 1.25, w0 + s * 1.5], [u + 1.65, w0 + s * 1.5]); return o; };
    g += P(v, [[-14, lo - 5], [end, lo - 5], [end, lo + 1.5], [Math.min(15, L1) + 2, lo + 1.5], ...teeth(lo, 1).reverse(), [-12, lo + 1.5], [-14, lo + 1.5]], 'url(#hatch)', '#6f8ba5');
    g += P(v, [[-14, up + 5], [end, up + 5], [end, up - 1.5], [Math.min(15, L1) + 2, up - 1.5], ...teeth(up, -1).reverse(), [-12, up - 1.5], [-14, up - 1.5]], 'url(#hatch)', '#6f8ba5');
    g += P(v, [[L1, -r], [end, -r], [end, r], [L1, r]], 'url(#tcy)', '#2b333c') + crop(v, [end, -r], [end, r]);
    g += P(v, [[0.6, -r + 0.6], [1.2, -r], [L1, -r], [L1, r], [0.6, r]], 'url(#tcy)', '#2b333c');
    const fl = []; for (let i = 0; i <= 18; i++) { const a = -Math.PI / 2 + i * Math.PI / 18; fl.push([L1 - 8 + Math.cos(a) * 7, -0.5 - r * 0.8 + (Math.sin(a) + 1) * r * 0.8]); }
    g += P(v, [[0.6, -r + 0.6], [0.6, r - 0.2], [L1 - 8, r - 0.2], ...fl.slice().reverse().filter(p => p[1] < r - 0.2 && p[1] > -r + 0.6), [L1 - 8, -r + 0.6]], '#a8b7c4', '#2b333c', 0.8);
    g += Li(v, [-14, 0], [end + 2, 0], '#c9d5df', 0.7, '8 3 2 3');
    const ins = insert(v, [2.2, -f], -90, 90, 30); g += ins.g + Ci(v, [ins.C[0] + 2.4, ins.C[1] + 0.4], 1.4, '#59636e', '#1d2329') + Ci(v, [2.2, -f], 3.2 / k, C.err, C.bg);
    g += Dm(v, [end - 12, 0], [end - 12, -f], 'f ' + fmt(f), 10) + Dm(v, [end - 3, -r], [end - 3, r], 'Ød ' + fmt(2 * r), 10) + Dm(v, [0.6, r + 3], [L1, r + 3], 'L1 ' + fmt(L1), 6) + Dm(v, [-12, lo], [-12, up], 'Dmin ' + fmt(dmin), 10);
    g += Tx(v, [end - 1, r + 2], 'L ' + fmt(h.ThreadL) + ' →', 'end', '#c9d5df');
  }
  // ponta do dente, legenda e legenda de baixo (fora do desenho)
  const code = h.standard ? 'suporte não informado: desenho ' + h.code : h.code;
  g += '<circle cx="16" cy="36" r="3.2" fill="' + C.err + '"/><text x="24" y="40" fill="' + C.dim + '" font-size="12">' + esc('ponta do dente 60° · pastilha ' + h.insert + ER + ' · ' + code) + '</text>';
  g += '<text x="' + (W - 12) + '" y="' + (H - 34) + '" fill="#6f8496" font-size="11" text-anchor="end">' + esc(internal ? 'Barra no furo mínimo (Dmin), furo em corte' : 'Vista de cima e de lado') + ' · ilustração</text>';
  return g;
}
