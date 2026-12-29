// what the scenarios start from: accounts, devices, groups, plugins and prompts to the agent of a group
import { Device, folder, modelKey, plugin, request, send, signIn, sleep, until, upload } from './stack.mjs';
import path from 'node:path';

const accounts = ['admin', 'bob', 'carol'];
const userIds = {};
const start = Date.now().toString(36);
let created = 0;
let model;
let configurationId;

// the provider gave no plan (no connection, a limit of requests): nothing that a scenario checks has happened
export class NoPlanError extends Error {}

export const userId = user => userIds[user];
export const nextNumber = () => ++created;
export const resultFile = name => path.join(folder, 'logs', `${name}-${start}-${nextNumber()}.txt`).replaceAll('\\', '/');

export async function signInAll(modelName) {
  model = modelName;
  for (const user of accounts) {
    await signIn(user);
    userIds[user] = (await send(user, 'GET', '/clients')).items.find(client => client.isMain).userId;
  }
  configurationId = await newConfiguration('Gemini', modelKey);
}

export async function newConfiguration(name, key) {
  const { apiKeyId } = await send('admin', 'POST', `/users/${userIds.admin}/agent-api-keys`,
    { name: `${name} ${start}`, providerName: 'google', key });
  const { agentConfigurationId } = await send('admin', 'POST', `/users/${userIds.admin}/agent-configurations`,
    { name: `${name} ${start}`, providerName: 'google', modelName: model, apiKeyId, endpoint: null, systemPrompt: '' });
  return agentConfigurationId;
}

// ---- devices and groups

export const clientsOf = async user => (await send(user, 'GET', '/clients')).items;
export const clientOf = async (user, device) => (await clientsOf(user)).find(client => client.clientId === device.id);
export const isConnected = async (user, device) => (await clientOf(user, device))?.isConnected ?? false;

export async function newDevice(user, name, { isolated = false } = {}) {
  const number = nextNumber();
  const options = [isolated ? '--isolated-console' : '--no-isolated-console'];
  const { code } = await send(user, 'POST', '/clients/registration-codes');
  const device = new Device(`scenario-${start}-${number}`, options, { code, name: `${name}${number}` });
  const client = await until(async () => (await clientsOf(user)).find(c => c.name === device.name && c.isConnected), 20000);
  if (!client) throw new Error(`the device ${device.name} did not connect: ${device.output.slice(-300)}`);
  device.id = client.clientId;
  return device;
}

export async function newGroup() {
  const { groupId, joinCode } = await send('admin', 'POST', '/groups', { name: `Scenario ${start} ${nextNumber()}` });
  // the rights of the owner reach the module of permissions a moment later, until then the server answers 404
  const ready = await until(async () => !(await request('admin', 'GET', `/groups/${groupId}`)).refused, 15000);
  if (!ready) throw new Error('the owner has no access to the new group');
  await send('admin', 'PUT', `/groups/${groupId}/agent`, { agentConfigurationId: configurationId });
  return { id: groupId, code: joinCode };
}

export async function join(device, group) {
  await device.type(`group join ${group.id} ${group.code}`);
  if (!await until(async () => await memberOf(group, device), 10000)) throw new Error(`${device.name} did not join the group`);
}

export const memberOf = async (group, device) =>
  (await send('admin', 'GET', `/groups/${group.id}`)).members.find(member => member.memberId === device.id);

// the functions of a connected device that a new run of the group takes
export const functionCount = async (group, device) => {
  const member = await memberOf(group, device);
  return member?.isConnected ? member.toolCount : 0;
};

// ---- plugins

export async function addPlugin(file, name) {
  const fullName = `${name} ${start} ${nextNumber()}`;
  const answer = await upload('admin', '/plugins', file, fullName);
  const id = answer.refused ? null : await until(() => findPlugin(fullName), 15000);
  return { answer, id, name: fullName };
}

export const findPlugin = async name =>
  (await send('admin', 'GET', '/plugins?limit=100')).items.find(item => item.name === name)?.id;

export const installationLine = async (device, added) =>
  (await device.type('installs', 700)).split(/\r?\n/).find(line => line.includes(added.name)) ?? '';

export const installationId = async (device, added) => (await installationLine(device, added)).match(/[0-9a-f-]{36}/)?.[0];

export async function install(device, added) {
  await device.type(`install ${added.id}`);
  const installed = await until(async () => /\bInstalled\b/.test(await installationLine(device, added)), 20000);
  if (!installed) throw new Error(`${added.name} was not installed on ${device.name}`);
}

// a device of the owner with the plugin Lamp in a new group: the start of most scenarios
export async function newLampGroup(options) {
  const device = await newDevice('admin', 'Salon', options);
  const group = await newGroup();
  await join(device, group);
  const lamp = await addPlugin(plugin('Lamp'), 'Lamp');
  await install(device, lamp);
  if (!await until(async () => await functionCount(group, device) === 3, 10000)) throw new Error('the group has no functions of the lamp');
  return { device, group, lamp };
}

// ---- runs of the agent

const pauseBetweenPrompts = 5000; // the free access has a limit of requests a minute
let nextPromptAt = 0;

export async function prompt(group, text) {
  const at = Math.max(Date.now(), nextPromptAt);
  nextPromptAt = at + pauseBetweenPrompts;
  await sleep(at - Date.now());
  return (await send('admin', 'POST', `/groups/${group.id}/messages`, { channel: 'Agent', text })).agentRunId;
}

export async function planned(runId) {
  const run = await until(async () => {
    const answer = await request('admin', 'GET', `/agent-runs/${runId}`); // 404 until the access to the new run is given
    return answer.status === 200 && answer.json.status !== 'PlanGenerating' ? answer.json : null;
  }, 120000);
  if (!run) throw new NoPlanError('no plan in two minutes');
  return run;
}

// a plan that waits for the approval
export async function plan(group, text) {
  const run = await planned(await prompt(group, text));
  if (run.status === 'PlanGenerationFailed') throw new NoPlanError(run.failureReason);
  if (run.status !== 'AwaitingApproval') throw new Error(`no plan for approval: ${describe(run)}`);
  return run;
}

// a prompt that names one function, for the scenarios that do not check how the model plans
export const only = (device, method, args) =>
  `Wywołaj dokładnie jedno narzędzie ${device.name}_${method.replace('.', '_')} z argumentami ${JSON.stringify(args)}. ` +
  'Nie wywołuj niczego więcej.';

export const showRun = run => send('admin', 'GET', `/agent-runs/${run.agentRunId}`);
export const approve = run => send('admin', 'POST', `/agent-runs/${run.agentRunId}/approve`);
export const ended = (run, ms = 60000) => until(async () => {
  const now = await showRun(run);
  return now.endedAt ? now : null;
}, ms);

export async function approveAndWait(run, ms) {
  await approve(run);
  return await ended(run, ms) ?? await showRun(run);
}

export const describe = run => [
  run.status + (run.failureReason ? `: ${run.failureReason}` : ''),
  ...run.steps.map(step => `${step.number} ${step.executorName} ${step.methodKey} ${step.status} ${step.resultJson ?? step.failureReason ?? ''}`),
].join('; ');
