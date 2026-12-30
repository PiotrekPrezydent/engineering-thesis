// scenarios S1-S12: groups, permissions, a prompt with its approval, failures
import { apiLog, killHost, openHub, request, send, sleep, startApi, until, Device } from './stack.mjs';
import {
  approve, approveAndWait, describe, ended, functionCount, isConnected, join, memberOf, newConfiguration, newDevice, newGroup,
  newLampGroup, nextNumber, only, plan, planned, prompt, resultFile, showRun, userId,
} from './world.mjs';
import fs from 'node:fs';

const linesOf = file => fs.existsSync(file) ? fs.readFileSync(file, 'utf8').trim().split(/\r?\n/).join(', ') : 'the function did not run';

export const groupScenarios = [
  {
    id: 'S1', title: 'a registration code works once',
    async run(check) {
      const device = await newDevice('admin', 'Salon');
      check('the device is connected', await isConnected('admin', device));
      const again = await request(null, 'POST', '/auth/client/register',
        { code: device.registrationCode, kind: 'PluginHost', clientDeviceType: 'Pc', name: 'Second' });
      check('the second use is refused', again.refused, again.status);
    },
  },
  {
    id: 'S2', title: 'a device of another account joins with the code',
    async run(check) {
      const group = await newGroup();
      const hub = await openHub('admin');
      const device = await newDevice('bob', 'Kuchnia');
      await join(device, group);
      check('the device is a member', !!await memberOf(group, device));
      const signal = await until(() => hub.signals.find(s => s.text.includes(device.id) && s.text.includes(group.id)), 5000);
      check('the owner gets a signal', !!signal, signal?.name);
      hub.close();
    },
  },
  {
    id: 'S3', title: 'a replaced join code',
    async run(check) {
      const group = await newGroup();
      const { joinCode } = await send('admin', 'POST', `/groups/${group.id}/join-code`, { expiresAt: null });
      const old = await request('carol', 'POST', `/groups/${group.id}/join`, { joinCode: group.code });
      check('the old code is refused', old.refused, old.status);
      const current = await request('carol', 'POST', `/groups/${group.id}/join`, { joinCode });
      check('the new code works', current.status < 300, current.status);
    },
  },
  {
    id: 'S4', title: 'what a member and a stranger may do',
    async run(check) {
      const group = await newGroup();
      await send('bob', 'POST', `/groups/${group.id}/join`, { joinCode: group.code });
      const member = await request('bob', 'PATCH', `/groups/${group.id}`, { name: 'Mine now' });
      check('a member may not rename the group', member.status === 403, member.status);
      const stranger = await request('carol', 'GET', `/groups/${group.id}`);
      check('a stranger does not see the group', stranger.status === 404, stranger.status);
    },
  },
  {
    id: 'S5', title: 'a removed member',
    async run(check) {
      const { group, lamp } = await newLampGroup();
      const guest = await newDevice('bob', 'Kuchnia');
      await send('admin', 'POST', '/authorization/relations',
        { resourceType: 'plugin', resourceId: lamp.id, relation: 'reader', subjectType: 'user', subjectId: userId('bob') });
      await join(guest, group);
      await until(async () => (await guest.type(`install ${lamp.id}`), await functionCount(group, guest)) === 3, 20000);

      for (const away of [false, true]) {
        const when = away ? 'removed while the step waits for the device' : 'removed before the approval';
        const file = resultFile('S5');
        const run = await plan(group, only(guest, 'Lamp.Slow', { seconds: 1, file }));
        if (away) {
          await guest.type('disconnect');
          await approve(run);
          await sleep(2000);
          check(`${when}: the step waits`, !(await showRun(run)).endedAt);
        }
        await send('admin', 'DELETE', `/groups/${group.id}/members/${guest.id}`);
        if (away) await guest.type('connect', 3000);
        else await request('admin', 'POST', `/agent-runs/${run.agentRunId}/approve`);
        const end = await ended(run, 20000);
        await sleep(2000);
        check(`${when}: the function did not run`, !fs.existsSync(file));
        check(`${when}: the run ends with a reason`, !!end?.failureReason && end.status !== 'Completed', end && describe(end));
        if (!away) await join(guest, group);
      }

      const from = guest.output.length;
      await send('admin', 'POST', `/groups/${group.id}/messages`, { channel: 'Chat', text: 'after the removal' });
      await sleep(2000);
      check('no signal of the group after the removal', !guest.output.slice(from).includes(group.id));
      check('the group is not on the list of the device', !(await guest.type('groups')).includes(group.id));
    },
  },
  {
    id: 'S6', title: 'a revoked device',
    async run(check) {
      const { device, group } = await newLampGroup();
      await send('admin', 'POST', `/clients/${device.id}/revoke`);
      check('the connection is closed', await until(async () => !await isConnected('admin', device), 10000));
      check('its functions are gone from the group', await until(async () => await functionCount(group, device) === 0, 10000));
      await device.kill();
      const again = new Device(device.instance, device.options);
      await sleep(6000);
      check('a new connection is refused', !/connection\s+connected/.test(await again.type('status')) && !await isConnected('admin', device));
      await again.kill();
    },
  },
  {
    id: 'S7', title: 'a prompt, its approval and the answer',
    async run(check) {
      const { device, group } = await newLampGroup();
      const file = resultFile('S7');
      const run = await plan(group, `Zapal lampę na urządzeniu ${device.name}, a potem uruchom na nim powolne zadanie ` +
        `na 2 sekundy z plikiem ${file}. Podaj mi wyniki.`);
      check('nothing ran before the approval', !fs.existsSync(file), describe(run));
      const end = await approveAndWait(run);
      check('both steps are completed', end.status === 'Completed' && end.steps.length === 2 && fs.existsSync(file), describe(end));
      check('the answer has both results', /lamp on/i.test(end.answer ?? '') && /slow done/i.test(end.answer ?? ''), end.answer);
    },
  },
  {
    id: 'S8', title: 'a rejected plan and the decision of another member',
    async run(check) {
      const { device, group } = await newLampGroup();
      await send('bob', 'POST', `/groups/${group.id}/join`, { joinCode: group.code });
      const file = resultFile('S8');
      const run = await plan(group, only(device, 'Lamp.Slow', { seconds: 1, file }));
      for (const decision of ['approve', 'reject']) {
        const answer = await request('bob', 'POST', `/agent-runs/${run.agentRunId}/${decision}`);
        check(`another member may not ${decision}`, answer.refused, answer.status);
      }
      await send('admin', 'POST', `/agent-runs/${run.agentRunId}/reject`);
      const second = await request('admin', 'POST', `/agent-runs/${run.agentRunId}/approve`);
      check('a second decision is refused', second.refused, second.status);
      await sleep(3000);
      const end = await showRun(run);
      check('the run is rejected and nothing ran', end.status === 'Rejected' && !fs.existsSync(file), describe(end));
    },
  },
  {
    id: 'S9', title: 'a device that comes back before the time limit',
    async run(check) {
      const { device, group } = await newLampGroup();
      const file = resultFile('S9');
      const run = await plan(group, only(device, 'Lamp.Slow', { seconds: 1, file }));
      await device.type('disconnect');
      check('the device is not connected', await until(async () => !await isConnected('admin', device), 5000));
      await approve(run);
      await sleep(20000);
      const waiting = await showRun(run);
      check('the step waits for the device', !waiting.endedAt && !fs.existsSync(file), describe(waiting));
      await device.type('connect');
      const end = await ended(run) ?? await showRun(run);
      check('the run is completed', end.status === 'Completed', describe(end));
      check('the function ran once', linesOf(file) === 'start, end', linesOf(file));
    },
  },
  {
    id: 'S10', title: 'a device that does not come back', parallel: true,
    async run(check) {
      const { device, group } = await newLampGroup();
      const run = await plan(group, only(device, 'Lamp.Toggle', { on: true }));
      await device.kill();
      const from = Date.now();
      const end = await approveAndWait(run, 345000);
      const seconds = Math.round((Date.now() - from) / 1000);
      check('the step fails with a reason', end.status === 'Failed' && !!end.steps[0].failureReason, describe(end));
      check('it fails after the limit of five minutes', seconds >= 299 && seconds <= 320, `${seconds} s`);
    },
  },
  {
    id: 'S11', title: 'the server process is killed during a run',
    async run(check) {
      const { device, group } = await newLampGroup();
      const restart = async down => {
        await killHost('Dara.Api');
        await sleep(down);
        await startApi();
        await until(async () => await functionCount(group, device) === 3, 60000);
      };

      for (const [when, seconds, down] of [['the server is back before the function ends', 25, 4000], ['the function ends without the server', 6, 15000]]) {
        const file = resultFile('S11');
        const run = await plan(group, only(device, 'Lamp.Slow', { seconds, file }));
        await approve(run);
        if (!await until(() => fs.existsSync(file), 15000)) throw new Error('the function did not start');
        await restart(down);
        const end = await ended(run, 120000) ?? await showRun(run);
        check(`${when}: the run ends`, !!end.endedAt && (end.status === 'Completed' || !!end.failureReason), describe(end));
        check(`${when}: the function ran once`, linesOf(file) === 'start, end', linesOf(file));
      }

      const file = resultFile('S11');
      const runId = await prompt(group, only(device, 'Lamp.Slow', { seconds: 1, file }));
      await restart(2000);
      const run = await planned(runId);
      check('killed while the model plans: the run gets a plan or a reason',
        run.status === 'AwaitingApproval' || !!run.failureReason, describe(run));
      check('killed while the model plans: nothing ran', !fs.existsSync(file));
    },
  },
  {
    id: 'S12', title: 'a wrong key of the provider',
    async run(check) {
      const key = `wrong-key-${nextNumber()}-${Date.now()}`;
      const group = await newGroup();
      await send('admin', 'PUT', `/groups/${group.id}/agent`, { agentConfigurationId: await newConfiguration(`Wrong ${nextNumber()}`, key) });
      const run = await planned(await prompt(group, 'Zapal lampę'));
      check('the planning fails', run.status === 'PlanGenerationFailed', describe(run));
      check('the reason names the key without its value', /refused the api key/.test(run.failureReason ?? '') && !JSON.stringify(run).includes(key));
      const messages = await send('admin', 'GET', `/groups/${group.id}/messages?channel=Agent&limit=20`);
      check('the value is not in the messages', !JSON.stringify(messages).includes(key));
      check('the value is not in the log of the server', !apiLog().includes(key));
    },
  },
];
