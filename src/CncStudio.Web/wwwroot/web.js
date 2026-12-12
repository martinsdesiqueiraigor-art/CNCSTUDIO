// Funções do navegador usadas pelo Casillas Code (chamadas do C# via JSImport).
// Usam elementos HTML nativos onde o celular funciona melhor: seletor de arquivo e editor de texto.

// Conta (entrar, situação da licença, sair): ver account.js
export * from './account.js';

// Folha de setup em tela cheia (PDF / imprimir / compartilhar): ver setupsheet.js
export * from './setupsheet.js';

/** Aparelho de toque (celular/tablet): teclado virtual, sem mouse. */
export function isTouch() {
    return window.matchMedia('(pointer: coarse)').matches;
}

/**
 * Abre o seletor de arquivos do aparelho e lê o arquivo como texto.
 * Resolve com "nome\nconteúdo" ou null se o usuário cancelar.
 */
export function pickFile() {
    return new Promise(resolve => {
        const input = document.createElement('input');
        input.type = 'file';
        input.accept = '.nc,.mpf,.spf,.txt,.tap,.cnc,.iso,.ngc,.eia,.h,text/plain,application/octet-stream,*/*';
        // Sem filtro de tipo: no Android, extensões como .nc não têm tipo conhecido e ficariam cinza
        input.style.display = 'none';
        document.body.appendChild(input);

        let done = false;
        const finish = value => {
            if (done) return;
            done = true;
            input.remove();
            resolve(value);
        };

        input.addEventListener('change', async () => {
            const file = input.files && input.files[0];
            if (!file) { finish(null); return; }
            try {
                finish(file.name + '\n' + await file.text());
            } catch {
                finish(null);
            }
        });
        input.addEventListener('cancel', () => finish(null));
        input.click();
    });
}

/**
 * Editor de texto nativo em tela cheia (o teclado do celular funciona 100% aqui).
 * Abre com o cursor no início da linha "line". Resolve com o texto novo ou null (cancelar).
 */
export function editText(text, line, title) {
    return new Promise(resolve => {
        const overlay = document.createElement('div');
        overlay.style.cssText =
            'position:fixed;inset:0;z-index:9999;display:flex;flex-direction:column;background:#0d1117;' +
            'padding:env(safe-area-inset-top,0px) 0 env(safe-area-inset-bottom,0px) 0;' +
            'font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;color:#c9d1d9';

        const bar = document.createElement('div');
        bar.style.cssText = 'display:flex;align-items:center;gap:8px;padding:8px 10px;background:#161b22;border-bottom:1px solid #30363d';

        const label = document.createElement('div');
        label.textContent = title || 'Editar programa';
        label.style.cssText = 'flex:1;min-width:0;font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis';

        const button = (caption, primary) => {
            const b = document.createElement('button');
            b.type = 'button';
            b.textContent = caption;
            b.style.cssText = 'min-height:38px;padding:6px 14px;border-radius:6px;font-size:15px;cursor:pointer;' +
                (primary ? 'background:#f0883e;color:#0d1117;border:1px solid #f0883e;font-weight:600'
                         : 'background:transparent;color:#c9d1d9;border:1px solid #30363d');
            return b;
        };
        const cancel = button('Cancelar', false);
        const apply = button('Aplicar', true);

        const area = document.createElement('textarea');
        area.value = text;
        area.spellcheck = false;
        area.setAttribute('autocapitalize', 'characters'); // G-code é em maiúsculas
        area.setAttribute('autocorrect', 'off');
        area.setAttribute('autocomplete', 'off');
        area.wrap = 'off';
        area.style.cssText =
            'flex:1;width:100%;box-sizing:border-box;margin:0;padding:10px 12px;border:0;outline:none;resize:none;' +
            'background:#0d1117;color:#e6edf3;caret-color:#f0883e;white-space:pre;overflow:auto;' +
            'font:15px/1.5 ui-monospace,"DejaVu Sans Mono",Menlo,Consolas,monospace;tab-size:4';

        bar.append(label, cancel, apply);
        overlay.append(bar, area);
        document.body.appendChild(overlay);

        const close = value => {
            overlay.remove();
            resolve(value);
        };
        cancel.addEventListener('click', () => close(null));
        apply.addEventListener('click', () => close(area.value));

        // Cursor no início da linha pedida, rolando para ela ficar no terço de cima
        const lines = text.split('\n');
        let offset = 0;
        for (let i = 0; i < Math.min(Math.max(line, 1) - 1, lines.length); i++) offset += lines[i].length + 1;
        area.focus({ preventScroll: true });
        area.setSelectionRange(offset, offset);
        const lineHeight = 15 * 1.5;
        area.scrollTop = Math.max(0, (Math.max(line, 1) - 1) * lineHeight - area.clientHeight / 3);
    });
}

