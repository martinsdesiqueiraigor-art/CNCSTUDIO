// Motor 3D da simulação (Fase 1): three.js desenha a cena que o Core descreve (SimulationScene).
// O C# manda malhas prontas (posições, normais, cores, índices), linhas e a câmera; aqui só se desenha
// e se trata o gesto de girar, aproximar e deslocar. Carregado só quando a vista 3D é aberta.
import * as THREE from './lib/three/three.module.min.js';

const views = new Map();   // id da vista → estado
let nextId = 1;

// O fundo é um degradê (CSS no div); as cores vêm do Core (SceneBackground), um só lugar para o desktop e a web.

/** Cria uma vista 3D dentro de um div novo (o Avalonia posiciona o div). Devolve o div. */
export function create() {
  const id = nextId++;
  const host = document.createElement('div');
  host.style.cssText = 'width:100%;height:100%;position:relative;overflow:hidden;touch-action:none;background:linear-gradient(to bottom,#273142,#0a0e14)';
  host.dataset.scene3d = String(id);

  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, powerPreference: 'high-performance' });
  renderer.setClearColor(0x000000, 0); // transparente: aparece o degradê do div
  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
  renderer.domElement.style.cssText = 'display:block;width:100%;height:100%';
  host.appendChild(renderer.domElement);

  const scene = new THREE.Scene();
  scene.add(new THREE.HemisphereLight(0xffffff, 0x6a7482, 1.05));
  const sun = new THREE.DirectionalLight(0xffffff, 0.95);
  scene.add(sun);
  scene.add(sun.target);

  const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 10000);
  camera.up.set(0, 0, 1);
  // VISTA-ORTO-01: Topo, Frente e Lado sem perspectiva (como um 2D com material); só a ISO usa a câmera de cima
  const ocam = new THREE.OrthographicCamera(-1, 1, 1, -1, 0.1, 10000);
  ocam.up.set(0, 0, 1);

  // Grupo que gira junto com a mesa (material, fixações e percurso); a ferramenta fica fora dele
  const part = new THREE.Group();
  part.matrixAutoUpdate = false;
  scene.add(part);

  const v = {
    id, host, renderer, scene, camera, ocam, ortho: false, sun, part,
    objects: new Map(), lines: new Map(),
    orbit: { tx: 0, ty: 0, tz: 0, distance: 200, az: 35, el: 30 },
    materialOpacity: 1,
    dirty: true, raf: 0, frames: 0, fps: 0, fpsClock: performance.now(),
  };
  views.set(id, v);

  // Tamanho: acompanha o div (o Avalonia muda ao redimensionar a janela ou girar o celular)
  v.resize = new ResizeObserver(() => resize(v));
  v.resize.observe(host);
  attachGestures(v);
  requestRender(v);
  return host;
}

function viewOf(host) {
  return views.get(Number(host?.dataset?.scene3d));
}

function resize(v) {
  const w = Math.max(1, v.host.clientWidth), h = Math.max(1, v.host.clientHeight);
  v.renderer.setSize(w, h, false);
  if (v.bar) layoutBar(v);
  layoutTools(v);
  v.camera.aspect = w / h;
  v.camera.updateProjectionMatrix();
  requestRender(v);
}

function requestRender(v) {
  v.dirty = true;
  if (!v.raf) v.raf = requestAnimationFrame(() => draw(v));
}

// Desenha só quando algo mudou (economiza bateria no celular)
function draw(v) {
  v.raf = 0;
  if (!v.dirty || !views.has(v.id)) return;
  v.dirty = false;
  applyOrbit(v);
  v.renderer.render(v.scene, activeCamera(v));
  if (v.dims) placeDimLabels(v);
  v.frames++;
  const now = performance.now();
  if (now - v.fpsClock >= 1000) { v.fps = v.frames * 1000 / (now - v.fpsClock); v.frames = 0; v.fpsClock = now; }
}

// Mesma convenção do Core (SceneCamera): Z para cima, azimute a partir de −Y girando para +X
function applyOrbit(v) {
  const o = v.orbit;
  const az = o.az * Math.PI / 180, el = Math.max(-89.9, Math.min(89.9, o.el)) * Math.PI / 180;
  const dx = Math.sin(az) * Math.cos(el), dy = -Math.cos(az) * Math.cos(el), dz = Math.sin(el);
  v.camera.position.set(o.tx + dx * o.distance, o.ty + dy * o.distance, o.tz + dz * o.distance);
  v.camera.near = o.distance / 100;
  v.camera.far = o.distance * 20;
  v.camera.updateProjectionMatrix();
  v.camera.lookAt(o.tx, o.ty, o.tz);
  if (v.ortho) {
    // Mesmo enquadramento da perspectiva no plano do alvo: meia altura = distância × tan(abertura/2).
    // A câmera fica bem atrás, para nada da peça ou da placa ficar fora do near/far ao aproximar.
    const half = o.distance * Math.tan(v.camera.fov * Math.PI / 360);
    const aspect = Math.max(1, v.host.clientWidth) / Math.max(1, v.host.clientHeight);
    // Atrás o bastante para a peça inteira (distância do último enquadramento), mesmo com muito zoom
    const back = Math.max(o.distance, v.fitDistance || 0) * 4;
    const c = v.ocam;
    c.left = -half * aspect; c.right = half * aspect; c.top = half; c.bottom = -half;
    c.position.set(o.tx + dx * back, o.ty + dy * back, o.tz + dz * back);
    c.near = o.distance / 100;
    c.far = back * 2 + o.distance * 20;
    c.updateProjectionMatrix();
    c.lookAt(o.tx, o.ty, o.tz);
  }
  // Luz principal vem de cima, por trás do ombro de quem olha
  v.sun.position.set(o.tx + (dx * 0.6 - dy * 0.5) * o.distance, o.ty + (dy * 0.6 + dx * 0.5) * o.distance, o.tz + o.distance);
  v.sun.target.position.set(o.tx, o.ty, o.tz);
}

const activeCamera = v => (v.ortho ? v.ocam : v.camera);

