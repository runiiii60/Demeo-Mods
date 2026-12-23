// The first visit of a user, run inside the real app: every tab, an installed mode edited and saved, a mode generated.
// It expects "Volcom Point Progressive.json" in the HouseRules folder of the default game folder. Returns a report.
const smokeErrors = [];
addEventListener('error', e => smokeErrors.push(e.message));
addEventListener('unhandledrejection', e => smokeErrors.push(String(e.reason)));
async function smoke() {
  const FILE = 'Volcom Point Progressive.json';
  const report = [];
  const ok = (name, value) => report.push((value ? 'ok   ' : 'FAIL ') + name + (value === true || !value ? '' : ' : ' + value));
  const $ = s => document.querySelector(s);
  const wait = ms => new Promise(r => setTimeout(r, ms));
  const until = async (test, seconds = 20) => {
    for (let i = 0; i < seconds * 10; i++) { const v = await test(); if (v) return v; await wait(100); }
    return false;
  };
  const go = async tab => { if ($('#dlg').open) $('#dlg').close(); location.hash = tab; await wait(700); };

  ok('page started', !!await until(() => document.body && $('#v-modes') && typeof toRuleset === 'function'));
  ok('language', document.documentElement.lang + ', system ' + navigator.language);
  await go('modes');
  const row = await until(() => [...document.querySelectorAll('#v-modes tr')].find(r => r.innerText.includes(FILE)));
  ok('installed mode listed', !!row);
  if (row) {
    row.querySelector('[data-open-rs]').click();
    ok('mode opened', await until(() => toRuleset().Rules.length > 5 && toRuleset().Rules.length + ' rules'));
    const fs = (await claude.use('desktop')).fs, hr = houseRulesDir(), sep = claude.mac ? '/' : '\\';
    const before = parseLenient(await fs.readFile(hr + sep + FILE));
    const mark = 'Test é ' + Date.now();
    $('#m-desc').value = mark;
    $('#m-desc').dispatchEvent(new Event('input', { bubbles: true }));
    ok('saved by itself', !!await until(async () => (await fs.readFile(hr + sep + FILE)).includes(mark)));
    const after = parseLenient(await fs.readFile(hr + sep + FILE));
    ok('rules unchanged by the save', JSON.stringify(before.Rules) === JSON.stringify(after.Rules));
    ok('backup', (await fs.readdir(hr + sep + '_backup_atelier')).map(f => f.name).join());
    for (const tab of ['visual', 'stats', 'scaling', 'perks', 'json', 'rules']) {
      $('[data-edtab=' + tab + ']').click();
      await wait(700);
      ok('editor tab ' + tab, $('#v-editeur').innerText.length > 300);
    }
    ok('refuses other files', await fs.readFile(hr + sep + 'x.txt').then(() => false, e => e.message));
  }
  for (const view of document.querySelectorAll('section.view')) {
    await go(view.id.slice(2));
    ok('tab ' + view.id.slice(2), view.innerText.length > 100);
  }
  await go('parametres');
  $('#p-check').click();
  await wait(1500);
  ok('settings', $('#p-check-out').innerText.replace(/\n+/g, ' | '));
  await go('generateur');
  const empty = $('#g-out').innerText;
  $('#g-go').click();
  ok('mode generated', !!await until(() => $('#g-out').innerText !== empty && $('#g-edit')));
  await wait(1500);
  $('#g-edit').click();
  await wait(700);
  ok('generated mode without error', V.check(toRuleset(), {}).filter(x => x.level === 'error').length === 0);
  if (claude.mac) ok('copy button', await navigator.clipboard.writeText('x').then(() => true));
  await go('modes');
  ok('no page error', smokeErrors.length === 0);
  return report.concat(smokeErrors).join('\n');
}
