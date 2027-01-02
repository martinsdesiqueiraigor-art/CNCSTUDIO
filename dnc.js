// DNC-01: porta serial (RS-232 por adaptador USB) pelo navegador (Web Serial).
// O texto já vem pronto do C# (CncStudio.Core.Dnc.DncText.Prepare): aqui só se abre a porta e se movem bytes.
// Web Serial só tem fluxo "none" ou "hardware" (RTS/CTS); o XON/XOFF é feito aqui: DC3 (0x13) pausa, DC1 (0x11) retoma.
// Envio em blocos com ritmo da velocidade da porta, para o buffer do adaptador não despejar muita coisa depois do XOFF.

const XON = 0x11, XOFF = 0x13;
let port = null;        // porta escolhida (fica lembrada enquanto a página está aberta)
let stopRequested = false;
let busy = false;

const sleep = ms => new Promise(r => setTimeout(r, ms));

/** True quando o navegador tem porta serial (Chrome/Edge no PC; Chrome do Android 148+). */
export function supported() {
  return typeof navigator !== 'undefined' && !!navigator.serial;
}

function describe(p) {
  if (!p) return '';
  const i = p.getInfo ? p.getInfo() : {};
  const hex = n => (n ?? 0).toString(16).padStart(4, '0');
  const chips = { '1a86': 'CH340', '0403': 'FTDI', '067b': 'PL2303', '10c4': 'CP210x', '303a': 'ESP32' };
  if (i.usbVendorId === undefined) return 'Porta serial';
  const chip = chips[hex(i.usbVendorId)];
  return 'USB-Serial' + (chip ? ` (${chip})` : ` (${hex(i.usbVendorId)}:${hex(i.usbProductId)})`);
}

/** Porta já autorizada antes (sem perguntar). "" = nenhuma. */
export async function knownPort() {
  if (!supported()) return '';
  if (!port) {
    try {
      const ports = await navigator.serial.getPorts();
      if (ports.length > 0) port = ports[0];
    } catch { /* sem permissão */ }
  }
  return describe(port);
}

/** Pede ao usuário a porta (janela do navegador). "" = cancelou. */
export async function choosePort() {
  if (!supported()) return '';
  try {
    port = await navigator.serial.requestPort();
    return describe(port);
  } catch {
    return '';
  }
}

/** Pede para parar o envio ou a recepção em andamento. */
export function stop() { stopRequested = true; }

function openOptions(o) {
  return {
    baudRate: o.baudRate,
    dataBits: o.dataBits,
    parity: o.parity,          // 'none' | 'even' | 'odd'
    stopBits: o.stopBits,
    flowControl: o.flow === 'rtscts' ? 'hardware' : 'none',
    bufferSize: 4096,
  };
}

/** Segundos que um byte leva na linha (start + dados + paridade + stop). */
function byteSeconds(o) {
  return (1 + o.dataBits + (o.parity === 'none' ? 0 : 1) + o.stopBits) / o.baudRate;
}

function decode(base64) {
  const bin = atob(base64);
  const out = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
  return out;
}

function encode(bytes) {
  let s = '';
  for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x8000));
  return btoa(s);
}

async function open(o) {
  if (!port) throw new Error('Nenhuma porta escolhida.');
  if (busy) throw new Error('A porta já está em uso.');
  busy = true;
  stopRequested = false;
  try {
    await port.open(openOptions(o));
  } catch (e) {
    busy = false;
    throw new Error('Não abriu a porta: ' + (e && e.message ? e.message : e) + ' (outro programa usando? cabo solto?)');
  }
}

async function close(reader, writer) {
  try { if (reader) { await reader.cancel(); reader.releaseLock(); } } catch { /* já fechado */ }
  try { if (writer) { writer.releaseLock(); } } catch { /* já fechado */ }
  try { await port.close(); } catch { /* já fechado */ }
  busy = false;
}

/**
 * Envia os bytes (base64). optionsJson: {baudRate, dataBits, parity, stopBits, flow: 'none'|'xonxoff'|'rtscts', blockSize, pauseWarningSeconds}.
 * onProgress(bytesEnviados, estado): estado 0 = enviando, 1 = máquina pediu pausa, 2 = pausa longa (avisar).
 * Resultado: "ok", "parado" ou "erro: ...".
 */
