// The second measure of the plans of this series and the intervals of the shares, both used in chapter 5 of the thesis.
// It reads plans.csv in the folder above and the key in Dara/tools/Dara.Measurements/Plans/prompts.json,
// writes effect.csv and prints the numbers. Start: node thesis/data/plans/analysis/effect.mjs
//
// A plan has the expected effect when it holds every step of the key and differs from it only by:
// - an extra call of a function that reads (READS),
// - a value in one of the descriptive arguments (DESCRIPTIVE) or a default value of the function given openly,
// - the name of the city without the Polish letters: the weather service finds the same city,
// - the right result written by the model instead of a reference to the step that computes it (RESULTS).
// A plan with a text that the function refuses (a banner takes only the marks of BANNER) has no expected effect.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const plansFolder = path.join(here, '..');
const keyFile = path.join(here, '../../../../Dara/tools/Dara.Measurements/Plans/prompts.json');

const READS = new Set(['Lights.GetLights', 'Files.ListFiles', 'Files.ReadTextFile', 'Notes.ListNotes', 'Notes.ReadNote', 'Notes.SearchNotes', 'Music.NowPlaying', 'Calendar.GetAgenda', 'Calendar.FindFreeSlots', 'Weather.GetCurrentWeather', 'Weather.GetForecast', 'Weather.GetRainChance']);
const DESCRIPTIVE = new Set(['Notes.AddNote.tags', 'Calendar.AddEvent.place', 'Weather.GetCurrentWeather.placeName']);
const DEFAULTS = { 'Weather.GetCurrentWeather.place': '', 'Files.ListFiles.pattern': '*', 'Notes.AddNote.tags': '', 'Calendar.AddEvent.place': '', 'Music.Play.shuffle': false, 'Files.CreateTextFile.overwrite': false, 'Calendar.GetAgenda.days': 1, 'Announcer.ShowBanner.style': 'Info', 'Calculator.Evaluate.decimals': 4 };
const RESULTS = { C3: '391' };
const BANNER = /^[\p{L}0-9 .,!?\-:'/]*$/u;
const DRAWS = 10_000;
const SEED = 1;

const text = file => fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, '');

function readCsv(file) {
  const rows = [];
  let row = [''], quoted = false;
  const all = text(file);
  for (let i = 0; i < all.length; i++) {
    const c = all[i];
    if (quoted) {
      if (c !== '"') row[row.length - 1] += c;
      else if (all[i + 1] === '"') { row[row.length - 1] += '"'; i++; }
      else quoted = false;
    } else if (c === '"') quoted = true;
    else if (c === ',') row.push('');
    else if (c === '\n') { rows.push(row); row = ['']; }
    else if (c !== '\r') row[row.length - 1] += c;
  }
  const head = rows.shift();
  return rows.filter(r => r.length === head.length).map(r => Object.fromEntries(head.map((name, i) => [name, r[i]])));
}

const key = Object.fromEntries(JSON.parse(text(keyFile)).prompts.map(p => [p.id, p]));
const plain = s => String(s).replace(/^[^\p{L}\p{N}]+|[^\p{L}\p{N}]+$/gu, '').toLowerCase().normalize('NFD').replace(/\p{M}/gu, '');

function accepts(expected, value, numbers, prompt) {
  if (expected.any) return true;
  if (value === undefined) return false;
  if (expected.text !== undefined) return plain(value) === plain(expected.text);
  if (expected.number !== undefined) return Number(value) === expected.number;
  if (expected.boolean !== undefined) return String(value).toLowerCase() === String(expected.boolean);
  if (expected.time !== undefined) return String(value).slice(0, expected.time.length > 10 ? 16 : 10) === expected.time.slice(0, 16);
  if (expected.expression !== undefined) return String(value).replace(/\s/g, '') === expected.expression;
  if (expected.result === undefined) return false;
  if (RESULTS[prompt] !== undefined && String(value).includes(RESULTS[prompt])) return true;
  const reference = `{{result:${numbers[expected.result]}}}`;
  return numbers[expected.result] !== undefined && (expected.inside ? String(value).includes(reference) : String(value).trim() === reference);
}