/**
 * Campo de uma linha nativo no topo da tela (o teclado do celular não escreve nos campos do Avalonia).
 * kind: "text" (texto, maiúsculas) ou "number" (números com sinal). Resolve com o valor ou null (cancelar).
 */
export function editField(label, value, kind, hint) {
    return new Promise(resolve => {
        const overlay = document.createElement('div');
        overlay.style.cssText = 'position:fixed;inset:0;z-index:9999;background:rgba(0,0,0,.45);' +
            'font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;color:#c9d1d9';
        const box = document.createElement('div');
        box.style.cssText = 'position:absolute;left:0;right:0;top:0;padding:calc(env(safe-area-inset-top,0px) + 10px) 12px 12px;' +
            'background:#161b22;border-bottom:1px solid #30363d;display:flex;flex-direction:column;gap:8px';
        const title = document.createElement('div');
        title.textContent = label || '';
        title.style.cssText = 'font-size:13px;opacity:.8';
        const row = document.createElement('div');
        row.style.cssText = 'display:flex;gap:8px;align-items:center';
        const input = document.createElement('input');
        input.type = 'text';
        input.value = value || '';
        input.spellcheck = false;
        input.setAttribute('autocomplete', 'off');
        input.setAttribute('autocorrect', 'off');
        input.setAttribute('autocapitalize', kind === 'number' ? 'off' : 'characters');
        input.setAttribute('enterkeyhint', 'done');
        input.style.cssText = 'flex:1;min-width:0;min-height:42px;box-sizing:border-box;padding:6px 10px;border-radius:8px;' +
            'border:1px solid #f0883e;background:#0d1117;color:#e6edf3;caret-color:#f0883e;outline:none;' +
            'font:17px ui-monospace,"DejaVu Sans Mono",Menlo,Consolas,monospace';
        const ok = document.createElement('button');
        ok.type = 'button';
        ok.textContent = 'OK';
        ok.style.cssText = 'min-height:42px;padding:6px 16px;border-radius:8px;font-size:15px;font-weight:600;' +
            'background:#f0883e;color:#0d1117;border:1px solid #f0883e';
        row.append(input, ok);
        box.append(title, row);
        if (hint) {
            const h = document.createElement('div');
            h.textContent = hint;
            h.style.cssText = 'font-size:12px;opacity:.6';
            box.append(h);
        }
        overlay.append(box);
        document.body.appendChild(overlay);
        const close = v => { overlay.remove(); resolve(v); };
        ok.addEventListener('click', () => close(input.value));
        input.addEventListener('keydown', e => {
            if (e.key === 'Enter') { e.preventDefault(); close(input.value); }
            else if (e.key === 'Escape') { close(null); }
        });
        overlay.addEventListener('pointerdown', e => { if (e.target === overlay) close(null); });
        input.focus();
        input.select();
    });
}

// ───────────── Botão "Abrir" com <input type="file"> de verdade ─────────────
// Um campo de arquivo transparente fica exatamente em cima do botão "Abrir" desenhado pelo Avalonia.
// Assim o toque do usuário cai direto no campo nativo (alguns navegadores e apps só abrem o seletor
// de arquivos com um toque real, não com um clique feito por código).

