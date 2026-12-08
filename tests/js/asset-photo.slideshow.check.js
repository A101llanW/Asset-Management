// 2026-12-08 browser-simulation check of Scripts/app/asset-photo.js (photo column + slideshow).
// Run from the repo root: npm i --no-save jsdom@24 && node tests/js/asset-photo.slideshow.check.js
const path = require('path');
const { JSDOM } = require('jsdom');
const fs = require('fs');
const js = fs.readFileSync(path.join(__dirname, '../../src/AssetManagement.Web/Scripts/app/asset-photo.js'), 'utf8');
const dom = new JSDOM(`<!doctype html><body>
<div id="amAssetPhotoConfig" data-index-url="/nis/AssetPhotos/Index" data-list-url="/nis/AssetPhotos/List" data-thumb-url="/nis/AssetPhotos/Thumb" data-full-url="/nis/AssetPhotos/Full"></div>
<span class="am-asset-thumb is-empty" data-am-asset-photo="5" data-am-asset-name="Desk"></span>
<span class="am-asset-thumb is-empty" data-am-asset-photo="6" data-am-asset-name="Chair"></span>
<span class="am-asset-thumb is-empty" data-am-asset-photo="7" data-am-asset-name="Bin"></span>
</body>`, { runScripts: 'outside-only', pretendToBeVisual: true, url: 'http://localhost:8080/nis/Assets' });
const w = dom.window; const calls = [];
w.fetch = (url) => { calls.push(url); let body;
  if (url.includes('/Index')) body = { photos: { "5": 90, "6": 60 }, counts: { "5": 3, "6": 1 } };
  else if (url.includes('/List')) body = { id: 5, photos: [90, 85, 77] };
  return Promise.resolve({ ok: true, json: () => Promise.resolve(body) }); };
