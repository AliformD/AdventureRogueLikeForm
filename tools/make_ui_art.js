// Makes the picture files the Ironforge skin uses, so nobody has to draw them by hand:
//   Assets/Icons/<name>.png   one white line icon per <symbol> in tools/ui_art/icons.svg
//   Assets/Textures/stone.png  the dark veined stone that fills every window (tiles seamlessly)
//
// The game tints the white icons to any colour when it draws them (class colours, gold, ...).
// Run it again after adding or changing an icon:   node tools/make_ui_art.js
// Needs Node and Playwright (npm install playwright, then npx playwright install chromium).
const fs = require('fs');
const path = require('path');
const { chromium } = require('playwright');

const root = path.join(__dirname, '..');
const iconsSvg = fs.readFileSync(path.join(__dirname, 'ui_art', 'icons.svg'), 'utf8');
const iconDir = path.join(root, 'AdventureRogueLikeForm', 'Assets', 'Icons');
const texDir = path.join(root, 'AdventureRogueLikeForm', 'Assets', 'Textures');
const IconSize = 128;

(async () => {
  fs.mkdirSync(iconDir, { recursive: true });
  fs.mkdirSync(texDir, { recursive: true });
  const browser = await chromium.launch();
  const page = await browser.newPage();

  const ids = [...iconsSvg.matchAll(/<symbol id="([a-z]-[a-z]+)"/g)].map(m => m[1]);
  await page.setContent(`<body style="margin:0;background:transparent">${iconsSvg.replace('<svg ', '<svg width="0" height="0" style="position:absolute" ')}
    <svg id="out" width="${IconSize}" height="${IconSize}" viewBox="-1 -1 26 26"
         style="display:block;fill:none;stroke:#fff;color:#fff;stroke-width:1.8;stroke-linecap:round;stroke-linejoin:round"><use id="u" href=""/></svg></body>`);
  for (const id of ids) {
    await page.evaluate(i => document.getElementById('u').setAttribute('href', '#' + i), id);
    const el = await page.$('#out');
    await el.screenshot({ path: path.join(iconDir, id.slice(2) + '.png'), omitBackground: true });
  }

  // Stone: soft noise plus faint warm veins, on the dark window colour.
  await page.setContent(`<body style="margin:0"><svg id="s" width="256" height="256">
    <filter id="n"><feTurbulence type="fractalNoise" baseFrequency=".8" numOctaves="3" stitchTiles="stitch"/>
      <feColorMatrix values="0 0 0 0 0  0 0 0 0 0  0 0 0 0 0  .5 0 0 0 0"/></filter>
    <filter id="v"><feTurbulence type="turbulence" baseFrequency=".012 .024" numOctaves="4" seed="7" stitchTiles="stitch"/>
      <feColorMatrix values="0 0 0 0 .5  0 0 0 0 .43  0 0 0 0 .35  0 0 0 -2.4 .3"/></filter>
    <rect width="256" height="256" fill="#16120f"/>
    <rect width="256" height="256" filter="url(#v)"/>
    <rect width="256" height="256" filter="url(#n)" opacity=".35"/></svg></body>`);
  await (await page.$('#s')).screenshot({ path: path.join(texDir, 'stone.png') });

  await browser.close();
  console.log(`Wrote ${ids.length} icons and the stone texture.`);
})();