// Cada botão que abre arquivos ("open", "import") tem o seu campo nativo transparente por cima.
// O resultado é JSON: [{"name": "...", "text": "..."}, ...] (um item, ou vários na importação).

const ACCEPT = '.nc,.mpf,.spf,.txt,.tap,.cnc,.iso,.ngc,.eia,.h,text/plain,application/octet-stream';
const fileInputs = {};   // id → <input>
const pending = {};      // id → resolve da Promise que espera
const queues = {};       // id → resultados que chegaram antes de alguém esperar

function ensureFileInput(id, multiple) {
    if (fileInputs[id]) return fileInputs[id];
    const input = document.createElement('input');
    input.type = 'file';
    input.multiple = !!multiple;
    // Sem "accept", o Android oferece câmera/fotos. Só com tipos de texto/arquivo ele vai direto ao
    // gerenciador de arquivos (Downloads, Drive, WhatsApp...), onde ficam os .nc/.mpf
    input.accept = ACCEPT;
    input.style.cssText = 'position:fixed;z-index:50;opacity:0;cursor:pointer;margin:0;padding:0;border:0;font-size:0';
    input.addEventListener('change', async () => {
        const files = Array.from(input.files || []);
        const result = [];
        for (const f of files) {
            try { result.push({ name: f.name, text: await f.text() }); } catch { }
        }
        input.value = ''; // permite escolher o mesmo arquivo de novo
        if (result.length === 0) return;
        const payload = JSON.stringify(result);
        if (pending[id]) {
            const resolve = pending[id];
            delete pending[id];
            resolve(payload);
        } else {
            (queues[id] = queues[id] || []).push(payload);
        }
    });
    document.body.appendChild(input);
    fileInputs[id] = input;
    return input;
}

/** Posiciona o campo de arquivo "id" sobre um botão (coordenadas da tela do Avalonia, em px CSS). */
export function placeFileInput(id, multiple, x, y, width, height, visible) {
    const input = ensureFileInput(id, multiple);
    input.ccPlace = [x, y];
    offsetFileInput(input);
    input.style.width = Math.max(0, width) + 'px';
    input.style.height = Math.max(0, height) + 'px';
    input.style.display = visible ? 'block' : 'none';
}

function offsetFileInput(input) {
    const host = document.getElementById('out');
    const r = host ? host.getBoundingClientRect() : { left: 0, top: 0 };
    input.style.left = (r.left + input.ccPlace[0]) + 'px';
    input.style.top = (r.top + input.ccPlace[1]) + 'px';
}

// A tela do app pode mudar de lugar sem o botão mudar (ex.: faixa "Voltar à aula" da Academy no topo): reposiciona
window.addEventListener('resize', () => Object.values(fileInputs).forEach(i => { if (i.ccPlace) offsetFileInput(i); }));

/** Espera a próxima escolha no campo "id": JSON [{name, text}]. */
export function nextPickedFiles(id) {
    const q = queues[id];
    if (q && q.length > 0) return Promise.resolve(q.shift());
    return new Promise(resolve => { pending[id] = resolve; });
}

// ───────────── Instalar como app (PWA) ─────────────
// O Chrome avisa (beforeinstallprompt) quando o site pode ser instalado; guardamos o aviso para
// mostrar o botão "Instalar" e abrir a janela de instalação quando o usuário tocar nele.
let installEvent = null;
window.addEventListener('beforeinstallprompt', e => { e.preventDefault(); installEvent = e; });
window.addEventListener('appinstalled', () => { installEvent = null; });

/** O navegador permite instalar agora? */
export function canInstall() {
    return installEvent !== null;
}

/** Abre a janela de instalação. Resolve com "accepted" ou "dismissed". */
export async function promptInstall() {
    if (!installEvent) return 'unavailable';
    const e = installEvent;
    installEvent = null;
    await e.prompt();
    const choice = await e.userChoice;
    return choice && choice.outcome ? choice.outcome : 'dismissed';
}

