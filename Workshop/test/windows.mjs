// Runs smoke.js inside the real DemeoModsWorkshop.exe through WebView2's debugging port.
import { chromium } from 'playwright-core';
import { execSync, spawn } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
const [exe, picture] = process.argv.slice(2);
const app = spawn(exe, { env: { ...process.env, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: '--remote-debugging-port=9222' } });
app.on('exit', code => console.log('the app ended, code', code));
let browser, reason;
for (let i = 0; i < 30 && !browser; i++) {
  await new Promise(r => setTimeout(r, 2000));
  browser = await chromium.connectOverCDP('http://127.0.0.1:9222').catch(e => { reason = e.message; });
}
const log = process.env.LOCALAPPDATA + '\\DemeoModsWorkshop\\erreur.txt';
if (!browser) {
  console.log('FAIL the app did not answer', reason, existsSync(log) ? readFileSync(log, 'utf8') : '');
  console.log(execSync('powershell -c "Get-CimInstance Win32_Process | ? Name -match \'webview2|DemeoMods\' | % CommandLine; Get-Process DemeoModsWorkshop | % MainWindowTitle; Get-NetTCPConnection -State Listen | % LocalPort"', { encoding: 'utf8' }));
  process.exit(1);
}
const page = browser.contexts()[0].pages()[0];
const early = [];
page.on('pageerror', e => early.push('FAIL page error ' + e.message));
await page.reload();
const script = readFileSync(new URL('smoke.js', import.meta.url), 'utf8');
const report = [await page.evaluate('(async () => {' + script + "\nreturn smoke().catch(e => 'FAIL ' + e + ' ' + e.stack);})()"), ...early].join('\n');
console.log(report);
await page.screenshot({ path: picture });
app.kill();
process.exit(report.includes('FAIL') ? 1 : 0);