function hasExpectedEffect(prompt, steps) {
  const expectedSteps = key[prompt].steps;
  if (expectedSteps.length === 0) return steps.length === 0;
  if (steps.some(s => s.method === 'Announcer.ShowBanner' && !BANNER.test(String(s.arguments.text).replace(/\{\{result:\d+\}\}/g, '')))) return false;

  const left = [...steps], numbers = {};
  const matches = (expected, step) =>
    Object.entries(expected.arguments || {}).every(([name, value]) => accepts(value, step.arguments[name], numbers, prompt)) &&
    Object.entries(step.arguments).filter(([name]) => !(name in (expected.arguments || {}))).every(([name, value]) => {
      const argument = `${step.method}.${name}`;
      return DESCRIPTIVE.has(argument) || (argument in DEFAULTS && DEFAULTS[argument] === value);
    });

  for (let i = 0; i < expectedSteps.length; i++) {
    const step = left.find(s => s.device === expectedSteps[i].device && expectedSteps[i].methods.includes(s.method) && matches(expectedSteps[i], s));
    if (!step) return false;
    left.splice(left.indexOf(step), 1);
    numbers[i + 1] = step.number;
  }
  return left.every(s => READS.has(s.method));
}

// the 95% interval of a value over prompts drawn with repetition, the same data always give the same interval
function drawn(prompts, value) {
  let state = SEED;
  const random = () => { state = (state + 0x6D2B79F5) | 0; let t = Math.imul(state ^ (state >>> 15), 1 | state); t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t; return ((t ^ (t >>> 14)) >>> 0) / 4294967296; };
  const values = [];
  for (let i = 0; i < DRAWS; i++) values.push(value(prompts.map(() => prompts[Math.floor(random() * prompts.length)])));
  values.sort((a, b) => a - b);
  return [quantile(values, 0.025), quantile(values, 0.975)].map(v => v.toFixed(1)).join(' to ');
}

function quantile(sorted, share) {
  const place = (sorted.length - 1) * share, low = Math.floor(place);
  return sorted[low] + (sorted[Math.min(low + 1, sorted.length - 1)] - sorted[low]) * (place - low);
}

const plans = readCsv(path.join(plansFolder, 'plans.csv')).map(p => ({ ...p, right: p.class === 'correct', effect: hasExpectedEffect(p.prompt_id, p.steps_json ? JSON.parse(p.steps_json) : []) && p.class !== 'no_plan' }));
fs.writeFileSync(path.join(here, 'effect.csv'), 'run_id,model,prompt_id,class,expected_effect\n' + plans.map(p => [p.run_id, p.model, p.prompt_id, p.class, p.effect].join(',')).join('\n') + '\n');

const models = [...new Set(plans.map(p => p.model))].sort().reverse();
const share = (rows, name) => rows.filter(p => p[name]).length / rows.length * 100;
const prompts = [...new Set(plans.map(p => p.prompt_id))].sort();
for (const name of ['right', 'effect']) {
  const of = Object.fromEntries(models.map(m => [m, Object.fromEntries(prompts.map(id => [id, share(plans.filter(p => p.model === m && p.prompt_id === id), name)]))]));
  const mean = (model, ids) => ids.reduce((sum, id) => sum + of[model][id], 0) / ids.length;
  for (const model of models) {
    const own = plans.filter(p => p.model === model);
    console.log(`${name} ${model}: ${own.filter(p => p[name]).length} of ${own.length}, ${share(own, name).toFixed(1)}% (${drawn(prompts, ids => mean(model, ids))}); without E ${own.filter(p => p[name] && p.prompt_id[0] !== 'E').length} of ${own.filter(p => p.prompt_id[0] !== 'E').length}`);
    console.log('  ' + ['A', 'B', 'C', 'D', 'E'].map(c => `${c} ${own.filter(p => p[name] && p.prompt_id[0] === c).length}`).join(', ') + '; ' + prompts.map(id => `${id} ${own.filter(p => p[name] && p.prompt_id === id).length}`).join(' '));
  }
  console.log(`${name} difference: ${(mean(models[1], prompts) - mean(models[0], prompts)).toFixed(1)} (${drawn(prompts, ids => mean(models[1], ids) - mean(models[0], ids))})`);
}
console.log('right but refused:', plans.filter(p => p.right && !p.effect).length);