// ───────────── Memória do app (estado entre aberturas) e vibração ─────────────

/** Lê um valor guardado no aparelho (ou null). */
export function storageGet(key) {
    try { return localStorage.getItem(key); } catch { return null; }
}

/** Guarda um valor no aparelho (falha em silêncio se o navegador não deixar). */
export function storageSet(key, value) {
    try { localStorage.setItem(key, value); } catch { }
}

/** Vibração curta no toque (Android; no iPhone o navegador não vibra). */
/** WEB-GRAFICO-01: pede à plataforma (platform-ui.js) para voltar ao Início. */
export function goHome() {
    window.dispatchEvent(new CustomEvent('casillas:go-home'));
}

export function vibrate(ms) {
    try { if (navigator.vibrate) navigator.vibrate(ms); } catch { }
}

/** Chama o .NET quando o app vai para segundo plano (para salvar o estado na hora). */
export function onHidden(callback) {
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'hidden') callback();
    });
}

// ───────────── Biblioteca de programas (IndexedDB, fica no aparelho) ─────────────
// Cada registro: { path: "Pasta/Sub/arquivo.nc", kind: "file"|"folder", text, size, modified }

let dbPromise = null;
function db() {
    if (!dbPromise) {
        dbPromise = new Promise((resolve, reject) => {
            const req = indexedDB.open('casillas-code', 1);
            req.onupgradeneeded = () => req.result.createObjectStore('library', { keyPath: 'path' });
            req.onsuccess = () => resolve(req.result);
            req.onerror = () => reject(req.error);
        });
    }
    return dbPromise;
}

async function tx(mode, work) {
    const d = await db();
    return new Promise((resolve, reject) => {
        const t = d.transaction('library', mode);
        const store = t.objectStore('library');
        let result;
        Promise.resolve(work(store)).then(r => { result = r; });
        t.oncomplete = () => resolve(result);
        t.onerror = () => reject(t.error);
    });
}

function req(r) {
    return new Promise((resolve, reject) => { r.onsuccess = () => resolve(r.result); r.onerror = () => reject(r.error); });
}

