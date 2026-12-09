const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const root = path.resolve(__dirname, '../..');
const read = file => fs.readFileSync(path.join(root, 'site', file), 'utf8');

for (const file of ['index.html', 'home-full.html']) {
  test(`${file} places the Chainquiry badge below the wallet button`, () => {
    const html = read(file);
    const badge = html.indexOf('<div class="project-listing">');
    assert.ok(badge > html.indexOf('<div class="hero-actions">'));
    assert.ok(badge < html.indexOf('<div class="orbit"'));
    assert.equal(html.match(/class="project-listing"/g).length, 1);
    assert.match(html, /href="https:\/\/chainquiry\.com\/projects\/slithy-tove\/" target="_blank" rel="noopener" referrerpolicy="no-referrer"/);
    assert.match(html, /aria-label="View Slithy Tove on Chainquiry \(opens in a new tab\)"/);
    assert.doesNotMatch(html, /<script[^>]+chainquiry\.com/i);
  });

  test(`${file} keeps the still image and responsive badge dimensions`, () => {
    const html = read(file);
    assert.match(html, /<source media="\(prefers-reduced-motion: reduce\)" srcset="https:\/\/chainquiry\.com\/\?[^"\n]+motion=still">/);
    assert.match(html, /<img decoding="async" referrerpolicy="no-referrer" src="https:\/\/chainquiry\.com\/\?[^"\n]+motion=subtle" alt="Listed on Chainquiry" width="288" height="72" style="display:block;max-width:100%;height:auto;border:0;">/);
    assert.match(html, /styles\.css\?v=20261124-chainquiry/);
  });
}

test('the badge has spacing and visible keyboard focus', () => {
  const css = read('styles.css');
  assert.match(css, /\.project-listing\s*\{\s*margin-top:\s*24px;/);
  assert.match(css, /\.project-listing a:focus-visible\s*\{[^}]*outline:\s*3px/);
});

test('privacy policy describes the third-party image request and cookies', () => {
  const html = read('privacy.html');
  assert.match(html, /Effective November 24, 2026/);
  assert.match(html, /homepage badge loads an image from Chainquiry/);
  assert.match(html, /even if you do not click it/);
  assert.match(html, /Chainquiry may also set or read its own cookies/);
});
