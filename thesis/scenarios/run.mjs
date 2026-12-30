// runs the scenarios of chapter 5 on the stack of stack.ps1 and writes one row for every check, see README.md
import { api, commit, folder, modelKey, startServers, stopAll } from './stack.mjs';
import { groupScenarios } from './groups.mjs';
import { pluginScenarios } from './plugins.mjs';
import { NoPlanError, signInAll } from './world.mjs';
import { parseArgs } from 'node:util';
import fs from 'node:fs';
import path from 'node:path';

const { values: options, positionals: ids } = parseArgs({
  allowPositionals: true,
  options: {
    repeat: { type: 'string', default: '1' },
    model: { type: 'string', default: 'gemini-3.5-flash-lite' },
    out: { type: 'string', default: path.join(import.meta.dirname, '..', 'data', 'scenarios') },
  },
});
if (!modelKey) throw new Error('GEMINI_API_KEY is missing');
const repeats = Number(options.repeat);
const selected = [...groupScenarios, ...pluginScenarios].filter(scenario => ids.length === 0 || ids.includes(scenario.id));

const columns = ['commit', 'model', 'scenario', 'title', 'repeat', 'check', 'result', 'observed', 'at'];
const file = path.join(options.out, 'checks.csv');
fs.mkdirSync(options.out, { recursive: true });
if (!fs.existsSync(file)) fs.writeFileSync(file, `${columns.join(',')}\n`);

const quote = value => /[",\n]/.test(value) ? `"${value.replaceAll('"', '""')}"` : value;
const clean = value => String(value ?? '').replaceAll('\\', '/').replaceAll('//', '/')
  .replaceAll(folder.replaceAll('\\', '/'), '<folder>').replace(/\s+/g, ' ').trim().slice(0, 400);

function write(scenario, repeat, check, result, observed) {
  const row = [commit, options.model, scenario.id, scenario.title, repeat, check, result, clean(observed), new Date().toISOString()];
  fs.appendFileSync(file, `${row.map(value => quote(String(value))).join(',')}\n`);
  console.log(`${scenario.id} ${repeat} ${result} ${check}${observed === undefined ? '' : ` -> ${clean(observed)}`}`);
}

// a repeat without a plan of the provider checks nothing, so it is written down and done again
async function runRepeat(scenario, repeat) {
  for (let attempt = 1; attempt <= 3; attempt++) {
    try {
      await scenario.run((check, passed, observed) => write(scenario, repeat, check, passed ? 'passed' : 'failed', observed));
      return;
    } catch (error) {
      if (!(error instanceof NoPlanError)) {
        write(scenario, repeat, 'the scenario ran to its end', 'failed', error.message);
        return;
      }
      write(scenario, repeat, 'the provider gave a plan', 'no plan', error.message);
    }
  }
}

await startServers();
console.log(`commit ${commit}, server process ${api().pid}, ${selected.length} scenarios, ${repeats} repeats`);
await signInAll(options.model);
try {
  for (const scenario of selected) {
    const numbers = Array.from({ length: repeats }, (_, index) => index + 1);
    if (scenario.parallel) await Promise.all(numbers.map(number => runRepeat(scenario, number)));
    else for (const number of numbers) await runRepeat(scenario, number);
  }
} finally {
  await stopAll();
}
process.exit(0);