/** Lista tudo (sem o texto): JSON [{path, kind, size, modified}]. */
export async function libList() {
    const all = await tx('readonly', store => req(store.getAll()));
    const when = ms => {
        try { return new Date(ms).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', year: '2-digit', hour: '2-digit', minute: '2-digit' }); }
        catch { return ''; }
    };
    return JSON.stringify((all || []).map(e => ({ path: e.path, kind: e.kind, size: e.size || 0, when: e.modified ? when(e.modified) : '' })));
}

/** Texto de um arquivo (ou null). */
export async function libRead(path) {
    const e = await tx('readonly', store => req(store.get(path)));
    return e && e.kind === 'file' ? e.text : null;
}

/** Grava (cria ou substitui) um arquivo. Cria as pastas do caminho. */
export async function libWrite(path, text) {
    const now = Date.now();
    await tx('readwrite', store => {
        const parts = path.split('/');
        for (let i = 1; i < parts.length; i++) {
            const folder = parts.slice(0, i).join('/');
            store.put({ path: folder, kind: 'folder', modified: now });
        }
        store.put({ path, kind: 'file', text, size: text.length, modified: now });
    });
    return true;
}

/** Cria uma pasta (vazia). */
export async function libMakeFolder(path) {
    await tx('readwrite', store => store.put({ path, kind: 'folder', modified: Date.now() }));
    return true;
}

/** Existe arquivo ou pasta com esse caminho? */
export async function libExists(path) {
    const e = await tx('readonly', store => req(store.get(path)));
    return !!e;
}

/** Exclui um arquivo, ou uma pasta com tudo dentro. */
export async function libDelete(path) {
    const all = await tx('readonly', store => req(store.getAllKeys()));
    await tx('readwrite', store => {
        for (const key of all) {
            if (key === path || key.startsWith(path + '/')) store.delete(key);
        }
    });
    return true;
}

/** Renomeia/move um arquivo ou pasta (com tudo dentro). Substitui o que já existir no destino. */
export async function libRename(from, to) {
    const all = await tx('readonly', store => req(store.getAll()));
    await tx('readwrite', store => {
        for (const e of all) {
            if (e.path === from || e.path.startsWith(from + '/')) {
                store.delete(e.path);
                store.put({ ...e, path: to + e.path.substring(from.length), modified: Date.now() });
            }
        }
    });
    return true;
}

/** Compartilha (Android: WhatsApp, Drive, e-mail...) ou baixa os arquivos. files = JSON [{name, text}]. */
export async function shareFiles(filesJson, title) {
    const items = JSON.parse(filesJson);
    const files = items.map(i => new File([i.text], i.name, { type: 'text/plain' }));
    try {
        if (navigator.canShare && navigator.canShare({ files })) {
            await navigator.share({ files, title: title || 'Programas CNC' });
            return 'shared';
        }
    } catch (e) {
        if (e && e.name === 'AbortError') return 'cancelled';
    }
    // Sem compartilhamento: baixa um por um (vão para a pasta Downloads)
    for (const f of files) {
        const url = URL.createObjectURL(f);
        const a = document.createElement('a');
        a.href = url;
        a.download = f.name;
        document.body.appendChild(a);
        a.click();
        a.remove();
        setTimeout(() => URL.revokeObjectURL(url), 4000);
    }
    return 'downloaded';
}

// ───────────── Diálogos nativos (o teclado do celular funciona neles) ─────────────

function dialogShell(titleText) {
    const overlay = document.createElement('div');
    overlay.style.cssText = 'position:fixed;inset:0;z-index:9998;display:flex;align-items:center;justify-content:center;' +
        'background:rgba(0,0,0,.55);padding:16px;font-family:system-ui,-apple-system,Roboto,sans-serif';
    const box = document.createElement('div');
    box.style.cssText = 'width:100%;max-width:420px;background:#161b22;color:#e6edf3;border:1px solid #30363d;' +
        'border-radius:14px;padding:18px;display:flex;flex-direction:column;gap:14px;box-shadow:0 12px 40px rgba(0,0,0,.5)';
    const title = document.createElement('div');
    title.textContent = titleText;
    title.style.cssText = 'font-weight:600;font-size:16px;line-height:1.35';
    box.appendChild(title);
    overlay.appendChild(box);
    return { overlay, box };
}

function dialogButtons(box, cancelText, okText, danger) {
    const row = document.createElement('div');
    row.style.cssText = 'display:flex;justify-content:flex-end;gap:8px';
    const mk = (t, primary) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.textContent = t;
        b.style.cssText = 'min-height:40px;padding:8px 16px;border-radius:9px;font-size:15px;cursor:pointer;' +
            (primary ? (danger ? 'background:#da3633;color:#fff;border:1px solid #da3633;font-weight:600'
                               : 'background:#f0883e;color:#0d1117;border:1px solid #f0883e;font-weight:600')
                     : 'background:transparent;color:#c9d1d9;border:1px solid #30363d');
        return b;
    };
    const cancel = mk(cancelText, false);
    const ok = mk(okText, true);
    row.append(cancel, ok);
    box.appendChild(row);
    return { cancel, ok };
}

