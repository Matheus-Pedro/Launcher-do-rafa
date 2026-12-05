// O manual.html vira o PDF (A4, com os fundos) no Chromium do Playwright.
const { chromium } = require('playwright');
(async () => {
  const b = await chromium.launch();
  const p = await b.newPage();
  await p.goto('file://' + __dirname + '/manual.html', { waitUntil: 'networkidle' });
  await p.pdf({ path: process.argv[2] || require('path').join(__dirname, '..', 'manual-ldr.pdf'), format: 'A4', printBackground: true, preferCSSPageSize: true });
  await b.close();
})();
