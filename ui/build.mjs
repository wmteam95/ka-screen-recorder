// UI ni yig'ish: src -> dist (WebView2 ichida ochiladi)
import { build } from 'esbuild';
import { mkdirSync, copyFileSync, rmSync } from 'node:fs';

const out = 'dist';
rmSync(out, { recursive: true, force: true });
mkdirSync(out, { recursive: true });

await build({
  entryPoints: ['src/main.js'],
  bundle: true,
  minify: true,
  format: 'iife',
  target: ['chrome110'],
  outfile: `${out}/app.js`,
  legalComments: 'none',
});

await build({
  entryPoints: ['src/fonts.css'],
  bundle: true,
  minify: true,
  outfile: `${out}/fonts.css`,
  loader: { '.woff2': 'file', '.woff': 'file' },
  assetNames: 'fonts/[name]',
});

for (const f of ['index.html', 'app.css', 'logo.png']) copyFileSync('src/' + f, `${out}/${f}`);
console.log('UI tayyor -> ui/dist');