// ── Gestos: um dedo / botão esquerdo gira (só na ISO; nas vistas planas desloca); dois dedos aproximam e deslocam; roda aproxima;
//    botão direito ou do meio desloca ──
function attachGestures(v) {
  const el = v.renderer.domElement;
  const pointers = new Map();
  let last = null;

  const pan = (dx, dy) => {
    const o = v.orbit;
    const scale = 2 * o.distance * Math.tan(v.camera.fov * Math.PI / 360) / Math.max(1, v.host.clientHeight);
    const az = o.az * Math.PI / 180, elv = o.el * Math.PI / 180;
    // Eixos da tela no mundo (direita e cima)
    const right = [Math.cos(az), Math.sin(az), 0];
    const up = [-Math.sin(az) * Math.sin(elv), Math.cos(az) * Math.sin(elv), Math.cos(elv)];
    o.tx += (-dx * right[0] + dy * up[0]) * scale;
    o.ty += (-dx * right[1] + dy * up[1]) * scale;
    o.tz += (-dx * right[2] + dy * up[2]) * scale;
  };

  // Os eventos param aqui: o Avalonia (que envolve este div) capturaria o ponteiro para ele
  el.addEventListener('pointerdown', e => {
    e.stopPropagation();
    el.setPointerCapture(e.pointerId);
    pointers.set(e.pointerId, { x: e.clientX, y: e.clientY, button: e.button });
    last = snapshot();
  });
  el.addEventListener('pointermove', e => {
    e.stopPropagation();
    if (!pointers.has(e.pointerId)) return;
    pointers.set(e.pointerId, { ...pointers.get(e.pointerId), x: e.clientX, y: e.clientY });
    const now = snapshot();
    if (!last || now.count !== last.count) { last = now; return; }
    const o = v.orbit;
    if (now.count === 1) {
      const dx = now.x - last.x, dy = now.y - last.y;
      if (!v.ortho && (now.button === 0 && e.pointerType !== 'mouse' || e.buttons === 1)) {
        o.az = ((o.az - dx * 0.4) % 360 + 360) % 360;
        o.el = Math.max(-89.9, Math.min(89.9, o.el + dy * 0.4));
      } else {
        pan(dx, dy);
      }
    } else if (now.count >= 2) {
      if (last.spread > 0 && now.spread > 0) o.distance = clampDistance(o.distance * last.spread / now.spread);
      pan(now.x - last.x, now.y - last.y);
    }
    last = now;
    requestRender(v);
  });
  const end = e => { e.stopPropagation(); pointers.delete(e.pointerId); last = snapshot(); };
  el.addEventListener('pointerup', end);
  el.addEventListener('pointercancel', end);
  el.addEventListener('contextmenu', e => e.preventDefault());
  el.addEventListener('wheel', e => {
    e.preventDefault();
    e.stopPropagation();
    v.orbit.distance = clampDistance(v.orbit.distance * Math.pow(1.0015, e.deltaY));
    requestRender(v);
  }, { passive: false });

  function snapshot() {
    const list = [...pointers.values()];
    if (list.length === 0) return null;
    const x = list.reduce((s, p) => s + p.x, 0) / list.length;
    const y = list.reduce((s, p) => s + p.y, 0) / list.length;
    const spread = list.length >= 2 ? Math.hypot(list[0].x - list[1].x, list[0].y - list[1].y) : 0;
    return { count: list.length, x, y, spread, button: list[0].button };
  }
}

function clampDistance(d) { return Math.max(0.01, Math.min(1e7, d)); }

// ── Conteúdo ──

const toF32 = v => { const b = v.slice(); return new Float32Array(b.buffer, b.byteOffset, b.byteLength / 4); };
const toU32 = v => { const b = v.slice(); return new Uint32Array(b.buffer, b.byteOffset, b.byteLength / 4); };

// Material por papel: peça (material) fosca e uniforme, ferramenta com um pouco de brilho metálico,
// fixações foscas. O aspecto limpo vem da luz suave e das arestas marcadas, não do brilho.
function materialFor(role, opacity) {
  const matte = isMatter(role);
  const tool = role === 'Tool';
  const material = new THREE.MeshStandardMaterial({
    vertexColors: true,
    metalness: matte ? 0.0 : tool ? 0.45 : 0.1,
    roughness: matte ? 0.88 : tool ? 0.38 : 0.7,
    polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1,
  });
  if (matte) applyOpacity(material, opacity);
  return material;
}

const isMatter = role => role === 'Material' || role === 'Section';

// Material transparente: a peça fica translúcida (sem escrever a profundidade) e a ferramenta aparece por dentro
function applyOpacity(material, opacity) {
  material.transparent = opacity < 1;
  material.opacity = opacity;
  material.depthWrite = opacity >= 1;
  material.needsUpdate = true;
}

/** Opacidade do material e da face de corte (1 = sólido). Vem do Core (SceneSnapshot.MaterialOpacity). */
export function setMaterialOpacity(host, opacity) {
  const v = viewOf(host);
  if (!v) return;
  v.materialOpacity = opacity;
  for (const entry of v.objects.values()) {
    if (isMatter(entry.role)) {
      applyOpacity(entry.mesh.material, opacity);
      entry.mesh.renderOrder = opacity < 1 ? 5 : 0; // translúcido depois dos opacos
    }
  }
  requestRender(v);
}

/** Cria ou troca a malha "id". Bytes de Float32 (posições, normais, cores 0–1) e Uint32 (índices). */
export function setMesh(host, id, role, positions, normals, colors, indices) {
  const v = viewOf(host);
  if (!v) return;
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(toF32(positions), 3));
  geometry.setAttribute('normal', new THREE.BufferAttribute(toF32(normals), 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(toF32(colors), 3));
  geometry.setIndex(new THREE.BufferAttribute(toU32(indices), 1));
  geometry.computeBoundingSphere();

  let entry = v.objects.get(id);
  if (entry) {
    entry.mesh.geometry.dispose();
    entry.mesh.geometry = geometry;
  } else {
    const mesh = new THREE.Mesh(geometry, materialFor(role, v.materialOpacity));
    if (isMatter(role) && v.materialOpacity < 1) mesh.renderOrder = 5;
    parentFor(v, role).add(mesh);
    entry = { mesh, role, edges: null };
    v.objects.set(id, entry);
  }
  requestRender(v);
}