w.eval(js);
const sleep = ms => new Promise(r => setTimeout(r, ms));
const ok = (c, m) => { if (!c) { console.log('FAIL', m); process.exitCode = 1; } else console.log('ok', m); };
(async () => {
  await sleep(150);
  const [a, b, c] = w.document.querySelectorAll('.am-asset-thumb');
  ok(calls.filter(u => u.includes('/Index')).length === 1 && calls[0].includes('ids=5,6,7'), 'one index request ' + calls[0]);
  ok(a.classList.contains('has-photo') && a.querySelector('.am-asset-thumb__count')?.textContent === '3', 'badge 3 on asset 5');
  ok(b.classList.contains('has-photo') && !b.querySelector('.am-asset-thumb__count'), 'no badge on single-photo asset 6');
  ok(c.classList.contains('is-empty') && !c.classList.contains('has-photo') && c.querySelector('svg'), 'placeholder on asset 7');
  ok(/View 3 photos of Desk/.test(a.getAttribute('aria-label')), 'aria label count');
  // pinned open asset 5
  a.dispatchEvent(new w.MouseEvent('click', { bubbles: true }));
  await sleep(50);
  const m = w.document.querySelector('.am-photo-modal');
  const img = m.querySelector('.am-photo-modal__img'); const counter = m.querySelector('.am-photo-modal__counter');
  ok(!m.hidden && m.classList.contains('is-pinned'), 'modal pinned open');
  ok(calls.some(u => u.includes('/List?id=5')), 'list request for asset 5');
  ok(counter.textContent === '1 / 3' && !counter.hidden, 'counter 1 / 3: ' + counter.textContent);
  ok(img.getAttribute('src').includes('id=5&doc=90&v=90'), 'first slide doc 90: ' + img.getAttribute('src'));
  m.querySelector('[data-am-photo-next]').click();
  ok(counter.textContent === '2 / 3' && img.getAttribute('src').includes('doc=85'), 'next arrow -> 2 / 3 doc 85');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
  ok(counter.textContent === '3 / 3' && img.getAttribute('src').includes('doc=77'), 'ArrowRight -> 3 / 3');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
  ok(counter.textContent === '1 / 3', 'wraps to 1 / 3');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
  ok(counter.textContent === '3 / 3', 'ArrowLeft wraps back to 3 / 3');
  m.querySelector('[data-am-photo-prev]').click();
  ok(counter.textContent === '2 / 3', 'back arrow -> 2 / 3');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
  ok(m.hidden, 'Esc closes');
  // single photo asset: no arrows/counter, no list request
  const before = calls.length;
  b.dispatchEvent(new w.MouseEvent('click', { bubbles: true }));
  await sleep(30);
  ok(!m.hidden && m.querySelector('[data-am-photo-next]').hidden && m.querySelector('[data-am-photo-prev]').hidden && counter.hidden, 'single photo: no arrows, no counter');
  ok(calls.length === before, 'single photo: no list request');
  ok(img.getAttribute('src').includes('id=6&doc=60'), 'single photo src');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
  // ---- hover mode
  const dlg = () => m.querySelector('.am-photo-modal__dialog');
  const over = (el, rel) => el.dispatchEvent(new w.MouseEvent('mouseover', { bubbles: true, relatedTarget: rel || null }));
  const out = (el, rel) => el.dispatchEvent(new w.MouseEvent('mouseout', { bubbles: true, relatedTarget: rel || null }));
  ok(!m.querySelector('.am-photo-modal__hint') && !/Click the photo/.test(m.innerHTML), 'no "click first" hint');
  over(a); await sleep(200);
  ok(!m.hidden && !m.classList.contains('is-pinned') && counter.textContent === '1 / 3', 'hover opens slideshow at 1 / 3');
  ok(calls.filter(u => u.includes('/List')).length === 1, 'photo list cached');
  ok(!m.querySelector('[data-am-photo-next]').hidden, 'arrows show on hover');
  await sleep(2400);
  ok(counter.textContent === '2 / 3', 'hover auto-advances: ' + counter.textContent);
  // move from thumbnail into the pop-up
  out(a, img); over(img, a);
  await sleep(700);
  ok(!m.hidden, 'stays open while pointer is over the pop-up');
  const c0 = counter.textContent; await sleep(2500);
  ok(counter.textContent === c0, 'auto-advance paused over the pop-up (' + c0 + ')');
  m.querySelector('[data-am-photo-next]').click();
  ok(counter.textContent === '3 / 3' && !m.hidden && !m.classList.contains('is-pinned'), 'next arrow works on hover without a click first');
  m.querySelector('[data-am-photo-prev]').click();
  ok(counter.textContent === '2 / 3', 'back arrow works on hover');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'ArrowRight', bubbles: true }));
  ok(counter.textContent === '3 / 3', 'arrow key works on hover');
  await sleep(2500);
  ok(counter.textContent === '3 / 3', 'still paused after arrow use');
  // pointer leaves pop-up back to the thumbnail: stays open, auto-advance again
  out(img, a); over(a, img);
  await sleep(700);
  ok(!m.hidden, 'back on thumbnail: stays open');
  // pointer leaves both
  out(a, w.document.body);
  await sleep(150);
  ok(!m.hidden, 'small close delay: still open at 150 ms');
  await sleep(500);
  ok(m.hidden, 'closes after pointer leaves thumbnail and pop-up');
  // leave the pop-up to the page
  over(a); await sleep(200); out(a, img); over(img, a); await sleep(100);
  out(img, w.document.body); await sleep(650);
  ok(m.hidden, 'closes after pointer leaves the pop-up to the page');
  // switching thumbnails while open needs a longer rest
  over(a); await sleep(200);
  out(a, b); over(b, a); await sleep(250);
  ok(!m.hidden && img.getAttribute('src').includes('id=5'), 'crossing another thumbnail quickly does not switch');
  await sleep(400);
  ok(!m.hidden && img.getAttribute('src').includes('id=6'), 'resting on another thumbnail switches to it');
  out(b, w.document.body); await sleep(650);
  ok(m.hidden, 'closed');
  // click the photo in a hover pop-up keeps it open (pinned)
  over(a); await sleep(200); out(a, img); over(img, a);
  img.click();
  ok(m.classList.contains('is-pinned') && !m.hidden, 'click on hover photo pins it');
  out(img, w.document.body); await sleep(650);
  ok(!m.hidden, 'pinned pop-up does not close on mouse out');
  w.document.dispatchEvent(new w.KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
  ok(m.hidden, 'Esc closes pinned');
  const css = fs.readFileSync(path.join(__dirname, '../../src/AssetManagement.Web/Content/css/am-asset-photo.css'), 'utf8');
  ok(/\.am-photo-modal__dialog \{\s*pointer-events: auto;/.test(css), 'CSS: pop-up box takes the mouse in hover mode');
  process.exit();
})();