/** Pede um texto (nome de arquivo/pasta). Resolve com o texto ou null. */
export function promptText(titleText, initial, okText) {
    return new Promise(resolve => {
        const { overlay, box } = dialogShell(titleText);
        const input = document.createElement('input');
        input.type = 'text';
        input.value = initial || '';
        input.setAttribute('autocapitalize', 'characters');
        input.setAttribute('autocorrect', 'off');
        input.spellcheck = false;
        input.style.cssText = 'font-size:16px;padding:10px 12px;border-radius:9px;border:1px solid #30363d;background:#0d1117;color:#e6edf3;outline:none';
        box.appendChild(input);
        const { cancel, ok } = dialogButtons(box, 'Cancelar', okText || 'OK', false);
        document.body.appendChild(overlay);
        const close = v => { overlay.remove(); resolve(v); };
        cancel.addEventListener('click', () => close(null));
        ok.addEventListener('click', () => close(input.value.trim() || null));
        input.addEventListener('keydown', e => { if (e.key === 'Enter') close(input.value.trim() || null); });
        input.focus();
        const dot = input.value.lastIndexOf('.');
        input.setSelectionRange(0, dot > 0 ? dot : input.value.length);
    });
}

/** Pergunta sim/não. Resolve com true/false. */
export function confirmBox(message, okText, danger) {
    return new Promise(resolve => {
        const { overlay, box } = dialogShell(message);
        const { cancel, ok } = dialogButtons(box, 'Cancelar', okText || 'OK', !!danger);
        document.body.appendChild(overlay);
        const close = v => { overlay.remove(); resolve(v); };
        cancel.addEventListener('click', () => close(false));
        ok.addEventListener('click', () => close(true));
    });
}

export function editMachiningSetup(json, hasMyTools, context) { return import('./setup-ui.js').then(m => m.openSetup(json, hasMyTools, context)); }
export function openCam(catalogJson, generate, lastJson) { return import('./cam-ui.js').then(m => m.openCam(catalogJson, generate, lastJson)); }
export function openGenerators(catalogJson, generate, lastJson) { return import('./generators-ui.js').then(m => m.openGenerators(catalogJson, generate, lastJson)); }
/** Plataforma (platform-ui.js): avisa o .NET quando a pessoa escolhe Academy ou Macro; entrega o que ficou pendente. */
export function onPlatform(callback) {
    const p = (window.casillasPlatform = window.casillasPlatform || { handler: null, pending: [] });
    p.handler = callback;
    const waiting = p.pending.splice(0);
    waiting.forEach(id => callback(id));
}
export function openOptimizer(call, programText, programName) { return import('./optimizer-ui.js').then(m => m.openOptimizer(call, programText, programName)); }
/** Um programa entrou no editor: avisa as telas em HTML (a Academy usa para tirar a faixa "Voltar à aula"). */
export function programLoaded(name) { window.dispatchEvent(new CustomEvent('casillas:program-loaded', { detail: { name } })); }
export function openAcademy(call) { return import('./academy-ui.js').then(m => m.openAcademy(call)); }

/** Tema CMYK: cor de destaque dos elementos HTML (painel, barra de simulação). */
export function setAccent(color) {
    document.documentElement.style.setProperty('--cc-accent', color);
}

// ---- Tema CMYK para todos os módulos em HTML (Início, Macro, Academy, Otimizador, Ferramentas, rodapé) ----
// As cores desses módulos estão escritas dentro de cada arquivo; em vez de reescrever todas, o tema
// sobrepõe as cores conhecidas (estilos em linha e folhas de estilo) quando o CMYK está ligado.
const CMYK_MAP = {
    // fundos
    '13,17,23': '#0b1418', '22,27,34': '#13242b', '19,26,34': '#10222a', '10,15,20': '#081013', '16,27,38': '#112a33',
    '28,39,56': '#10303b',
    // bordas
    '48,54,61': '#24414c', '48,61,75': '#2a4a57', '74,86,101': '#3e6270',
    // destaque laranja -> ciano
    '240,136,62': '#00aeef', '255,180,84': '#4fc9f5', '180,91,31': '#0083b8', '255,215,168': '#bfeaff',
    // azul -> magenta
    '88,166,255': '#ec008c', '124,196,255': '#ff4db0',
};
const CMYK_PROPS = ['background', 'background-color', 'color', 'border-color', 'border-top-color', 'border-bottom-color', 'border-left-color', 'border-right-color', 'outline-color', 'caret-color', 'fill', 'stroke'];
let cmykOn = false, cmykBusy = false, cmykWatch = null;