const PART_ROLES = new Set(['Material', 'Section', 'Fixture', 'FixtureJaw', 'FeedPath', 'RapidPath', 'RapidInMaterial', 'CurrentPath']);
const parentFor = (v, role) => (PART_ROLES.has(role) ? v.part : v.scene);

/** Posição da mesa: matriz 4x4 (16 floats, colunas) que gira a peça e o percurso; a ferramenta não gira. */
export function setPartMatrix(host, bytes) {
  const v = viewOf(host);
  if (!v) return;
  v.part.matrix.fromArray(toF32(bytes));
  v.part.matrixWorldNeedsUpdate = true;
  requestRender(v);
}

/** Arestas marcadas da malha "id" (o Core calcula: alto e pé das paredes do corte, quinas vivas das peças). */
export function setEdges(host, id, positions, color) {
  const v = viewOf(host);
  const entry = v?.objects.get(id);
  if (!entry) return;
  const array = toF32(positions);
  if (array.length === 0) {
    if (entry.edges) { entry.edges.geometry.dispose(); entry.edges.material.dispose(); entry.mesh.remove(entry.edges); entry.edges = null; }
    requestRender(v);
    return;
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(array, 3));
  if (entry.edges) {
    entry.edges.geometry.dispose();
    entry.edges.geometry = geometry;
  } else {
    // Traço fino e discreto por cima da superfície (a malha recua um pouco por polygonOffset)
    entry.edges = new THREE.LineSegments(geometry, new THREE.LineBasicMaterial({ color, transparent: true, opacity: 0.55 }));
    entry.mesh.add(entry.edges);
  }
  requestRender(v);
}

/** Desloca a malha "id" (a ferramenta anda) e mostra ou esconde. */
export function placeMesh(host, id, x, y, z, visible) {
  const v = viewOf(host);
  const entry = v?.objects.get(id);
  if (!entry) return;
  entry.mesh.position.set(x, y, z);
  entry.mesh.visible = visible;
  requestRender(v);
}

export function removeMesh(host, id) {
  const v = viewOf(host);
  const entry = v?.objects.get(id);
  if (!entry) return;
  entry.mesh.parent?.remove(entry.mesh);
  entry.mesh.geometry.dispose();
  entry.mesh.material.dispose();
  entry.edges?.geometry.dispose();
  entry.edges?.material.dispose();
  v.objects.delete(id);
  requestRender(v);
}

/** Linhas de um papel (trajetória, rápidos, rápidos no material): pares de pontos em Float32. */
export function setLines(host, role, positions, color, visible, onTop) {
  const v = viewOf(host);
  if (!v) return;
  let line = v.lines.get(role);
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(toF32(positions), 3));
  if (line) {
    line.geometry.dispose();
    line.geometry = geometry;
    line.material.color.setHex(color);
  } else {
    line = new THREE.LineSegments(geometry, new THREE.LineBasicMaterial({ color, depthTest: !onTop, transparent: onTop }));
    line.renderOrder = onTop ? 10 : 0;
    parentFor(v, role).add(line);
    v.lines.set(role, line);
  }
  line.visible = visible;
  requestRender(v);
}

/** Câmera em órbita (mesma convenção do Core): alvo, distância, azimute, elevação e abertura. */
export function setCamera(host, tx, ty, tz, distance, az, el, fov, ortho) {
  const v = viewOf(host);
  if (!v) return;
  Object.assign(v.orbit, { tx, ty, tz, distance, az, el });
  v.camera.fov = fov;
  v.ortho = !!ortho; // VISTA-ORTO-01
  v.fitDistance = distance;
  requestRender(v);
}

/** Câmera atual como "tx;ty;tz;distância;azimute;elevação" (para o C# guardar ao trocar de vista). */
export function getCamera(host) {
  const o = viewOf(host)?.orbit;
  return o ? [o.tx, o.ty, o.tz, o.distance, o.az, o.el].join(';') : '';
}

/** Fundo em degradê vertical: cor de cima e de baixo (0xRRGGBB), calculadas pelo Core. */
export function setBackground(host, top, bottom) {
  const v = viewOf(host);
  if (!v) return;
  const css = c => '#' + (c >>> 0).toString(16).padStart(6, '0');
  v.host.style.background = `linear-gradient(to bottom, ${css(top)}, ${css(bottom)})`;
  requestRender(v);
}

/** Placa de vídeo em uso e quadros por segundo (diagnóstico). */
export function info(host) {
  const v = viewOf(host);
  if (!v) return '';
  const gl = v.renderer.getContext();
  const ext = gl.getExtension('WEBGL_debug_renderer_info');
  const gpu = ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
  return `${gpu} · ${v.renderer.info.render.triangles} triângulos`;
}

export function dispose(host) {
  const v = viewOf(host);
  if (!v) return;
  if (v.raf) cancelAnimationFrame(v.raf);
  v.resize.disconnect();
  for (const id of [...v.objects.keys()]) removeMesh(host, id);
  for (const line of v.lines.values()) { line.geometry.dispose(); line.material.dispose(); }
  clearDims(v);
  v.renderer.dispose();
  views.delete(v.id);
}

// ── Cotas do bruto (WEB-FERR-DESENHO-01) ──
// O C# manda as medidas só quando o bruto é conhecido (setup ou comentário BRUTO). Cada cota: pontos a e b, deslocamento o
// (para fora da peça) e o texto. Linhas por cima de tudo; o texto é HTML posicionado pela projeção a cada quadro.
const DIM_KEY = 'cc.cotas';
const dimsOn = () => { try { return localStorage.getItem(DIM_KEY) !== '0'; } catch { return true; } };