export async function send(base64, optionsJson, onProgress) {
  const o = JSON.parse(optionsJson);
  const data = decode(base64);
  try { await open(o); } catch (e) { return 'erro: ' + e.message; }
  let reader = null, writer = null, paused = false, readLoop = null;
  try {
    // Leitor só para o XON/XOFF (o resto que chega é ignorado)
    if (o.flow === 'xonxoff' && port.readable) {
      reader = port.readable.getReader();
      readLoop = (async () => {
        try {
          for (;;) {
            const { value, done } = await reader.read();
            if (done) break;
            for (const b of value) {
              if (b === XOFF) paused = true;
              else if (b === XON) paused = false;
            }
          }
        } catch { /* porta fechada */ }
      })();
    }
    writer = port.writable.getWriter();
    const perByte = byteSeconds(o) * 1000;
    const block = Math.max(1, o.blockSize | 0);
    let sent = 0;
    let lineBusyUntil = performance.now(); // quando a linha termina de transmitir o que já foi entregue
    onProgress(0, 0);
    while (sent < data.length) {
      // Pausa pedida pela máquina (XOFF ou CTS desligado)
      let pausedSince = 0;
      for (;;) {
        if (stopRequested) break;
        let hold = paused;
        if (o.flow === 'rtscts') {
          try { hold = !(await port.getSignals()).clearToSend; } catch { hold = false; }
        }
        if (!hold) break;
        if (!pausedSince) pausedSince = performance.now();
        const long = performance.now() - pausedSince > o.pauseWarningSeconds * 1000;
        onProgress(sent, long ? 2 : 1);
        await sleep(50);
      }
      if (stopRequested) break;
      // Ritmo: no máximo um bloco na fila do adaptador
      const now = performance.now();
      if (lineBusyUntil > now) await sleep(lineBusyUntil - now);
      const chunk = data.subarray(sent, Math.min(data.length, sent + block));
      await writer.write(chunk);
      lineBusyUntil = Math.max(performance.now(), lineBusyUntil) + chunk.length * perByte;
      sent += chunk.length;
      onProgress(sent, 0);
    }
    if (stopRequested) {
      try { await writer.abort(); } catch { /* nada */ }
      writer = null;
      return 'parado';
    }
    // Espera a linha terminar de transmitir antes de fechar
    const rest = lineBusyUntil - performance.now();
    if (rest > 0) await sleep(rest + 50);
    return 'ok';
  } catch (e) {
    return 'erro: ' + (e && e.message ? e.message : e);
  } finally {
    await close(reader, writer);
    if (readLoop) await readLoop;
  }
}

/** Conta linhas que começam com % (ignorando nulos, espaços e DC1–DC4): 2 = o programa fechou. */
function percentLines(bytes) {
  let count = 0, lineStart = true;
  for (const raw of bytes) {
    const b = raw & 0x7f;
    if (b === 0x0a || b === 0x0d) { lineStart = true; continue; }
    if (b === 0 || b === 0x20 || (b >= 0x11 && b <= 0x14)) continue;
    if (lineStart && b === 0x25) count++;
    lineStart = false;
  }
  return count;
}

/**
 * Recebe da máquina. optionsJson: {baudRate, dataBits, parity, stopBits, flow, receiveEnd: 'marker'|'silence', silenceSeconds}.
 * Termina no 2º % (marker), depois de silenceSeconds sem nada (silence) ou no Parar. onProgress(bytesRecebidos).
 * Resultado: "ok:<base64>", "parado:<base64>" (o que chegou até o Parar) ou "erro: ...".
 */
export async function receive(optionsJson, onProgress) {
  const o = JSON.parse(optionsJson);
  try { await open(o); } catch (e) { return 'erro: ' + e.message; }
  const parts = [];
  let total = 0, lastData = 0, reader = null, finished = false;
  try {
    if (o.flow === 'rtscts') { try { await port.setSignals({ requestToSend: true, dataTerminalReady: true }); } catch { /* nada */ } }
    reader = port.readable.getReader();
    const readLoop = (async () => {
      try {
        for (;;) {
          const { value, done } = await reader.read();
          if (done) break;
          parts.push(value);
          total += value.length;
          lastData = performance.now();
          onProgress(total);
        }
      } catch { /* cancelado */ }
    })();
    for (;;) {
      await sleep(100);
      if (stopRequested) break;
      const all = joined(parts, total);
      if (o.receiveEnd === 'marker' && percentLines(all) >= 2) { finished = true; break; }
      if (o.receiveEnd === 'silence' && total > 0 && performance.now() - lastData > o.silenceSeconds * 1000) { finished = true; break; }
    }
    try { await reader.cancel(); } catch { /* nada */ }
    await readLoop;
    reader.releaseLock();
    reader = null;
    return (finished ? 'ok:' : 'parado:') + encode(joined(parts, total));
  } catch (e) {
    return 'erro: ' + (e && e.message ? e.message : e);
  } finally {
    await close(reader, null);
  }
}

function joined(parts, total) {
  const all = new Uint8Array(total);
  let at = 0;
  for (const p of parts) { all.set(p, at); at += p.length; }
  return all;
}

/**
 * Testar cabo: com um jumper entre os pinos 2 e 3 do adaptador, o que sai volta. optionsJson = ajustes da porta.
 * Resultado: "ok", "nada voltou" ou "voltou diferente: ...", ou "erro: ...".
 */
export async function loopback(optionsJson) {
  const o = JSON.parse(optionsJson);
  const text = 'CASILLAS TESTE 0123456789 G01 X-12.5 Z3.\r\n';
  const out = new TextEncoder().encode(text);
  try { await open(o); } catch (e) { return 'erro: ' + e.message; }
  let reader = null, writer = null;
  try {
    reader = port.readable.getReader();
    writer = port.writable.getWriter();
    const parts = [];
    let total = 0;
    const readLoop = (async () => {
      try {
        for (;;) {
          const { value, done } = await reader.read();
          if (done) break;
          parts.push(value); total += value.length;
        }
      } catch { /* cancelado */ }
    })();
    await writer.write(out);
    const deadline = performance.now() + 1500 + out.length * byteSeconds(o) * 1000;
    while (total < out.length && performance.now() < deadline) await sleep(50);
    try { await reader.cancel(); } catch { /* nada */ }
    await readLoop;
    const back = new TextDecoder().decode(joined(parts, total));
    if (total === 0) return 'nada voltou';
    return back === text ? 'ok' : 'voltou diferente: ' + JSON.stringify(back.slice(0, 60));
  } catch (e) {
    return 'erro: ' + (e && e.message ? e.message : e);
  } finally {
    await close(reader, writer);
  }
}
