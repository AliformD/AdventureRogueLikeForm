// Renders one SVG to PNG: node tools/render_svg.js in.svg out.png width height
const { chromium } = require('playwright');
const fs = require('fs');
const [,, svg, out, w, h] = process.argv;
(async () => {
  const b = await chromium.launch();
  const p = await b.newPage({ viewport: { width: +w, height: +h } });
  const font = 'file://' + require('path').resolve(__dirname, '../godot/assets/Fonts/Cinzel-Bold.ttf');
  const html = `<html><head><style>@font-face{font-family:Cinzel;font-weight:700;src:url(${font})}body{margin:0;background:transparent}svg{display:block;width:${w}px;height:${h}px}</style></head><body>${fs.readFileSync(svg, 'utf8')}</body></html>`;
  fs.writeFileSync('/tmp/r.html', html);
  await p.goto('file:///tmp/r.html');
  await p.evaluate(() => document.fonts.ready);
  await p.screenshot({ path: out, omitBackground: true });
  await b.close();
})();