export function setDimensions(host, json) {
  const v = viewOf(host);
  if (!v) return;
  clearDims(v);
  const list = json ? JSON.parse(json) : [];
  if (!list.length) { if (v.dimButton) v.dimButton.style.display = 'none'; layoutTools(v); requestRender(v); return; }
  const span = Math.max(1, ...list.map(d => Math.hypot(d.b[0] - d.a[0], d.b[1] - d.a[1], d.b[2] - d.a[2])));
  const pts = [], labels = [];
  const add = (p, q) => pts.push(p.x, p.y, p.z, q.x, q.y, q.z);
  for (const d of list) {
    const a = new THREE.Vector3(...d.a), b = new THREE.Vector3(...d.b), o = new THREE.Vector3(...d.o);
    const a1 = a.clone().add(o), b1 = b.clone().add(o), dir = b1.clone().sub(a1).normalize(), out = o.clone().normalize();
    const ext = o.clone().multiplyScalar(1.15), s = span * 0.03;
    add(a.clone().add(o.clone().multiplyScalar(0.12)), a.clone().add(ext));
    add(b.clone().add(o.clone().multiplyScalar(0.12)), b.clone().add(ext));
    add(a1, b1);
    for (const [end, sign] of [[a1, 1], [b1, -1]]) {
      add(end, end.clone().add(dir.clone().multiplyScalar(sign * s)).add(out.clone().multiplyScalar(s * 0.4)));
      add(end, end.clone().add(dir.clone().multiplyScalar(sign * s)).add(out.clone().multiplyScalar(-s * 0.4)));
    }
    const label = document.createElement('div');
    label.textContent = d.text;
    label.style.cssText = 'position:absolute;left:0;top:0;transform:translate(-50%,-50%);pointer-events:none;white-space:nowrap;' +
      'font:600 12px system-ui,sans-serif;color:#cfe6f5;background:rgba(13,22,31,.82);border:1px solid #3f5d78;border-radius:4px;padding:1px 5px';
    v.host.appendChild(label);
    labels.push({ el: label, at: a1.clone().add(b1).multiplyScalar(0.5) });
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(pts, 3));
  const lines = new THREE.LineSegments(geometry, new THREE.LineBasicMaterial({ color: 0x8dbbd0, depthTest: false, transparent: true }));
  lines.renderOrder = 20;
  v.part.add(lines);
  v.dims = { lines, labels };
  dimButton(v).style.display = '';
  applyDimsVisible(v);
  layoutTools(v);
}

function clearDims(v) {
  if (!v.dims) return;
  v.dims.lines.parent?.remove(v.dims.lines);
  v.dims.lines.geometry.dispose();
  v.dims.lines.material.dispose();
  for (const l of v.dims.labels) l.el.remove();
  v.dims = null;
}

function applyDimsVisible(v) {
  const on = dimsOn();
  if (v.dims) { v.dims.lines.visible = on; for (const l of v.dims.labels) l.el.style.display = on ? '' : 'none'; }
  if (v.dimButton) { v.dimButton.setAttribute('aria-pressed', on ? 'true' : 'false'); v.dimButton.style.opacity = on ? '1' : '.65'; }
  requestRender(v);
}

// Botão "Cotas" no canto do 3D: liga e desliga as cotas (fica guardado neste navegador)
function dimButton(v) {
  if (v.dimButton) return v.dimButton;
  const b = document.createElement('button');
  b.type = 'button'; b.textContent = 'Cotas'; b.title = 'Mostrar ou esconder as medidas do bruto';
  b.style.cssText = 'position:absolute;right:8px;top:8px;z-index:5;min-height:32px;padding:4px 10px;font:600 12px system-ui,sans-serif;' +
    'color:#e6edf3;background:rgba(22,32,44,.85);border:1px solid #4a5665;border-radius:6px;cursor:pointer';
  b.addEventListener('pointerdown', e => e.stopPropagation());
  b.addEventListener('click', e => { e.stopPropagation(); try { localStorage.setItem(DIM_KEY, dimsOn() ? '0' : '1'); } catch { } applyDimsVisible(v); });
  v.host.appendChild(b);
  v.dimButton = b;
  return b;
}

function placeDimLabels(v) {
  if (!dimsOn()) return;
  const w = v.host.clientWidth, h = v.host.clientHeight;
  v.part.updateMatrixWorld();
  for (const l of v.dims.labels) {
    const p = l.at.clone().applyMatrix4(v.part.matrixWorld).project(activeCamera(v));
    const hidden = p.z > 1 || p.z < -1;
    l.el.style.visibility = hidden ? 'hidden' : 'visible';
    l.el.style.left = ((p.x + 1) / 2 * w).toFixed(1) + 'px';
    l.el.style.top = ((1 - p.y) / 2 * h).toFixed(1) + 'px';
  }
}

// ── Barra da simulação suspensa (WEB-SIM-BARRA-01) ──
// HTML dentro do div do 3D (o 3D fica por cima de tudo do app, então a barra tem de morar nele).
// Igual à barra do 2D (Avalonia): alça, |◀ ◀ ▶ ▶ ▶|, Visual, velocidade, recolher; linha do tempo com as
// marcas das trocas de ferramenta; status numa linha com ⌄ para o completo. Arrastar pela alça: ao soltar
// gruda na borda mais perto, embaixo ou em cima; um toque troca. Borda e recolhida ficam guardadas
// (as mesmas chaves que o 2D lê). Os comandos voltam ao C# por um callback.
const BAR_EDGES = ['bottom', 'top'];
const BAR_KEY = 'cc.simbar.edge';
const BAR_MIN_KEY = 'cc.simbar.min';
const BAR_ICONS = {
  start: 'M0,0 H2 V12 H0 Z M7,0 L2.5,6 L7,12 Z M12,0 L7.5,6 L12,12 Z',
  back: 'M0,0 H2.5 V12 H0 Z M11,0 L3.5,6 L11,12 Z',
  play: 'M1,0 L12,6 L1,12 Z',
  pause: 'M1,0 H4.5 V12 H1 Z M7.5,0 H11 V12 H7.5 Z',
  step: 'M0,0 L7.5,6 L0,12 Z M8.5,0 H11 V12 H8.5 Z',
  end: 'M0,0 L4.5,6 L0,12 Z M5,0 L9.5,6 L5,12 Z M10,0 H12 V12 H10 Z',
  down: 'M2,4 L10,4 L6,9 Z',
  up: 'M2,8 L10,8 L6,3 Z',
};
const EYE = 'M12,5 C6.5,5 2.7,9.4 1.5,12 C2.7,14.6 6.5,19 12,19 C17.5,19 21.3,14.6 22.5,12 C21.3,9.4 17.5,5 12,5 Z M12,8 A4,4 0 1 1 12,16 A4,4 0 1 1 12,8 Z M12,10 A2,2 0 1 0 12,14 A2,2 0 1 0 12,10 Z';

