// the programs of the stack: both servers, the console applications of the devices and the requests of the panel
import { spawn, spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

export const folder = path.join(process.env.LOCALAPPDATA, 'Temp', 'dara-scenarios');
export const apiUrl = 'http://localhost:15873';
const storageUrl = 'http://127.0.0.1:15890';
export const commit = fs.readFileSync(path.join(folder, 'commit.txt'), 'utf8').trim();
export const plugin = (name, file = `${name}.dll`) => path.join(folder, 'plugins', name, file);

// the key of the model comes from the environment of this process and goes to the server only through its API
export const modelKey = process.env.GEMINI_API_KEY ?? '';
delete process.env.GEMINI_API_KEY;

export const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

export async function until(probe, ms = 30000, step = 300) {
  for (const end = Date.now() + ms; Date.now() < end; await sleep(step)) {
    const value = await probe();
    if (value) return value;
  }
  return null;
}

// ---- the servers

const password = readOrCreate('password.txt', () => randomBytes(12).toString('hex'));
const environment = {
  ...process.env,
  ASPNETCORE_ENVIRONMENT: 'Development',
  DOTNET_ENVIRONMENT: 'Development',
  ConnectionStrings__Dara: 'Server=(localdb)\\DaraScenarios;Integrated Security=true;TrustServerCertificate=true',
  ServerAdminLogin: 'admin',
  ServerAdminEmail: 'admin@dara.local',
  ServerAdminPassword: password,
  Seed__Accounts__Password: password,
  Seed__Providers__Gemini__ApiKey: '',
  Storage__DefaultServer__Url: `${storageUrl}/dara-plugins`,
  Storage__ApiKeys__0: readOrCreate('storage-key.txt', () => randomBytes(24).toString('hex')),
  Storage__Root: path.join(folder, 'storage'),
  Modules__Groups__ApiKeyProtection__Key: readOrCreate('protection-key.txt', () => randomBytes(32).toString('base64')),
  Jwt__SigningKey: readOrCreate('signing-key.txt', () => randomBytes(48).toString('base64')),
  // the file server of the stack is on this computer, the server refuses such an address without this entry
  Modules__Plugins__Outbound__AllowedPrivateHosts__0: storageUrl.replace('http://', ''),
  // one script stands for many people, so the limits of requests a minute are higher
  Auth__ClientCodePermitsPerMinute: '100',
  Auth__JoinCodePermitsPerMinute: '100',
  Auth__PasswordPermitsPerMinute: '100',
  Auth__PasswordPermitsPerMinuteOfAddress: '1000',
  Auth__CurrentPasswordPermitsPerMinute: '100',
  Auth__PromptPermitsPerMinute: '1000',
};
const hosts = {};

function readOrCreate(name, create) {
  const file = path.join(folder, name);
  if (!fs.existsSync(file)) fs.writeFileSync(file, create());
  return fs.readFileSync(file, 'utf8');
}

const programFolder = (area, name) => path.join(folder, 'build', area, name, 'Release', 'net10.0');

function startHost(name, url) {
  const cwd = programFolder('Api', name);
  const log = fs.createWriteStream(path.join(folder, 'logs', `${name}.log`), { flags: 'a' });
  const host = spawn(path.join(cwd, `${name}.exe`), ['--urls', url], { cwd, env: environment, windowsHide: true });
  host.stdout.pipe(log, { end: false });
  host.stderr.pipe(log, { end: false });
  host.startedAt = new Date().toISOString();
  hosts[name] = host;
  return host;
}

export async function startApi() {
  const host = startHost('Dara.Api', apiUrl);
  const ready = await until(async () => {
    try { return (await fetch(`${apiUrl}/health`)).ok; } catch { return false; }
  });
  if (!ready) throw new Error('Dara.Api did not start');
  return host;
}

export async function startServers() {
  const cwd = programFolder('tools', 'Dara.MigrationService');
  const migration = spawnSync(path.join(cwd, 'Dara.MigrationService.exe'), ['--seed', 'dev'],
    { cwd, env: environment, encoding: 'utf8' });
  if (migration.status !== 0) throw new Error(`migrations: ${migration.stdout}${migration.stderr}`);
  startHost('Dara.Storage.Api', storageUrl);
  await until(async () => { try { return await fetch(storageUrl); } catch { return false; } });
  return startApi();
}

export const api = () => hosts['Dara.Api'];
export const apiLog = () => fs.readFileSync(path.join(folder, 'logs', 'Dara.Api.log'), 'utf8');

// ends the process at once, the server gets no chance to close anything
export async function killHost(name) {
  const host = hosts[name];
  if (!host || host.exitCode !== null) return;
  const exited = new Promise(resolve => host.once('exit', resolve));
  host.kill();
  await exited;
}

export async function stopAll() {
  for (const device of [...consoles]) await device.kill();
  await killHost('Dara.Api');
  await killHost('Dara.Storage.Api');
}

// ---- the requests of the panel

const cookies = {};
const forms = {};
const cookiesOf = response => response.headers.getSetCookie().map(cookie => cookie.split(';')[0]).join('; ');

export async function signIn(user) {
  const response = await fetch(`${apiUrl}/auth/account/login`, {
    method: 'POST',
    headers: { 'content-type': 'application/json', origin: apiUrl },
    body: JSON.stringify({ login: user, password }),
  });
  if (!response.ok) throw new Error(`sign in ${user}: ${response.status}`);
  cookies[user] = cookiesOf(response);
}

// any answer of the server; user null is a request without an account
export async function request(user, method, url, body) {
  const headers = { origin: apiUrl, cookie: cookies[user] ?? '' };
  if (body !== undefined && !(body instanceof FormData)) {
    headers['content-type'] = 'application/json';
    body = JSON.stringify(body);
  }
  const response = await fetch(apiUrl + url, { method, headers, body });
  const text = await response.text();
  let json = null;
  try { json = JSON.parse(text); } catch { /* no body */ }
  return { status: response.status, refused: response.status >= 400 && response.status < 500, text, json };
}

// a request that has to work
export async function send(user, method, url, body) {
  const response = await request(user, method, url, body);
  if (response.status >= 300) throw new Error(`${method} ${url} as ${user}: ${response.status} ${response.text.slice(0, 300)}`);
  return response.json;
}

export async function upload(user, url, file, name) {
  if (!forms[user]) {
    const response = await fetch(`${apiUrl}/account/antiforgery`, { headers: { origin: apiUrl, cookie: cookies[user] } });
    cookies[user] += `; ${cookiesOf(response)}`;
    forms[user] = await response.json();
  }
  const form = new FormData();
  form.append(forms[user].formFieldName, forms[user].requestToken);
  if (name) form.append('name', name);
  form.append('file', new Blob([fs.readFileSync(file)]), path.basename(file));
  const documentation = file.replace(/\.dll$/, '.documentation.json');
  if (fs.existsSync(documentation)) form.append('documentation', fs.readFileSync(documentation, 'utf8'));
  return request(user, 'POST', url, form);
}

// the signals of the hub as the panel gets them
export async function openHub(user) {
  const headers = { origin: apiUrl, cookie: cookies[user] };
  const negotiation = await (await fetch(`${apiUrl}/app/negotiate?negotiateVersion=1`, { method: 'POST', headers })).json();
  const socket = new WebSocket(`${apiUrl.replace('http', 'ws')}/app?id=${negotiation.connectionToken}`, { headers });
  const signals = [];
  socket.addEventListener('message', event => {
    for (const text of String(event.data).split('\x1e').filter(Boolean)) {
      const message = JSON.parse(text);
      if (message.type === 1) signals.push({ name: message.target, text: JSON.stringify(message.arguments) });
    }
  });
  await new Promise((resolve, reject) => { socket.addEventListener('open', resolve); socket.addEventListener('error', reject); });
  socket.send('{"protocol":"json","version":1}\x1e');
  const ping = setInterval(() => socket.send('{"type":6}\x1e'), 4000);
  await sleep(400);
  return { signals, close: () => { clearInterval(ping); socket.close(); } };
}

// ---- the console application of a device

const consoles = new Set();

export class Device {
  // registration has the code and the name of a new device, without it the instance signs in with its stored data
  constructor(instance, options, registration) {
    const cwd = programFolder('Clients', 'Dara.Clients.Cli');
    const register = registration ? ['--register-code', '-', '--name', registration.name] : [];
    this.instance = instance;
    this.options = options;
    this.name = registration?.name;
    this.registrationCode = registration?.code;
    this.output = '';
    this.process = spawn(path.join(cwd, 'Dara.Clients.Cli.exe'),
      ['--instance', instance, '--server', apiUrl, ...register, ...options], { cwd, windowsHide: true });
    const add = data => {
      this.output += data;
      fs.appendFileSync(path.join(folder, 'logs', `${instance}.log`), data);
    };
    this.process.stdout.on('data', add);
    this.process.stderr.on('data', add);
    if (registration) this.process.stdin.write(`${registration.code}\n`);
    consoles.add(this);
    this.process.once('exit', () => consoles.delete(this));
  }

  get isRunning() { return this.process.exitCode === null && this.process.signalCode === null; }

  // types a command and returns what the console printed in the given time
  async type(command, ms = 1200) {
    const from = this.output.length;
    this.process.stdin.write(`${command}\n`);
    await sleep(ms);
    return this.output.slice(from);
  }

  async kill() {
    if (!this.isRunning) return;
    const exited = new Promise(resolve => this.process.once('exit', resolve));
    this.process.kill();
    await exited;
  }

  files() {
    const data = path.join(process.env.LOCALAPPDATA, 'Dara', this.instance);
    return fs.readdirSync(data, { recursive: true }).map(file => path.join(data, file)).filter(file => fs.statSync(file).isFile());
  }
}
