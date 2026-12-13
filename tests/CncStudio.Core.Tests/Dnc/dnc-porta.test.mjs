// DNC-01 S2: teste da porta (wwwroot/dnc.js) com uma porta serial falsa. Rodar: node --test tests/CncStudio.Core.Tests/Dnc/dnc-porta.test.mjs
// Não entra no CI (o CI só roda dotnet); a Volta da DNC-01 diz como foi rodado.
import test from 'node:test';
import assert from 'node:assert/strict';

class FakePort {
  constructor({ echo = false } = {}) {
    this.echo = echo; this.written = []; this.opened = null; this.closed = 0;
    this.feed = null;
  }
  getInfo() { return { usbVendorId: 0x1a86, usbProductId: 0x7523 }; }
  async open(o) {
    this.opened = o;
    this.readable = new ReadableStream({ start: c => { this.feed = c; } });
    this.writable = new WritableStream({ write: chunk => {
      this.written.push(...chunk);
      if (this.echo) this.feed.enqueue(new Uint8Array(chunk));
      if (this.onWrite) this.onWrite(this.written.length);
    } });
  }
  async close() { this.closed++; }
  push(bytes) { this.feed.enqueue(new Uint8Array(bytes)); }
  async getSignals() { return { clearToSend: true }; }
  async setSignals() {}
}

let current;
Object.defineProperty(globalThis, 'navigator', { value: { serial: {
  requestPort: async () => current, getPorts: async () => (current ? [current] : []),
} }, configurable: true });

const dnc = await import('../../../src/CncStudio.Web/wwwroot/dnc.js');
const opts = { baudRate: 115200, dataBits: 8, parity: 'none', stopBits: 1, flow: 'xonxoff', blockSize: 16, pauseWarningSeconds: 0.2 };
const b64 = s => Buffer.from(s, 'latin1').toString('base64');

test('escolhe a porta e mostra o chip', async () => {
  current = new FakePort();
  assert.equal(await dnc.choosePort(), 'USB-Serial (CH340)');
  assert.equal(await dnc.knownPort(), 'USB-Serial (CH340)');
});

test('envia tudo, em blocos, com os ajustes do perfil', async () => {
  current = new FakePort(); await dnc.choosePort();
  const text = '%\nO1001\n' + 'G01 X10. Z-5.\n'.repeat(20) + '%\n';
  const states = [];
  const r = await dnc.send(b64(text), JSON.stringify(opts), (n, s) => states.push([n, s]));
  assert.equal(r, 'ok');
  assert.equal(Buffer.from(current.written).toString('latin1'), text);
  assert.equal(current.opened.baudRate, 115200);
  assert.equal(current.opened.flowControl, 'none');
  assert.equal(states.at(-1)[0], text.length);
  assert.equal(current.closed, 1);
});

test('XOFF pausa, avisa pausa longa e XON retoma', async () => {
  current = new FakePort(); await dnc.choosePort();
  const text = 'X'.repeat(200);
  let paused = false;
  current.onWrite = n => { if (n >= 32 && !paused) { paused = true; current.push([0x13]); setTimeout(() => current.push([0x11]), 400); } };
  const states = [];
  const r = await dnc.send(b64(text), JSON.stringify(opts), (n, s) => states.push([n, s]));
  assert.equal(r, 'ok');
  assert.equal(current.written.length, 200);
  assert.ok(states.some(([, s]) => s === 1), 'mostrou pausa');
  assert.ok(states.some(([, s]) => s === 2), 'avisou pausa longa');
  const firstPause = states.find(([, s]) => s === 1)[0];
  assert.ok(firstPause <= 48, 'parou logo depois do XOFF (até 1 bloco a mais): ' + firstPause);
});

test('Parar no meio corta o envio', async () => {
  current = new FakePort(); await dnc.choosePort();
  current.onWrite = n => { if (n >= 32) { current.push([0x13]); setTimeout(() => dnc.stop(), 100); current.onWrite = null; } };
  const r = await dnc.send(b64('Y'.repeat(500)), JSON.stringify(opts), () => {});
  assert.equal(r, 'parado');
  assert.ok(current.written.length < 500);
  assert.equal(current.closed, 1);
});

test('recebe até o segundo %', async () => {
  current = new FakePort(); await dnc.choosePort();
  setTimeout(() => current.push([0, 0, ...Buffer.from('%\r\nO0001\r\n')]), 50);
  setTimeout(() => current.push([...Buffer.from('M30\r\n%\r\n')]), 200);
  const r = await dnc.receive(JSON.stringify({ ...opts, receiveEnd: 'marker' }), () => {});
  assert.ok(r.startsWith('ok:'), r);
  assert.equal(Buffer.from(r.slice(3), 'base64').toString('latin1'), '\0\0%\r\nO0001\r\nM30\r\n%\r\n');
});

test('recebe até o silêncio', async () => {
  current = new FakePort(); await dnc.choosePort();
  setTimeout(() => current.push([...Buffer.from(':G54\r\n:M30\r\n')]), 50);
  const r = await dnc.receive(JSON.stringify({ ...opts, receiveEnd: 'silence', silenceSeconds: 0.3 }), () => {});
  assert.equal(Buffer.from(r.slice(3), 'base64').toString('latin1'), ':G54\r\n:M30\r\n');
});

test('Testar cabo: jumper devolve igual; sem jumper avisa', async () => {
  current = new FakePort({ echo: true }); await dnc.choosePort();
  assert.equal(await dnc.loopback(JSON.stringify(opts)), 'ok');
  current = new FakePort(); await dnc.choosePort();
  assert.equal(await dnc.loopback(JSON.stringify(opts)), 'nada voltou');
});