function barEdge() {
  try { const e = localStorage.getItem(BAR_KEY); if (BAR_EDGES.includes(e)) return e; } catch { /* sem armazenamento */ }
  return 'bottom';
}

function barCollapsed() {
  try { return localStorage.getItem(BAR_MIN_KEY) === '1'; } catch { return false; }
}

function ensureSimBar(v) {
  if (v.bar) return v.bar;
  const b = { edge: barEdge(), collapsed: barCollapsed(), expanded: false, step: 0, max: 1, playing: false, handler: null, marks: [] };
  const el = document.createElement('div');
  el.style.cssText = 'position:absolute;z-index:6;display:none;flex-direction:column;box-sizing:border-box;gap:3px;padding:5px 7px;border-radius:14px;'
    + 'background:rgba(13,17,23,.90);border:1px solid var(--cc-accent,#f0883e);box-shadow:0 2px 14px rgba(0,0,0,.5);color:#e6edf3;'
    + 'font:600 13px system-ui,sans-serif;touch-action:none;user-select:none;-webkit-user-select:none;-webkit-tap-highlight-color:transparent';
  // O div do 3D fica dentro do Avalonia: os eventos da barra não podem subir
  for (const t of ['pointerdown', 'pointermove', 'pointerup', 'pointercancel', 'click', 'wheel', 'dblclick', 'contextmenu'])
    el.addEventListener(t, e => e.stopPropagation());

  const send = (cmd, value = 0) => { if (b.handler) b.handler(cmd, value); };
  const mk = (tag, css) => { const n = document.createElement(tag); n.style.cssText = css; return n; };
  const svg = (d, size = 16, box = 12) => `<svg viewBox="0 0 ${box} ${box}" width="${size}" height="${size}" fill="currentColor" aria-hidden="true"><path d="${d}"/></svg>`;
  const button = (label, onClick, size = 38) => {
    const n = mk('button', `width:${size}px;height:${size}px;display:flex;align-items:center;justify-content:center;padding:0;border-radius:9px;`
      + 'border:1px solid #303d4b;background:#161b22;color:#e6edf3;cursor:pointer;flex:none;font:inherit');
    n.type = 'button'; n.title = label; n.setAttribute('aria-label', label);
    n.addEventListener('click', onClick);
    return n;
  };
  const mini = (label, onClick) => {
    const n = button(label, onClick, 28);
    n.style.border = 'none'; n.style.background = 'transparent'; n.style.color = '#9baab9';
    return n;
  };
  const row = css => mk('div', 'display:flex;align-items:center;gap:4px;min-width:0;' + (css || ''));

  // Alça: arrastar move a barra; ao soltar gruda em cima ou embaixo (a mais perto); um toque troca
  const grip = mk('div', 'width:24px;height:38px;display:flex;align-items:center;justify-content:center;color:#9baab9;cursor:grab;flex:none;touch-action:none;font-size:18px;line-height:1');
  grip.textContent = '⠿'; grip.title = 'Mover a barra: arraste (gruda em cima ou embaixo) ou toque';
  grip.setAttribute('aria-label', 'Mover a barra da simulação');
  let drag = null;
  grip.addEventListener('pointerdown', e => {
    grip.setPointerCapture(e.pointerId);
    const r = el.getBoundingClientRect();
    drag = { x: e.clientX, y: e.clientY, ox: e.clientX - r.left, oy: e.clientY - r.top, moved: false };
  });
  grip.addEventListener('pointermove', e => {
    if (!drag) return;
    if (!drag.moved && Math.hypot(e.clientX - drag.x, e.clientY - drag.y) < 8) return;
    drag.moved = true;
    grip.style.color = 'var(--cc-accent,#f0883e)';
    const h = v.host.getBoundingClientRect();
    el.style.transform = 'none'; el.style.right = 'auto'; el.style.bottom = 'auto';
    el.style.left = Math.max(0, Math.min(h.width - el.offsetWidth, e.clientX - h.left - drag.ox)) + 'px';
    el.style.top = Math.max(0, Math.min(h.height - el.offsetHeight, e.clientY - h.top - drag.oy)) + 'px';
  });
  const release = e => {
    if (!drag) return;
    const d = drag; drag = null;
    grip.style.color = '#9baab9';
    if (!d.moved) { setBarEdge(v, b.edge === 'bottom' ? 'top' : 'bottom'); return; }
    const h = v.host.getBoundingClientRect();
    const r = el.getBoundingClientRect();
    setBarEdge(v, (r.top + r.height / 2 - h.top) < h.height / 2 ? 'top' : 'bottom');
  };
  grip.addEventListener('pointerup', release);
  grip.addEventListener('pointercancel', () => { drag = null; layoutBar(v); });

  const buttons = row('flex:none');
  b.start = button('Voltar ao início', () => send('start'));
  b.back = button('Passo anterior', () => send('back'));
  b.play = button('Executar / pausar', () => send('play'), 44);
  b.play.style.borderColor = 'var(--cc-accent,#f0883e)'; b.play.style.color = 'var(--cc-accent,#f0883e)'; b.play.style.height = '40px';
  b.next = button('Próximo passo', () => send('step'));
  b.end = button('Ir ao fim', () => send('end'));
  for (const n of [b.start, b.back, b.play, b.next, b.end]) buttons.append(n);
  b.setIcon = (n, d) => { n.innerHTML = svg(d); };
  b.setIcon(b.start, BAR_ICONS.start); b.setIcon(b.back, BAR_ICONS.back); b.setIcon(b.play, BAR_ICONS.play);
  b.setIcon(b.next, BAR_ICONS.step); b.setIcon(b.end, BAR_ICONS.end);

  // Visual e velocidade abrem os mesmos menus do app (o C# esconde o 3D enquanto o menu está aberto)
  b.visual = button('Visual', () => send('visual'));
  b.visual.innerHTML = svg(EYE, 17, 24);
  b.speedText = button('Velocidade da execução', () => send('speed'));
  b.speedText.style.width = 'auto'; b.speedText.style.padding = '0 8px'; b.speedText.style.fontSize = '12.5px';
  b.collapse = mini('Recolher ou abrir a barra', () => setBarCollapsed(v, !b.collapsed));
  const right = row('flex:none;margin-left:auto');
  right.append(b.visual, b.speedText, b.collapse);

  // Linha do tempo própria (o controle do navegador não aceita as marcas) e "passo/total"
  const slider = mk('div', 'position:relative;flex:1 1 150px;min-width:0;height:30px;touch-action:none;cursor:pointer');
  const track = mk('div', 'position:absolute;left:0;right:0;top:17px;height:4px;border-radius:2px;background:#303d4b');
  const fill = mk('div', 'position:absolute;left:0;top:17px;height:4px;border-radius:2px;background:var(--cc-accent,#f0883e)');
  const thumb = mk('div', 'position:absolute;top:10px;width:18px;height:18px;border-radius:50%;background:var(--cc-accent,#f0883e);border:2px solid #fff;box-sizing:border-box');
  const marks = mk('div', 'position:absolute;left:0;right:0;top:0;height:12px');
  slider.append(track, fill, marks, thumb);
  b.slider = { slider, track, fill, thumb, marks };
  // SIM-FLUIDO-01: valor em ms de máquina; arrastar manda "seek" (o 3D mostra), soltar manda "seekend" (salta)
  let lastSeek = -1;
  const seek = e => {
    const r = slider.getBoundingClientRect();
    const f = (e.clientX - r.left) / Math.max(1, r.width);
    const value = Math.round(Math.max(0, Math.min(1, f)) * b.max);
    if (value !== lastSeek) {
      lastSeek = value; b.step = value; paintBar(v);
      send('seek', value);
    }
  };
  let seeking = false;
  slider.addEventListener('pointerdown', e => { seeking = true; b.seeking = true; lastSeek = -1; slider.setPointerCapture(e.pointerId); seek(e); });
  slider.addEventListener('pointermove', e => { if (seeking) seek(e); });
  const endSeek = () => { if (!seeking) return; seeking = false; b.seeking = false; send('seekend', lastSeek); };
  slider.addEventListener('pointerup', endSeek);
  slider.addEventListener('pointercancel', endSeek);
  // Balão acima do dedo: linha, ferramenta e tempo (o C# manda o texto)
  b.balloon = mk('div', 'display:none;position:absolute;z-index:8;pointer-events:none;background:#161b22;border:1.5px solid #f0883e;border-radius:10px;padding:6px 10px;white-space:nowrap;box-shadow:0 6px 20px rgba(0,0,0,.6)');
  b.balloonTitle = mk('div', 'font:600 13px ui-monospace,"DejaVu Sans Mono",monospace;color:#e6edf3');
  b.balloonCode = mk('div', 'font:11px system-ui,sans-serif;color:#9baab9;margin-top:2px;max-width:260px;overflow:hidden;text-overflow:ellipsis');
  b.balloon.append(b.balloonTitle, b.balloonCode);
  b.count = mk('span', 'flex:none;font:600 12px ui-monospace,"DejaVu Sans Mono",monospace;color:#c9d1d9;margin-left:6px');
  const progress = row('flex:1 1 auto;padding:0 3px');
  progress.append(slider, b.count);

  // Status numa linha: ⚠ (os mesmos avisos do botão G00), texto curto e ⌄ para o completo
  b.warn = mk('button', 'display:none;flex:none;height:24px;padding:0 7px;border-radius:7px;border:1px solid #f85149;background:rgba(248,81,73,.12);color:#ff7b72;font:600 12px system-ui,sans-serif;cursor:pointer');
  b.warn.type = 'button';
  b.warn.addEventListener('click', () => send('rapids'));
  b.compactText = mk('span', 'flex:1 1 auto;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font:11.5px ui-monospace,"DejaVu Sans Mono",monospace;color:#c9d1d9');
  b.more = mini('Status completo', () => { b.expanded = !b.expanded; layoutBar(v); });
  b.more.style.color = 'var(--cc-accent,#f0883e)';
  const status = row('padding:0 2px 0 4px');
  status.append(b.warn, b.compactText, b.more);
  b.full = mk('div', 'display:none;font:12px/1.45 system-ui,sans-serif;color:#c9d1d9;padding:2px 6px 4px;white-space:pre-wrap');

  const row1 = row();
  b.el = el; b.grip = grip; b.buttons = buttons; b.right = right; b.progress = progress; b.status = status; b.row1 = row1;
  row1.append(grip, buttons, right);
  el.append(row1, progress, status, b.full);
  v.host.appendChild(el);
  v.bar = b;
  layoutBar(v);
  return b;
}

