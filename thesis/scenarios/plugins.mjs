// scenarios W1-W14 without W10, which only an automatic test checks: what the server does with a plugin and what a device does
import { api, commit, folder, plugin, send, sleep, until, upload } from './stack.mjs';
import {
  addPlugin, approveAndWait, describe, findPlugin, functionCount, install, installationId, installationLine, join, newDevice, newGroup,
  newLampGroup, only, plan, planned, prompt, userId,
} from './world.mjs';
import { createHash } from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

const server = () => `process ${api().pid} started ${api().startedAt}, commit ${commit.slice(0, 8)}`;
const hashOf = file => createHash('sha256').update(fs.readFileSync(file)).digest('hex');

async function checkRefused(check, what, file, problems) {
  const added = await addPlugin(file, 'Refused');
  check(`${what} is refused`, added.answer.refused, `${added.answer.status} ${added.answer.text}`);
  for (const problem of problems) check(`the answer names the problem: ${problem}`, added.answer.text.includes(problem));
  check(`${what} is not on the list of plugins`, !await findPlugin(added.name));
}

export const pluginScenarios = [
  {
    id: 'W1', title: 'a new plugin on the running server',
    async run(check) {
      const before = server();
      const lamp = await addPlugin(plugin('Lamp'), 'Lamp');
      check('the plugin is on the list of its owner', !!lamp.id, lamp.answer.status);
      const { methods } = await send('admin', 'GET', `/plugins/${lamp.id}`);
      check('its functions and descriptions are visible', methods.length === 3 && methods.every(method => method.description),
        methods.map(method => `${method.key}: ${method.description}`).join(', '));
      check('the server was not restarted', api().exitCode === null && server() === before, server());
    },
  },
  {
    id: 'W2', title: 'the first call of a plugin the server did not know',
    async run(check) {
      const before = server();
      const { device, group, lamp } = await newLampGroup();
      const release = (await send('admin', 'GET', `/plugins/${lamp.id}`)).releases[0];
      const hashes = device.files().filter(name => name.endsWith('.dll')).map(hashOf);
      check('the device has the file of the release', hashes.includes(release.hash.toLowerCase()));
      const end = await approveAndWait(await plan(group, only(device, 'Lamp.Toggle', { on: true })));
      check('the run is completed with the result of the plugin',
        end.status === 'Completed' && end.steps[0].resultJson.includes('lamp on (release 1)'), describe(end));
      check('the server was not restarted', api().exitCode === null && server() === before, server());
    },
  },
  {
    id: 'W3', title: 'a file replaced on the file server',
    async run(check) {
      const { device, group } = await newLampGroup();
      const crash = await addPlugin(plugin('Crash'), 'Replaced');
      const { hash } = (await send('admin', 'GET', `/plugins/${crash.id}`)).releases[0];
      const storage = path.join(folder, 'storage');
      const stored = fs.readdirSync(storage, { recursive: true }).map(file => path.join(storage, file))
        .filter(file => fs.statSync(file).isFile() && hashOf(file) === hash.toLowerCase());
      if (stored.length === 0) throw new Error('the stored file was not found');
      const original = fs.readFileSync(stored[0]);
      const changed = Buffer.from(original);
      changed[changed.length - 1] ^= 1;
      for (const file of stored) fs.writeFileSync(file, changed);
      try {
        await device.type(`install ${crash.id}`, 6000);
        const line = await installationLine(device, crash);
        check('the installation is not confirmed', !!line && !/\bInstalled\b/.test(line), line.replace(/[0-9a-f-]{36}/g, ''));
        check('its functions are not in the group', await functionCount(group, device) === 3);
      } finally {
        for (const file of stored) fs.writeFileSync(file, original);
      }
    },
  },
  {
    id: 'W4', title: 'a new release on a device of the owner',
    async run(check) {
      const { device, group, lamp } = await newLampGroup();
      const process = device.process.pid;
      const answer = await upload('admin', `/plugins/${lamp.id}/releases`, plugin('LampRelease2', 'Lamp.dll'));
      check('the release is accepted', answer.status < 300, answer.status);
      check('the new function is in the group', await until(async () => await functionCount(group, device) === 4, 15000));
      const end = await approveAndWait(await plan(group, only(device, 'Lamp.Level', {})));
      check('the new function runs without a restart of the application',
        end.status === 'Completed' && device.isRunning && device.process.pid === process, describe(end));
    },
  },
  {
    id: 'W5', title: 'a new release on a device of another account',
    async run(check) {
      const lamp = await addPlugin(plugin('Lamp'), 'Lamp');
      await send('admin', 'POST', '/authorization/relations',
        { resourceType: 'plugin', resourceId: lamp.id, relation: 'reader', subjectType: 'user', subjectId: userId('bob') });
      const guest = await newDevice('bob', 'Kuchnia');
      const group = await newGroup();
      await join(guest, group);
      await until(async () => (await guest.type(`install ${lamp.id}`), await functionCount(group, guest)) === 3, 20000);
      await upload('admin', `/plugins/${lamp.id}/releases`, plugin('LampRelease2', 'Lamp.dll'));
      await sleep(4000);
      const release = (await send('admin', 'GET', `/plugins/${lamp.id}`)).currentReleaseId;
      const shown = await guest.type(`install show ${await installationId(guest, lamp)}`, 1500);
      check('the device keeps the old release', shown.includes('target release') && !shown.includes(`target release ${release}`) &&
        await functionCount(group, guest) === 3);
      const consent = shown.match(/install target [0-9a-f-]{36} [0-9a-f-]{36} [0-9a-f-]{36}/)?.[0];
      check('the console offers the update', !!consent);
      if (consent) await guest.type(consent, 3000);
      check('the new release works after the consent', await until(async () => await functionCount(group, guest) === 4, 15000));
    },
  },
  {
    id: 'W6', title: 'two methods with one name',
    run: check => checkRefused(check, 'the file', plugin('Overloads'), ['Say']),
  },
  {
    id: 'W7', title: 'a dependency from outside .NET',
    run: check => checkRefused(check, 'the file', plugin('Dependency'), ['Helper']),
  },
  {
    id: 'W8', title: 'types of parameters that are not supported',
    run: check => checkRefused(check, 'the file', plugin('UnsupportedTypes'), ['Stream', 'Delegate', 'Reference']),
  },
  {
    id: 'W9', title: 'files without functions',
    async run(check) {
      await checkRefused(check, 'a file that is not an assembly', path.join(folder, 'plugins', 'text.dll'), []);
      await checkRefused(check, 'an assembly without methods', plugin('NoMethods'), []);
    },
  },
  {
    id: 'W11', title: 'a function that ends its own process',
    async run(check) {
      const device = await newDevice('admin', 'Salon', { isolated: true });
      const group = await newGroup();
      await join(device, group);
      await install(device, await addPlugin(plugin('Crash'), 'Crash'));
      await until(async () => await functionCount(group, device) === 2, 10000);
      const crashed = await approveAndWait(await plan(group, only(device, 'Crash.Exit', { code: 3 })));
      check('the step fails with a reason', crashed.status === 'Failed' && !!crashed.steps[0].failureReason, describe(crashed));
      check('the application still works', device.isRunning && /connection\s+connected/.test(await device.type('status')));
      const next = await approveAndWait(await plan(group, only(device, 'Crash.Hello', {})));
      check('the next call of the plugin works', next.status === 'Completed', describe(next));
    },
  },
  {
    id: 'W12', title: 'a function disabled in the settings',
    async run(check) {
      const { device, group, lamp } = await newLampGroup();
      const early = await plan(group, only(device, 'Lamp.Toggle', { on: true }));
      await device.type(`install disable ${await installationId(device, lamp)} Lamp.Toggle`, 2000);
      check('the group has two functions', await until(async () => await functionCount(group, device) === 2, 5000));
      const later = await planned(await prompt(group, 'Nie wywołuj żadnego narzędzia. Wymień nazwy wszystkich swoich narzędzi.'));
      check('a new run does not take the function', later.tools.every(tool => tool.methodKey !== 'Lamp.Toggle'),
        later.tools.map(tool => tool.methodKey).join(', '));
      const end = await approveAndWait(early);
      check('the device refuses a call planned before', end.status === 'Failed' && !!end.steps[0].failureReason, describe(end));
    },
  },
  {
    id: 'W13', title: 'an uninstalled plugin',
    async run(check) {
      const { device, group, lamp } = await newLampGroup();
      await device.type(`uninstall ${await installationId(device, lamp)}`, 2000);
      check('its functions are gone from the group', await until(async () => await functionCount(group, device) === 0, 10000));
      check('the device has no installation', await installationLine(device, lamp) === '');
    },
  },
  {
    id: 'W14', title: 'a fixed value of a parameter',
    async run(check) {
      const { device, group, lamp } = await newLampGroup();
      await device.type(`install fixed ${await installationId(device, lamp)} Lamp.Toggle on true`, 2000);
      const run = await plan(group, only(device, 'Lamp.Toggle', {}));
      check('the plan does not have the parameter', !('on' in JSON.parse(run.steps[0].argumentsJson)), run.steps[0].argumentsJson);
      const end = await approveAndWait(run);
      check('the device adds the fixed value', end.status === 'Completed' && end.steps[0].resultJson.includes('lamp on'), describe(end));
    },
  },
];