function cmykKey(value) {
    const m = /^rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*(?:,\s*[\d.]+\s*)?\)$/.exec(value.trim());
    return m ? m[1] + ',' + m[2] + ',' + m[3] : null;
}

function buildCmyk() {
    if (cmykBusy) return;
    cmykBusy = true;
    try {
        let el = document.getElementById('cc-cmyk');
        if (!el) { el = document.createElement('style'); el.id = 'cc-cmyk'; document.head.appendChild(el); }
        let css = '';
        // estilos em linha: o navegador os escreve como "prop: rgb(r, g, b)"
        for (const [key, to] of Object.entries(CMYK_MAP)) {
            const rgb = 'rgb(' + key.split(',').join(', ') + ')';
            css += `html[data-cc-cmyk] [style*="background: ${rgb}"],html[data-cc-cmyk] [style*="background-color: ${rgb}"]{background-color:${to}!important}`;
            css += `html[data-cc-cmyk] :is([style^="color: ${rgb}"],[style*="; color: ${rgb}"]){color:${to}!important}`;
            css += `html[data-cc-cmyk] :is([style*="solid ${rgb}"],[style*="border-color: ${rgb}"]){border-color:${to}!important}`;
        }
        // ícones SVG com a cor no atributo
        css += 'html[data-cc-cmyk] [stroke="#ffb454"],html[data-cc-cmyk] [stroke="#f0883e"]{stroke:#4fc9f5!important}';
        css += 'html[data-cc-cmyk] [fill="#ffb454"],html[data-cc-cmyk] [fill="#f0883e"]{fill:#4fc9f5!important}';
        // folhas de estilo (classes)
        for (const sheet of Array.from(document.styleSheets)) {
            if (sheet.ownerNode === el) continue;
            let rules;
            try { rules = sheet.cssRules; } catch { continue; }
            const walk = (list) => {
                for (const r of Array.from(list)) {
                    if (r.cssRules && !r.style) { walk(r.cssRules); continue; }
                    if (!r.style || !r.selectorText) continue;
                    let decl = '';
                    for (const p of CMYK_PROPS) {
                        const v = r.style.getPropertyValue(p);
                        const k = v && cmykKey(v);
                        if (k && CMYK_MAP[k]) decl += `${p === 'background' ? 'background-color' : p}:${CMYK_MAP[k]}!important;`;
                    }
                    if (decl) css += r.selectorText.split(',').map(s => 'html[data-cc-cmyk] ' + s.trim()).join(',') + '{' + decl + '}';
                }
            };
            walk(rules);
        }
        el.textContent = css;
    } finally { cmykBusy = false; }
}

export function setCmyk(on) {
    cmykOn = !!on;
    if (cmykOn) {
        document.documentElement.setAttribute('data-cc-cmyk', '1');
        buildCmyk();
        if (!cmykWatch) {
            // módulos criam suas folhas de estilo ao abrir: refaz a sobreposição quando aparecerem
            cmykWatch = new MutationObserver((muts) => {
                if (cmykBusy || !cmykOn) return;
                if (muts.some(m => Array.from(m.addedNodes).some(n => n.nodeName === 'STYLE' && n.id !== 'cc-cmyk'))) buildCmyk();
            });
            cmykWatch.observe(document.head, { childList: true });
            cmykWatch.observe(document.body, { childList: true, subtree: true });
        }
    } else {
        document.documentElement.removeAttribute('data-cc-cmyk');
    }
}

/** Atalho do tema no rodapé (platform-ui.js): alterna o CMYK em qualquer módulo e avisa o .NET. */
let cmykHandler = null;
export function onCmyk(callback) { cmykHandler = callback; }
window.addEventListener('casillas:cmyk-toggle', () => {
    const on = storageGet('cc.cmyk') !== '1';
    storageSet('cc.cmyk', on ? '1' : '0');
    setCmyk(on);
    if (cmykHandler) cmykHandler(on);
});