function setBarEdge(v, edge, quiet) {
  v.bar.edge = edge;
  try { localStorage.setItem(BAR_KEY, edge); } catch { /* sem armazenamento */ }
  layoutBar(v);
  if (!quiet) v.bar.handler?.('edge', edge === 'top' ? 1 : 0); // a barra do 2D acompanha
}

function setBarCollapsed(v, collapsed, quiet) {
  v.bar.collapsed = collapsed;
  try { localStorage.setItem(BAR_MIN_KEY, collapsed ? '1' : '0'); } catch { /* sem armazenamento */ }
  layoutBar(v);
  if (!quiet) v.bar.handler?.('collapse', collapsed ? 1 : 0);
}

function layoutBar(v) {
  const b = v.bar;
  if (!b) return;
  const el = b.el;
  el.style.display = b.visible ? 'flex' : 'none';
  el.style.left = el.style.right = el.style.top = el.style.bottom = 'auto';
  el.style.transform = 'none';
  const W = v.host.clientWidth;
  // Em cima, a barra não cobre a coluna de botões da direita
  const reserve = b.edge === 'top' && v.tools ? Math.max(v.tools.offsetWidth, v.modeSeg?.offsetWidth || 0) + 14 : 0;
  const c = b.collapsed;
  const width = Math.min(760, W - 16 - reserve);
  // Estreita (em cima, ao lado da coluna de botões): Visual e velocidade saem para caber
  const roomy = width >= 380;
  for (const n of [b.start, b.back, b.next, b.end]) n.style.display = c ? 'none' : 'flex';
  for (const n of [b.visual, b.speedText]) n.style.display = c || !roomy ? 'none' : 'flex';
  b.status.style.display = c ? 'none' : 'flex';
  b.full.style.display = !c && b.expanded ? 'block' : 'none';
  b.setIcon(b.collapse, c ? BAR_ICONS.up : BAR_ICONS.down);
  b.setIcon(b.more, b.expanded ? BAR_ICONS.up : BAR_ICONS.down);
  if (c) {
    // Recolhida: pílula com alça, play, passo/total e ▴
    b.row1.insertBefore(b.count, b.right);
    b.progress.style.display = 'none';
    el.style.width = 'auto';
    el.style.borderRadius = '24px';
  } else {
    b.progress.append(b.count);
    el.style.borderRadius = '14px';
    el.style.width = width + 'px';
    // Larga (PC): a linha do tempo entra na mesma linha dos botões
    if (width >= 600) { b.row1.insertBefore(b.progress, b.right); b.progress.style.display = 'flex'; }
    else { b.el.insertBefore(b.progress, b.status); b.progress.style.display = 'flex'; }
  }
  // Em cima, abaixo do painel de posição (HUD) quando ele aparece
  // Em cima e com folga (PC): encosta à direita, ao lado do painel; senão fica abaixo dele
  const beside = b.edge === 'top' && W - 16 - reserve >= 760 + 260;
  if (beside) { el.style.top = '8px'; el.style.right = (8 + reserve) + 'px'; }
  else if (b.edge === 'top') { el.style.top = (8 + (b.topInset || 0)) + 'px'; el.style.left = '8px'; }
  else { el.style.bottom = '8px'; el.style.left = '50%'; el.style.transform = 'translateX(-50%)'; }
  paintBar(v);
}

function paintBar(v) {
  const b = v.bar;
  if (!b) return;
  const f = b.max > 0 ? Math.max(0, Math.min(1, b.step / b.max)) : 0;
  const { fill, thumb } = b.slider;
  fill.style.width = (f * 100) + '%';
  thumb.style.left = `calc(${f * 100}% - 9px)`;
  b.count.textContent = b.countText ?? `${b.step}/${b.max}`;
  placeBalloon(v, f);
  b.setIcon(b.play, b.playing ? BAR_ICONS.pause : BAR_ICONS.play);
}

/** Recebe os comandos da barra (start, back, play, step, end, seek, visual, speed, rapids; botões soltos "tool:<id>"). */
export function onSimBar(host, handler) {
  const v = viewOf(host);
  if (v) ensureSimBar(v).handler = handler;
}

/**
 * Atualiza o estado mostrado: reproduzindo, posição e total (SIM-FLUIDO-01: ms de máquina), velocidade
 * ("10×") e o texto ao lado da linha do tempo ("03:12 / 12:29"). Enquanto o dedo arrasta, a posição é a do dedo.
 */
export function setSimBar(host, playing, value, max, speedText, countText) {
  const v = viewOf(host);
  if (!v) return;
  const b = ensureSimBar(v);
  b.playing = playing; b.max = Math.max(1, max); b.countText = countText;
  if (!b.seeking) b.step = value;
  b.speedText.textContent = speedText;
  paintBar(v);
}

/** Balão do arrasto: título vazio esconde. */
export function setSeekBalloon(host, title, code) {
  const v = viewOf(host);
  if (!v) return;
  const b = ensureSimBar(v);
  b.balloonTitle.textContent = title || '';
  b.balloonCode.textContent = code || '';
  b.balloon.style.display = title ? 'block' : 'none';
  paintBar(v);
}

// Balão em cima do polegar (embaixo dele quando a barra está em cima), dentro do 3D
function placeBalloon(v, f) {
  const b = v.bar;
  if (!b.balloon || b.balloon.style.display === 'none') return;
  if (b.balloon.parentNode !== v.host) v.host.appendChild(b.balloon);
  const host = v.host.getBoundingClientRect();
  const r = b.slider.slider.getBoundingClientRect();
  const w = b.balloon.offsetWidth, h = b.balloon.offsetHeight;
  const x = r.left - host.left + f * r.width;
  b.balloon.style.left = Math.max(4, Math.min(host.width - w - 4, x - w / 2)) + 'px';
  const bar = b.el.getBoundingClientRect(); // acima da barra inteira (abaixo dela quando está em cima)
  b.balloon.style.top = (b.edge === 'top' ? bar.bottom - host.top + 10 : bar.top - host.top - h - 10) + 'px';
}

/**
 * Textos da barra, em JSON: {compact, full, warn, marks:[{f, c, t}]} — status curto, status completo,
 * texto do ⚠ (vazio esconde) e as marcas das trocas de ferramenta (fração, cor "#rrggbb", título).
 */
export function setSimBarInfo(host, json) {
  const v = viewOf(host);
  if (!v) return;
  const b = ensureSimBar(v);
  const info = json ? JSON.parse(json) : {};
  b.compactText.innerHTML = '';
  const text = info.compact || '';
  const ok = info.ok;
  b.compactText.append(document.createTextNode(text));
  if (info.verdict) {
    const s = document.createElement('span');
    s.textContent = ' · ' + info.verdict;
    s.style.color = ok ? '#3fb950' : '#e3b341';
    b.compactText.append(s);
  }
  b.full.textContent = info.full || '';
  if (b.topInset !== (info.top || 0)) { b.topInset = info.top || 0; layoutBar(v); }
  // Borda e recolhida escolhidas na barra do 2D
  if (info.edge && info.edge !== b.edge) setBarEdge(v, info.edge, true);
  if (info.min !== undefined && info.min !== b.collapsed) setBarCollapsed(v, info.min, true);
  b.warn.textContent = info.warn || '';
  b.warn.style.display = info.warn ? 'block' : 'none';
  const m = b.slider.marks;
  m.innerHTML = '';
  for (const k of info.marks || []) {
    const s = document.createElement('span');
    s.textContent = '▼'; s.title = k.t || '';
    s.style.cssText = `position:absolute;top:0;left:calc(${k.f * 100}% - 5px);font-size:10px;line-height:1;color:${k.c}`;
    m.append(s);
  }
}

/** Mostra ou esconde a barra (some no 2D, que tem a barra do app). */
export function setSimBarVisible(host, visible) {
  const v = viewOf(host);
  if (!v) return;
  const b = ensureSimBar(v);
  b.visible = visible;
  layoutBar(v);
}

// ── Botões soltos do gráfico (WEB-GRAFICO-02) ──
// No celular, Setup, Ajustar e as vistas ficam numa coluna no canto direito, abaixo do Cotas, como ele.
// O C# manda a lista em JSON: [{id, text?, icon?, accent?, on?}]; vazia esconde. O toque volta pelo
// mesmo callback da barra da simulação, como "tool:<id>".
export function setGraphTools(host, json) {
  const v = viewOf(host);
  if (!v) return;
  let list = json ? JSON.parse(json) : [];
  if (v.tools) v.tools.remove();
  if (v.modeSeg) v.modeSeg.remove();
  v.tools = null; v.modeSeg = null;
  if (!list.length) { layoutTools(v); return; }
  // WEB-SIM-BARRA-01: 2D | 3D num seletor no topo da coluna, em cima do Cotas
  const segItems = list.filter(t => t.seg);
  if (segItems.length) {
    const seg = document.createElement('div');
    seg.style.cssText = 'position:absolute;right:8px;top:8px;z-index:5;display:flex;border:1px solid #4a5665;border-radius:8px;overflow:hidden;background:rgba(22,32,44,.85)';
    for (const t of segItems) {
      const b = document.createElement('button');
      b.type = 'button'; b.title = t.title || t.text; b.textContent = t.text;
      b.setAttribute('aria-pressed', t.on ? 'true' : 'false');
      b.style.cssText = 'min-height:34px;padding:4px 12px;border:none;font:600 13px system-ui,sans-serif;cursor:pointer;' +
        (t.on ? 'background:#f0883e;color:#111' : 'background:transparent;color:#e6edf3');
      b.addEventListener('pointerdown', e => e.stopPropagation());
      b.addEventListener('click', e => { e.stopPropagation(); v.bar?.handler?.('tool:' + t.id, 0); });
      seg.appendChild(b);
    }
    v.host.appendChild(seg);
    v.modeSeg = seg;
  }
  list = list.filter(t => !t.seg);
  if (!list.length) { layoutTools(v); return; }
  const box = document.createElement('div');
  box.style.cssText = 'position:absolute;right:8px;z-index:5;display:flex;gap:6px;align-items:flex-end';
  const row = document.createElement('div');
  row.style.cssText = 'display:flex;gap:6px';
  for (const t of list) {
    const b = document.createElement('button');
    b.type = 'button';
    b.title = t.title || t.text || '';
    b.setAttribute('aria-label', b.title);
    const accent = t.accent ? '#f0883e' : null;
    b.style.cssText = 'min-height:36px;min-width:36px;padding:4px 9px;display:flex;align-items:center;justify-content:center;gap:5px;' +
      'font:600 12px system-ui,sans-serif;border-radius:6px;cursor:pointer;' +
      `color:${accent || '#e6edf3'};background:${t.on ? 'rgba(240,136,62,.30)' : 'rgba(22,32,44,.85)'};` +
      `border:1px solid ${accent || (t.on ? '#f0883e' : '#4a5665')}`;
    if (t.icon) {
      const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
      svg.setAttribute('viewBox', '0 0 24 24'); svg.setAttribute('width', '16'); svg.setAttribute('height', '16');
      const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
      path.setAttribute('d', t.icon); path.setAttribute('fill', 'currentColor'); path.setAttribute('fill-rule', 'evenodd');
      svg.appendChild(path); b.appendChild(svg);
    }
    if (t.text) b.appendChild(document.createTextNode(t.text));
    b.addEventListener('pointerdown', e => e.stopPropagation());
    b.addEventListener('click', e => { e.stopPropagation(); v.bar?.handler?.('tool:' + t.id, 0); });
    (t.view ? row : box).appendChild(b);
  }
  box.appendChild(row);
  box.row = row;
  v.host.appendChild(box);
  v.tools = box;
  layoutTools(v);
  if (v.bar) layoutBar(v);
}

// Abaixo do Cotas (ou no lugar dele, sem bruto). Tela baixa (deitado): as vistas numa linha; alta: tudo em coluna
function layoutTools(v) {
  const segH = v.modeSeg ? v.modeSeg.offsetHeight || 36 : 0;
  const top0 = 8 + (segH ? segH + 6 : 0);
  if (v.dimButton) v.dimButton.style.top = top0 + 'px';
  const box = v.tools;
  if (!box) return;
  const cotas = v.dimButton && v.dimButton.style.display !== 'none';
  box.style.top = (cotas ? top0 + 40 : top0) + 'px';
  const tall = v.host.clientHeight >= 420;
  box.style.flexDirection = 'column';
  box.row.style.flexDirection = tall ? 'column' : 'row';
}
