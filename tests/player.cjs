const { chromium } = require('playwright-core');
const fs = require('node:fs'),
  path = require('node:path'),
  assert = require('node:assert/strict');
const config = process.argv[2] || 'Release';
assert.ok(['Release', 'Debug'].includes(config));
const output = path.join(__dirname, '..', 'artifacts', 'tests', config);
const fromFile = (name) => fs.readFileSync(path.join(output, name), 'utf8').replace(/^\uFEFF/, '');
const sample = JSON.parse(fromFile('archivemenu.json'));
const script = fromFile('panel-bundle.js');
const html =
  '<html class="bili_dark"><head><style>body{margin:0;background:#101015;color:#eee;font-family:Microsoft YaHei UI}.app_player--header{background:#1e2022;height:48px;padding:0 12px;display:flex;align-items:center;justify-content:space-between;-webkit-app-region:drag}.app_player--header-left{flex:none;width:202px;}.app_player--header-right{display:flex;align-items:center}.native{flex:none;width:282px;text-align:center;font-size:17px}.app_player--wrap{height:calc(100vh - 48px);background:linear-gradient(#393a43,#212832)}.light body{background:white;color:#222}.light .app_player--header{background:#eee}.light .app_player--wrap{background:#dfe3ec}@media(max-width:550px){.app_player--header-left{width:94px}.native{width:205px}}</style></head><body><div id="app"><div class="app_player--header"><div class="app_player--header-left">返回主页</div><div class="app_player--header-right"><div class="native">⁝　 |　 ≡　 —　 ▢　 ×</div></div></div><div class="app_player--wrap"><div class="bpx-player-video-wrap"><video></video></div></div></div></body></html>';

// Grant no access to an existing browser profile. All page and caption requests are mocked.
async function run(browser, test) {
  const ctx = await browser.newContext({
    viewport: { width: 1280, height: 672 },
    deviceScaleFactor: 1.25,
    serviceWorkers: 'block',
  });
  try {
    await ctx.route('**/*', (r) =>
      r.request().resourceType() === 'document'
        ? r.fulfill({ body: html, contentType: 'text/html' })
        : r.abort(),
    );
    const page = await ctx.newPage();
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.toString()));
    page.setDefaultTimeout(6000);
    await page.goto('https://bilipc.bilibili.com/player.html', { waitUntil: 'domcontentloaded' });
    await test(page, errors);
    assert.deepEqual(errors, []);
  } finally {
    await ctx.close();
  }
}
async function mock(page, current = sample.list[0]) {
  await page.evaluate((book) => {
    let first = book.pages[0];
    window.fake = {
      cid: Number(first.cid),
      videoData: {
        View: {
          bvid: book.bv,
          owner: { mid: 431073645 },
          pages: book.pages.map((p) => ({ ...p, cid: Number(p.cid), duration: p.len, page: p.p })),
          title: book.title,
        },
      },
    };
    document.querySelector('#app').__vue_app__ = {
      config: { globalProperties: { $pinia: { _s: new Map([['usePlayerStore', window.fake]]) } } },
    };
    window.getPlayerResumeInfo = () => ({ query: { bvid: book.bv, cid: first.cid } });
    let v = document.querySelector('video');
    Object.defineProperties(v, {
      readyState: { value: 4 },
      duration: { value: first.len },
      currentTime: { value: first.sec, writable: true },
      paused: { value: true, writable: true },
      play: { value: () => Promise.resolve() },
    });
  }, current);
  const ev = (s) => page.evaluate(s);
  const loc = (s) => page.locator('#yy-guide-tools').locator(s);
  const click = (s) => loc(s).first().click();
  const shot = async (name) => {
    await page.waitForTimeout(190);
    const b = await loc('section').boundingBox();
    if (!b) throw Error('no menu');
    console.log(name, JSON.stringify(b));
    await page.screenshot({
      path: path.join(output, name + '.png'),
      clip: { x: Math.max(0, b.x - 5), y: Math.max(0, b.y - 2), width: b.width + 10, height: b.height + 5 },
    });
    const size = page.viewportSize();
    assert(
      b.x >= 0 && b.y >= 0 && b.x + b.width < size.width + 1 && b.y + b.height < size.height + 1,
      'panel within window',
    );
  };
  const poll = () => ev('window.__yyGuideRemote2.poll()');
  const push = async (d) => page.evaluate((data) => window.__yyGuideRemote2.update(data, true, ''), d);

  return { ev, loc, click, shot, poll, push };
}
async function cues(page, errors) {
  const { ev, loc, click, shot, poll, push } = await mock(page);
  const first = sample.list[0];
  const lines = [
    [2, 3, '来把怪清一下'],
    [3.1, 4, '好的清完怪之后'],
    [4, 6, '清一下怪'],
    [8, 9, '我们过一下'],
    [9, 10, '对话'],
    [10, 11, '过完剧情之后'],
    [16, 17, '不需要打怪'],
    [20, 21, '我们来把怪打一下'],
    [26, 27, '跟他对话'],
    [28, 29, '过一下剧情'],
    [34, 35, '清一下怪'],
    [first.pages[0].len - 2, first.pages[0].len - 0.2, '下期再见'],
  ].map(([from, to, content]) => ({ from, to, content }));

  await page.route('https://api.bilibili.com/x/player/**', async (route) => {
    const u = new URL(route.request().url());
    let { bvid, cid, aid } = Object.fromEntries(u.searchParams.entries());
    if (!bvid) bvid = first.bv;
    if (cid === '500')
      return route.fulfill({
        status: 403,
        headers: {
          'access-control-allow-origin': 'https://bilipc.bilibili.com',
          'access-control-allow-credentials': 'true',
        },
        body: 'bad',
      });
    if (cid === '404') {
      cid = '4321';
    }
    if (cid === '400') await new Promise((r) => setTimeout(r, 620));
    await route.fulfill({
      headers: {
        'access-control-allow-origin': 'https://bilipc.bilibili.com',
        'access-control-allow-credentials': 'true',
      },
      json: {
        code: 0,
        data: {
          bvid,
          cid,
          aid,
          subtitle: {
            subtitles: [{ lan: 'ai-zh', subtitle_url: '//aisubtitle.hdslb.com/bfs/ai_subtitle/' + cid }],
          },
        },
      },
    });
  });
  await page.route('https://aisubtitle.hdslb.com/**', async (r) =>
    r.fulfill({ headers: { 'access-control-allow-origin': '*' }, json: { body: lines } }),
  );
  await page.evaluate(() => {
    let v = (window.v = document.querySelector('video'));
    window.fake.videoData.View.aid = 874635;
    window.pauses = 0;
    v.pause = () => {
      v.paused = true;
      window.pauses++;
      v.dispatchEvent(new Event('pause'));
    };
    const fire = (kind) => v.dispatchEvent(new Event(kind));
    window.step = (time, kind) => {
      v.currentTime = time;
      fire(kind || 'timeupdate');
      return [v.paused, window.pauses];
    };
    window.resume = () => {
      v.paused = false;
      fire('play');
    };
    window.seek = (t) => {
      v.currentTime = t;
      fire('seeking');
      fire('seeked');
    };
    window.switchP = (cid) => {
      fake.cid = Number(cid);
      window.fake.videoData.View.pages = [{ ...window.fake.videoData.View.pages[0], cid: Number(cid) }];
      window.getPlayerResumeInfo = () => ({ query: { bvid: fake.videoData.View.bvid, cid: String(cid) } });
      seek(0);
      window.__yyGuideRemote2.poll();
    };
    v.currentTime = 0;
  });
  const ready = () =>
    page.waitForFunction(() =>
      document
        .querySelector('#yy-guide-tools')
        .shadowRoot.querySelector('#cueInfo')
        .textContent.includes('下次'),
    );
  const read = () => loc('#cueInfo').textContent();
  assert.equal(await ev(script), 'ready');
  await poll();
  await push(sample);
  await poll();
  await click('#live');
  await ready();
  assert.equal(await read(), '下次 00:03 · 清怪');
  await shot('cueGuide');
  await click('#close');
  await ev('resume()');
  assert.deepEqual(await ev('step(1);step(2);step(2.98)'), [false, 0]);
  assert.deepEqual(await ev('step(3.03)'), [true, 1]);
  assert(await loc('#cuePause').isVisible());
  await page.screenshot({
    path: path.join(output, 'cueToast.png'),
    clip: { x: 435, y: 54, width: 410, height: 90 },
  });
  assert.deepEqual(await ev('resume();step(3.2);step(4);step(5);step(6.1)'), [false, 1]);
  assert(!(await loc('#cuePause').isVisible()));
  assert.deepEqual(await ev('seek(0);step(1);step(2);step(3.07)'), [false, 1]);
  await poll();
  assert.deepEqual(await ev('seek(8);v.playbackRate=2;step(9.1);step(10.04)'), [true, 2]);
  console.log(
    'PASS precise triggers, manual resume, short replay, duplicate fight, split talk, double speed',
  );
  assert.deepEqual(await ev('resume();seek(20.9);seek(21.2);step(22)'), [false, 2]);
  await click('#live');
  assert.equal(await loc('#cueTalk').textContent(), '对话/剧情');
  await click('#cueTalk');
  assert.equal(await read(), '下次 00:35 · 清怪');
  assert.deepEqual(await ev('seek(26.7);step(27.1)'), [false, 2]);
  assert.deepEqual(await ev('seek(28.7);step(29.1)'), [false, 2]);
  await click('#cueFight');
  assert.equal(await read(), '已关闭');
  assert.deepEqual(await ev('seek(34.8);step(35.1)'), [false, 2]);
  await ev(script);
  await poll();
  await push(sample);
  await click('#live');
  assert.equal(await read(), '已关闭');
  assert.equal(await loc('#cueBar').count(), 1);
  await ev('seek(0)');
  await click('#cueFight');
  await click('#cueTalk');
  await ready();
  await page.setViewportSize({ width: 405, height: 426 });
  await poll();
  await shot('cueSmall');
  await page.setViewportSize({ width: 390, height: 375 });
  await poll();
  await shot('cueTiny');
  assert(await loc('#cueBar').isVisible());
  await page.setViewportSize({ width: 1280, height: 672 });
  await poll();
  assert.deepEqual(await ev('seek(34.4);step(35.05)'), [true, 3]);
  assert.deepEqual(await ev('resume();seek(12);seek(34.4);step(35.05)'), [true, 4]);
  console.log('PASS seek across cue, independent switches, saved settings, replay re-arms after 15s rewind');
  assert.deepEqual(await ev('seek(20.6);step(21.05)'), [true, 4]);
  assert.deepEqual(await ev('resume();seek(20.7);fake.adLoading=true;step(21.01)'), [false, 4]);
  assert.deepEqual(await ev('fake.adLoading=false;seek(26.6);fake.videoData.View.owner.mid=1;step(27.05)'), [
    false,
    4,
  ]);
  await poll();
  assert(!(await loc('#cueBar').isVisible()));
  await ev('fake.videoData.View.owner.mid=431073645;switchP(400)');
  await page.waitForTimeout(340);
  await ev('switchP(500)');
  await page.waitForTimeout(820);
  assert.equal(await read(), '字幕读取失败');
  assert(await loc('#cueRetry').isVisible());
  assert.deepEqual(await ev('seek(2.7);step(3.1)'), [false, 4]);
  await ev('switchP(404)');
  await page.waitForTimeout(500);
  assert.deepEqual(await ev('seek(2.7);step(3.1)'), [false, 4]);
  assert.equal(await read(), '读取字幕中…');
  console.log(
    'PASS skip manually paused media, ads, other UPs, stale or mismatched responses and failed tracks',
  );
  await ev('switchP(500)');
  await page.waitForTimeout(380);
  await poll();
  await ev(
    'window.caption=document.createElement("div");caption.className="bpx-player-subtitle-wrap";caption.innerHTML="<span class=bili-subtitle-x-subtitle-panel-major-group>清一下怪</span>";document.body.append(caption);window.line=caption.firstChild;step(53)',
  );
  await poll();
  assert.equal(await read(), '跟随屏幕字幕');
  assert.equal(await ev('pauses'), 4);
  await ev('step(53.8);line.textContent="清完怪之后"');
  await poll();
  assert.equal(await ev('pauses'), 5);
  await ev('resume();step(54.5)');
  await poll();
  await ev('step(55.2);line.textContent="过完对话之后"');
  await poll();
  assert.equal(await ev('pauses'), 5);
  await ev('step(56);line.textContent="再对话一下"');
  await poll();
  await ev('step(57);line.textContent=""');
  await poll();
  assert.equal(await ev('pauses'), 6);
  await ev('resume();step(57.2);line.textContent="过一下剧情"');
  await poll();
  await ev('step(58);line.textContent=""');
  await poll();
  assert.equal(await ev('pauses'), 7);
  assert.equal(await read(), '已停在剧情指令');
  await ev('resume();step(59);line.textContent="把怪清一下"');
  await poll();
  await ev('seek(100);line.textContent=""');
  await poll();
  assert.equal(await ev('pauses'), 7);
  await ev('caption.remove()');
  console.log(
    'PASS rendered subtitle fallback, post-action narration, stop on caption change, ignore seeking',
  );
  await ev('switchP(402)');
  await ready();
  await poll();
  await ev('seek(2.9);v.playbackRate=1;step(2.9);v.currentTime=3.025');
  await page.waitForTimeout(200);
  assert.equal(await ev('pauses'), 8);
  await ev('resume();seek(9.85);window.__yyGuideRemote2.remove();step(10.03)');
  assert.equal(await ev('pauses'), 8);
  assert.deepEqual(errors, []);
  console.log('PASS scheduled stop between polls, cleanup, no page errors');
}
async function recentui(page) {
  const examples = JSON.parse(fromFile('recent.json'));
  const { ev, loc, click, shot, poll, push } = await mock(page, examples[0]);
  const list = [...examples, ...sample.list.filter(b => b.seriesKey || b.completed)];
  await page.setViewportSize({ width: 1280, height: 760 });
  await page.evaluate(() => {
    const cues = [{ startTime: 201, endTime: 207, text: '过一下对话' }];
    Object.defineProperty(document.querySelector('video'), 'textTracks', { value: [{ language: 'zh-CN', cues }] });
  });
  assert.equal(await ev(script), 'ready');
  await poll();
  await push({ reset: true, list, order: list.map(b => b.bv) });
  await poll();
  await click('#live');
  await loc('#query').blur();
  const headers = () => loc('.card .headline').evaluateAll(rows =>
    rows.map(row => [...row.children].filter(el => el.offsetWidth).map(el => el.textContent)));
  const expected = [['星穹铁道', '4.7', '宝箱全收集'], ['原神', '7.2', '一条龙全收集'], ['原神', '7.2', '开图主线']];
  assert.deepEqual(await headers(), expected);
  assert.equal(await loc('.card .routeTitle').first().textContent(), '星舟港(1)');
  assert.equal(await loc('.card .routeTitle').nth(1).textContent(), '冬境 · 风雪城市区(2)');
  await page.evaluate(() => window.__yyGuideRemote2.update(null, true, '', {
    kind: 'active', text: '星铁 20%', detail: '星铁 100% → 20%  ·  B 站音量不变',
    button: '恢复', visible: true, game: '星铁',
  }));
  await poll();
  await shot('recentDark');
  await page.evaluate(() => window.__yyGuideRemote2.update(null, true, '', {
    kind: 'raised', id: '星铁|raised', text: '星铁 40%', detail: '攻略暂停 · 星铁 40% · 继续播放时 20%',
    button: '恢复', visible: true, game: '星铁', audio: { mode: 'open', pauseLevel: 40, pauseTips: true }
  }));
  assert.equal(await loc('#soundChip span').innerText(), '星铁 40%');
  assert(await loc('.volumeRow.raised').isVisible());
  await shot('paused-volume');
  await click('#soundToggle');
  assert.deepEqual((await poll()).action, {op:'sound', id:'星铁|raised'});
  await ev("document.documentElement.className='light'");
  await poll();
  await shot('recentLight');
  await page.setViewportSize({ width: 360, height: 720 });
  await poll();
  await shot('recentNarrow');
  assert.deepEqual(await headers(), expected);
  assert(await loc('.headline, .headline span').evaluateAll(nodes =>
    nodes.every(n => n.scrollWidth <= n.clientWidth + 1)), 'game, version and type fit the narrow panel');
  await loc('#query').fill('银翼峰');
  assert.equal(await loc('.card').count(), 1);
  await click('.summary');
  assert.deepEqual((await poll()).action, { op: 'resume', id: examples[1].bv + '_' + examples[1].latest });
  console.log('PASS compact recent guides, full area search and exact resume target');
}
async function archiveui(page, errors) {
  const { ev, loc, click, shot, poll, push } = await mock(page);
  // Synthetic subtitles let the preview and the archive tests run with all network requests blocked.
  await page.evaluate(() => {
    const video = document.querySelector('video');
    const cues = [
      { startTime: 141, endTime: 143, text: '把怪清一下' },
      { startTime: 300, endTime: 304, text: '跟他对话' },
    ];
    Object.defineProperty(video, 'textTracks', { value: [{ language: 'zh-CN', cues }] });
  });
  assert.equal(await ev(script), 'ready');
  await poll();
  await push(sample);
  await poll();
  await click('#live');
  const titles = () => loc('.card .headline').evaluateAll(rows =>
    rows.map(row => [...row.children].map(el => el.textContent).filter(Boolean).join(' ')));
  const up = sample.list.find((b) => b.chapter === 1),
    down = sample.list.find((b) => b.chapter === 2);
  const route = sample.list.find((b) => b.pages.length === 23),
    done = sample.list.find((b) => b.completed);
  const seriesHeading = '原神 7.2 开图主线', routeHeading = '原神 7.2 一条龙全收集',
    doneHeading = '原神 7.0 一条龙全收集';
  const active = [seriesHeading, routeHeading];
  const change = async (list, message = '', token = '') =>
    page.evaluate(
      ({ list, order, message, token }) =>
        window.__yyGuideRemote2.update({ reset: false, list, order }, true, message, null, token),
      { list, order: sample.order, message, token },
    );
  const set = async (books, completed, token = '') =>
    change(
      books.map((b) => ({ ...b, completed, completedAt: completed ? Date.now() : 0 })),
      token ? (completed ? '已完成并归档' : '已恢复到常用列表') : '',
      token,
    );
  const command = async (sel, op, id) => {
    await page.waitForTimeout(340);
    await click(sel);
    const result = await poll();
    assert.deepEqual(result.action, { op, id }, sel);
  };
  assert.deepEqual(await titles(), active);
  assert.equal(await loc('#completed b').textContent(), '1');
  const badge = {
    kind: 'active',
    text: '原神 20%',
    detail: '原神 60% → 20%  ·  B 站音量不变',
    button: '恢复',
    visible: true,
    game: '原神',
  };
  await page.evaluate((sound) => window.__yyGuideRemote2.update(null, true, '', sound), badge);
  await loc('#query').blur();
  assert.equal(await loc('#cueInfo').textContent(), '下次 02:23 · 清怪');
  await shot('archiveHome');
  await page.evaluate(() => window.__yyGuideRemote2.update(null, true, '', null));
  await loc('#query').fill('向北出发');
  assert(!(await loc('.series .finish').isVisible()));
  await click('#completed');
  assert.equal(await loc('#head strong').textContent(), '已完成');
  assert.equal(await loc('#query').inputValue(), '');
  assert.deepEqual(await titles(), [doneHeading]);
  await shot('archiveList');
  await click('.manage');
  assert.equal(await loc('button[data-group="已完成"]').count(), 0);
  await click('#back');
  await click('#back');
  assert.equal(await loc('#query').inputValue(), '向北出发');
  await click('#clear');
  console.log('PASS migrated item and no duplicate folder, isolated archive search, partial hit protection');
  await click('.series .go');
  assert.deepEqual(await titles(), [up.episodeTitle, down.episodeTitle]);
  await command('.finish', 'complete', up.bv);
  await set([up], true, 'token1');
  assert.deepEqual(await titles(), [down.episodeTitle]);
  await shot('archiveUndo');
  const bar = await loc('#msg').boundingBox(),
    box = await loc('#list').boundingBox();
  assert(bar.y >= box.y + box.height - 1, 'undo does not cover the current guide progress');
  await command('#undoCompletion', 'undoCompletion', 'token1');
  await change([up], '已撤销');
  assert.deepEqual(await titles(), [up.episodeTitle, down.episodeTitle]);
  await command('#finishGroup', 'complete', up.seriesKey);
  await set([up, down], true, 'token2');
  assert.deepEqual(await titles(), [routeHeading]);
  assert.equal(await loc('#completed b').textContent(), '3');
  await click('#completed');
  assert.deepEqual(await titles(), [seriesHeading, doneHeading]);
  await click('.series .go');
  assert.deepEqual(await titles(), [up.episodeTitle, down.episodeTitle]);
  assert.equal(await loc('#finishGroup').textContent(), '整栏恢复');
  await command('.finish', 'restore', up.bv);
  await set([up], false, 'token3');
  assert.deepEqual(await titles(), [down.episodeTitle]);
  await click('#back');
  await click('#back');
  assert.deepEqual(await titles(), active);
  assert.equal(await loc('.series .routeTitle').textContent(), up.episodeTitle);
  console.log('PASS finish and undo, whole series, partial restore, latest active route');
  await click('.card:not(.series) .go');
  assert.equal(await loc('.routeBox').count(), 23);
  await command('#finishGroup', 'complete', route.bv);
  await set([route], true, 'token4');
  assert.deepEqual(await titles(), [seriesHeading]);
  await command('.series .finish', 'complete', up.seriesKey);
  await set([up], true, 'token5');
  assert.equal(await loc('.card').count(), 0);
  assert((await loc('#empty').textContent()).includes('已完成'));
  await click('#completed');
  assert.equal(await loc('.card').count(), 3);
  await click('[data-id="' + route.bv + '"] .go');
  assert.equal(await loc('.routeBox').count(), 23);
  await click('#back');
  await command('.series .finish', 'restore', up.seriesKey);
  await set([up, down], false, 'token6');
  assert.equal(await loc('.series').count(), 0);
  await click('#back');
  assert.equal(await loc('.series .actions span').innerText(), '已收录 2 集');
  await click('#close');
  await click('#live');
  assert.equal(await loc('#head strong').textContent(), '原神攻略遥控器');
  console.log(
    'PASS multi-part completion, empty state, archive contains independently grouped routes and series',
  );
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.setViewportSize({ width: 410, height: 430 });
  await poll();
  await click('#completed');
  assert.equal(await loc('#list').evaluate((n) => n.getAnimations().length), 0);
  await shot('archiveSmall');
  await click('#back');
  await click('.series .go');
  await shot('archiveSeriesSmall');
  assert.deepEqual(errors, []);
  console.log('PASS reduced motion and small view');
  const multi = JSON.parse(fromFile('sound-multi.json'));
  await page.evaluate((m) => window.__yyGuideRemote2.update(null, true, '', m), multi);
  await poll();
  await command('.finish', 'complete', up.bv);
  await page.evaluate(
    ({ m, b, order }) =>
      window.__yyGuideRemote2.update(
        { reset: false, order, list: [{ ...b, completed: true, completedAt: Date.now() }] },
        true,
        '已完成并归档',
        m,
        'small',
      ),
    { m: multi, b: up, order: sample.order },
  );
  await shot('archiveSmallAudio');
  assert.equal(await loc('.volumeRow').count(), 3);
  await command('#undoCompletion', 'undoCompletion', 'small');
  assert.deepEqual(errors, []);
    console.log('PASS undo remains clickable with all three game badges on a small screen');
    const many = { ...multi, games: Array.from({ length: 28 }, (_, i) => ({
      ...multi.games[1], game: '测试' + i, id: '测试' + i + '|active', detail: '测试' + i + ' 60% → 20%'
    })) };
    await page.evaluate((m) => window.__yyGuideRemote2.update(null, true, '', m), many);
    assert.equal(await loc('.volumeRow').count(), 28);
    assert(await loc('#soundLine').evaluate(el => el.scrollHeight > el.clientHeight), 'volume rows scroll');
    await command('.volumeRow:last-child button', 'sound', '测试27|active');
    assert.deepEqual(errors, []);
    console.log('PASS small panel with 28 volume rows, last game restore');
}
async function cuemedia(page, errors) {
  await page.route('https://api.bilibili.com/x/player/**', async (r) => {
    await r.fulfill({
      headers: {
        'access-control-allow-origin': 'https://bilipc.bilibili.com',
        'access-control-allow-credentials': 'true',
      },
      json: {
        code: 0,
        data: {
          bvid: 'BVDemo000001',
          cid: 10001,
          aid: 874635,
          subtitle: {
            subtitles: [
              { lan: 'ai-zh', subtitle_url: '//aisubtitle.hdslb.com/bfs/ai_subtitle/prod/demo.json' },
            ],
          },
        },
      },
    });
  });
  await page.route('https://aisubtitle.hdslb.com/**', async (r) =>
    r.fulfill({
      headers: { 'access-control-allow-origin': '*' },
      json: {
        body: [
          { from: 0.1, to: 1.1, content: '把怪清一下' },
          { from: 1.1, to: 2.1, content: '清完怪之后' },
          { from: 2.2, to: 3.4, content: '来跟他对话' },
          { from: 3.4, to: 4, content: '过完剧情之后' },
          { from: 4, to: 4.6, content: '过一下剧情' },
        ],
      },
    }),
  );
  await page.evaluate(async () => {
    const rate = 16000,
      n = rate * 5;
    const data = new Uint8Array(44 + 2 * n),
      view = new DataView(data.buffer);
    const str = (i, s) => [...s].forEach((c, j) => (data[i + j] = c.charCodeAt(0)));
    str(0, 'RIFF');
    view.setUint32(4, n * 2 + 36, true);
    str(8, 'WAVEfmt ');
    view.setUint32(16, 16, true);
    view.setUint16(20, 1, true);
    view.setUint16(22, 1, true);
    view.setUint32(24, rate, true);
    view.setUint32(28, rate * 2, true);
    view.setUint16(32, 2, true);
    view.setUint16(34, 16, true);
    str(36, 'data');
    view.setUint32(40, n * 2, true);
    const v = (window.v = document.querySelector('video'));
    v.muted = true;
    const ready = new Promise((resolve, reject) => {
      v.oncanplay = () => resolve();
      v.onerror = () => reject('silent wav');
    });
    v.src = URL.createObjectURL(new Blob([data], { type: 'audio/wav' }));
    await ready;
    const cid = 10001,
      bvid = 'BVDemo000001';
    const fake = {
      cid,
      videoData: {
        View: {
          bvid,
          aid: 874635,
          owner: { mid: 431073645 },
          title: '测试',
          pages: [{ cid, duration: 5, page: 1, part: '测试' }],
        },
      },
    };
    document.querySelector('#app').__vue_app__ = {
      config: { globalProperties: { $pinia: { _s: new Map([['usePlayerStore', fake]]) } } },
    };
    window.getPlayerResumeInfo = () => ({ query: { bvid, cid } });
  });
  assert.equal(await page.evaluate(script), 'ready');
  await page.evaluate(() => {
    window.loop = setInterval(() => window.__yyGuideRemote2.poll(), 270);
    window.__yyGuideRemote2.poll();
  });
  await page.waitForFunction(() =>
    document
      .querySelector('#yy-guide-tools')
      .shadowRoot.querySelector('#cueInfo')
      .textContent.includes('下次'),
  );
  for (const [t, kind, rate] of [
    [1.1, '清怪', 1],
    [3.4, '对话', 2],
    [4.6, '剧情', 1],
  ]) {
    await page.evaluate(async (r) => {
      v.playbackRate = r;
      await v.play();
    }, rate);
    await page.waitForFunction(() => v.paused, null, { timeout: 3800 });
    let at = await page.evaluate(() => v.currentTime),
      msg = await page.locator('#yy-guide-tools').locator('#cuePause').textContent();
    assert(msg.includes(kind));
    assert(at >= t - 0.025 && at < t + 0.39);
    console.log(
      'PASS real HTML media element',
      kind,
      rate + 'x',
      Math.round((at - t) * 1000) + 'ms from target',
    );
    await page.waitForTimeout(200);
  }
  await page.evaluate(() => v.play());
  await page.waitForFunction(() => v.ended);
  await page.evaluate(() => {
    clearInterval(loop);
    window.__yyGuideRemote2.remove();
    URL.revokeObjectURL(v.src);
  });
  assert.deepEqual(errors, []);
  console.log('PASS manual continue to natural end');
}

async function singleScreen(page) {
  const examples = JSON.parse(fromFile('recent.json'));
  const { ev, loc, click, shot, poll, push } = await mock(page, examples[0]);
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.evaluate(() => {
    const cues = [{ startTime: 201, endTime: 207, text: '过一下剧情' }];
    Object.defineProperty(document.querySelector('video'), 'textTracks', { value: [{ language: 'zh-CN', cues }] });
  });
  await ev(script);
  await ev("document.title='演示攻略';window.v=document.querySelector('video');v.style.cssText='width:960px;height:600px;object-fit:contain';Object.defineProperties(v,{videoWidth:{value:1920},videoHeight:{value:1080}})");
  await push({ reset: true, list: examples, order: examples.map((b) => b.bv) });
  const single = (enabled, corner = 1, size = 1) =>
    page.evaluate((opts) => window.__yyGuideRemote2.update(null, false, '', null, '', opts), { enabled, corner, size });
  assert.equal((await poll()).viewport, null);
  await single(true);
  const area = (await poll()).viewport;
  assert.deepEqual(area, { x: 0, y: 78 / 720, w: 960 / 1280, h: 540 / 720, aspect: 1280 / 720, title: '演示攻略' });
  assert(await loc('#mini').isVisible());
  assert(await loc('#main').isHidden() && await loc('#second').isHidden());
  await click('#mini');
  const off = (await poll()).action;
  assert.equal(off.op, 'overlay');
  assert.equal(off.id, 'off');
  await single(false);
  assert.equal((await poll()).viewport, null);
  await click('#live');
  assert(await loc('#miniTools').isVisible());
  assert.equal(await loc('#miniToggle').getAttribute('aria-pressed'), 'false');
  await ev("window.__yyGuideRemote2.update(null,false,'',null,'',{enabled:false},{hotkeys:true,keyNames:['F9','F7','F8','Alt+U','Alt+I']})");
  assert.match(await loc('#miniToggle').getAttribute('title'), /Alt\+U.*Alt\+I/);
  assert.equal(await loc('#cuePause span').textContent(), 'F9 继续');
  await click('#miniToggle');
  assert.equal((await poll()).action.id, 'on');
  await single(true);
  assert.equal((await poll()).viewport, null);
  assert.equal(await loc('#miniCorner').inputValue(), '右上角');
  assert.equal(await loc('#miniSize').inputValue(), '标准');
  await page.evaluate(() => window.__yyGuideRemote2.update(null, false, '', {
    kind: 'active', text: '星铁 20%', detail: '星铁 100% → 20%  ·  B 站音量不变',
    button: '恢复', visible: true, game: '星铁',
  }, '', { enabled: true, corner: 1, size: 1 }));
  await poll();
  await page.mouse.move(2, 2);
  await shot('singleScreen');
  await loc('#miniCorner').selectOption({ index: 2 });
  assert.equal((await poll()).action.id, 'corner2');
  await loc('#miniSize').selectOption({ index: 0 });
  assert.equal((await poll()).action.id, 'size0');
  await single(true, 2, 0);
  assert.equal(await loc('#miniCorner').inputValue(), '右下角');
  assert.equal(await loc('#miniSize').inputValue(), '小');
  await page.setViewportSize({ width: 390, height: 375 });
  await poll();
  assert(await loc('#compact').isHidden() && await loc('#miniTools').isVisible());
  await shot('singleNarrow');
  const multi = JSON.parse(fromFile('sound-multi.json'));
  await page.evaluate((badge) => window.__yyGuideRemote2.update(null, false, '', badge, '',
    { enabled: true, corner: 2, size: 0 }), multi);
  for (const height of [375, 401, 445, 512, 600]) {
    await page.setViewportSize({ width: 660, height });
    await poll();
    assert(await loc('#list').evaluate((el) => el.clientHeight >= 96), 'room for the most recent guide');
    assert(await loc('#guides').evaluate((el) => el.scrollWidth <= el.clientWidth + 1), 'no horizontal overflow');
    await loc('.card .summary').first().scrollIntoViewIfNeeded();
    await click('#miniCorner');
    await page.keyboard.press('Escape');
    if (await loc('#guides').isHidden()) await click('#live');
  }
  await page.setViewportSize({ width: 390, height: 375 });
  await push(null);
  assert(await loc('#miniTools').isHidden() && await loc('#compact').isVisible());
  await click('#two');
  assert.equal((await poll()).action.op, 'second');
  await page.setViewportSize({ width: 1280, height: 720 });
  await single(true);
  await ev('window.fake.adLoading = true');
  assert.equal((await poll()).viewport, null);
  await ev('window.fake.adLoading = false;window.fake.videoData.View.owner.mid = 7');
  assert.equal((await poll()).viewport, null);
  await ev('window.fake.videoData.View.owner.mid = 431073645');
  await click('#live');
  await ev("window.dispatchEvent(new Event('blur'))");
  assert(await loc('#guides').isHidden());
  assert.deepEqual((await poll()).viewport, area);
  await push(null);
  assert(await loc('#mini').isHidden() && await loc('#main').isVisible() && await loc('#second').isVisible());
  await click('#main');
  assert.equal((await poll()).action.op, 'main');
  const simulate = on => page.evaluate(enabled => window.__yyGuideRemote2.update(null, !enabled, '', null, '',
    enabled ? { enabled, corner: 1, size: 1 } : null, {version:'3.3.1', simulateSingle: enabled, hotkeys:true}), on);
  await simulate(false);
  await click('#live');
  await click('#settings');
  assert.equal(await loc('#simulateSingle').getAttribute('aria-checked'), 'false');
  await click('#simulateSingle');
  assert.deepEqual((await poll()).action, {op:'setting',id:'simulateSingleOn'});
  await simulate(true);
  assert.equal(await loc('#simulateSingle').getAttribute('aria-checked'), 'true');
  assert.match(await loc('#simulationHint').innerText(), /模拟中/);
  await ev("window.dispatchEvent(new Event('blur'))");
  assert(await loc('#guides').isHidden());
  assert.deepEqual((await poll()).viewport, area);
  await click('#live');
  assert(await loc('#stopSimulation').isVisible() && await loc('#second').isHidden());
  assert.match(await loc('#mini').getAttribute('aria-label'), /模拟单屏/);
  await loc('#miniCorner').selectOption({index: 3});
  assert.deepEqual((await poll()).action, {op:'overlay', id:'corner3', key:'simulation'});
  await loc('#miniSize').selectOption({index: 2});
  assert.deepEqual((await poll()).action, {op:'overlay', id:'size2', key:'simulation'});
  await click('#miniToggle');
  assert.deepEqual((await poll()).action, {op:'overlay', id:'off', key:'simulation'});
  await shot('simulatedScreen');
  // A 360 px player leaves 37 px between native controls, enough for the 32 px bookmark.
  await page.setViewportSize({width:360,height:420});
  await poll();
  await shot('simulatedNarrow');
  assert(await loc('#miniTools').evaluate(el => el.scrollWidth <= el.clientWidth + 1));
  await click('#stopSimulation');
  assert.deepEqual((await poll()).action, {op:'setting',id:'simulateSingleOff'});
  await simulate(false);
  assert(await loc('#stopSimulation').isHidden() && await loc('#compact').isVisible());
  await click('#live');
  assert.equal((await poll()).viewport, null);
  console.log('PASS simulated single-screen toggles, isolated layout commands, exit and restore');
  console.log('PASS single-screen toolbar, real video bounds, switching, disabled, ads, other authors and reconnecting a display');
}

async function homeWindow(page) {
  await page.goto('https://bilipc.bilibili.com/index.html#/page/home/recommends');
  const { ev, loc, click, shot, poll } = await mock(page);
  await page.evaluate(() => {
    // Includes a playable preview with a valid creator. Home must never treat it as playback.
    const header = document.querySelector('.app_player--header');
    header.className = 'app_header';
    header.style.cssText = 'height:75px;display:flex;align-items:center;background:#171819';
    header.innerHTML = '<div class="app_header--dragbar" style="width:120px;height:45px;-webkit-app-region:drag"></div><div class="app_header--right" style="position:absolute;right:16px;display:flex;align-items:center">' +
      '<div class="header_search--input" style="height:36px;width:min(36vw,300px);background:#292a2c;border-radius:6px"></div>' +
      '<div class="app_header--right-btns" style="width:132px;text-align:center">—　 □　 ×</div></div>';
  });
  const state = { version: '3.3.1', keyMode: '自定义', keyNames: ['F8','Ctrl+J','Ctrl+L','Alt+Q','Alt+E'], installed: true, automatic: true, hotkeys: true,
    autoInstall: true, canUpdate: true, latest: null, update: '暂无新版' };
  const audio = { mode: 'open', pauseLevel: 40, pauseTips: true };
  const publish = async data => page.evaluate(({data, state, audio}) =>
    window.__yyGuideRemote2.update(data, false, '', {audio}, '', { enabled: true }, state), { data, state, audio });
  assert.equal(await ev(script), 'ready');
  await publish(sample);
  await page.evaluate(list => window.__yyGuideRemote2.update(null,false,'',null,'',null,null,list), JSON.parse(fromFile('roster.json')));
  let snapshot = await poll();
  assert.equal(snapshot.now, null);
  assert.equal(snapshot.viewport, null);
  assert.equal(snapshot.routes, null);
  assert.equal(await ev('!!window.__yyGuideRemote2.cuesInstalled'), false);
  assert.equal(await ev('window.__yyGuideRemote2.seek(window.fake.videoData.View.bvid,String(window.fake.cid),8)'), false);
  assert(await loc('#live').isVisible());
  for (const selector of ['#mini','#main','#second','#miniTools','#save']) assert(await loc(selector).isHidden());
  const btn = await loc('#live').boundingBox();
  const search = await page.locator('.header_search--input').boundingBox();
  assert(btn.x + btn.width <= search.x && Math.abs(btn.y + btn.height/2 - search.y - search.height/2) < 2);
  await click('#live');
  await poll();
  assert(await loc('.summary').first().isVisible());
  assert(await loc('#save').isHidden());
  await shot('home-menu');
  await page.locator('.app_header--dragbar').click();
  assert(await loc('section').isHidden());
  assert.equal(await page.locator('.app_header--dragbar').evaluate(n => n.style.getPropertyValue('-webkit-app-region')), 'drag');
  await click('#live');
  await click('#settings');
  assert(await loc('#preferences').isVisible());
  assert(await loc('#download').isVisible());
  assert(await loc('#quark').isVisible());
  assert.equal(await loc('#quark').innerText(), '夸克网盘下载');
  assert(await loc('#query').isHidden());
  await page.setViewportSize({width:1280,height:1040});
  await poll();
  await shot('home-settings');
  await click('#simulateSingle');
  assert.deepEqual((await poll()).action, {op:'setting',id:'simulateSingleOn'});
  state.simulateSingle = true;
  await publish(null);
  assert(await loc('#mini').isHidden() && await loc('#stopSimulation').isHidden());
  await click('#simulateSingle');
  assert.deepEqual((await poll()).action, {op:'setting',id:'simulateSingleOff'});
  state.simulateSingle = false;
  await publish(null);
  assert.equal(await loc('#keyMode').innerText(), '自定义');
  assert.deepEqual(await loc('#keySummary kbd').allTextContents(), ['F8','Ctrl+J','Ctrl+L']);
  await click('#editKeys');
  assert.deepEqual((await poll()).action, {op:'setting', id:'editKeys'});
  assert.equal(await loc('#pauseLevel').inputValue(), '40');
  assert(await loc('#updateNow').isHidden());
  await loc('#pauseLevel').selectOption('50');
  assert.deepEqual((await poll()).action, {op:'setting',id:'audio:pause-50'});
  audio.pauseLevel = 20;
  await publish(null);
  assert(await loc('#tipsRow').isHidden());
  audio.mode = 'off';
  await publish(null);
  assert(await loc('#pauseRow').isHidden());
  audio.mode = 'open';
  audio.pauseLevel = 40;
  state.latest = '3.2.1';
  state.update = '发现新版 v3.2.1 · 游戏退出后自动安装';
  await publish(null);
  assert(await loc('#updateNow').isVisible());
  assert.equal(await loc('#autoInstall').getAttribute('aria-checked'), 'true');
  await page.setViewportSize({width:360,height:420});
  await poll();
  assert(await loc('#preferences').evaluate(el => el.scrollWidth <= el.clientWidth + 1));
  await loc('#autoInstall').scrollIntoViewIfNeeded();
  await shot('settings-small');
  await page.setViewportSize({width:1280,height:672});
  await poll();
  state.installing = true;
  await publish(null);
  for (const id of ['#automatic','#autoInstall','#updateNow','#checkUpdate','#setup']) assert(await loc(id).isDisabled());
  state.installing = false;
  assert.equal(await loc('#privilege').innerText(), '普通权限');
  state.elevated = true;
  await publish(null);
  assert.equal(await loc('#privilege').innerText(), '管理员热键');
  state.elevatedHost = true;
  await publish(null);
  assert.equal(await loc('#privilege').innerText(), '高权限连接');
  assert(await loc('#grant').isDisabled());
  assert((await loc('#privilegeNote').innerText()).includes('托盘'));
  state.elevated = state.elevatedHost = false;
  await publish(null);
  assert(await loc('#grant').isEnabled());
  await loc('#grant').evaluate(button => button.click());
  assert.ok(!(await poll()).action, 'a synthetic click cannot request Windows authorization');
  console.log('PASS ordinary, hotkey-only admin and elevated connection states');
  await click('#manageSupport');
  await click('#sAdd');
  assert(await loc('#sCurrent').isHidden());
  await click('#back');
  for (const [selector, id] of [['#checkUpdate','check'],['#automatic','auto'],['#download','release'],['#quark','quark'],
      ['#pauseTips','audio:tips-off'],['#audioEnabled','audio:off'],['#autoInstall','autoInstall'],['#updateNow','updateNow'],
      ['#grant','admin'],['#useKeys','keys'],['#setup','uninstall']]) {
    await click(selector);
    assert.deepEqual((await poll()).action, {op:'setting',id});
  }
  state.latest = null;
  state.installed = false;
  state.automatic = false;
  await publish(null);
  assert.equal(await loc('#automatic').getAttribute('aria-checked'),'false');
  assert(await loc('#autoInstall').isDisabled());
  assert(await loc('#updateNow').isHidden());
  console.log('PASS pause cap, transition notices, automatic updates, download/install state and narrow settings');
  assert(await loc('#download').isVisible());
  assert(await loc('#quark').isVisible());
  state.update = '检查失败，可直接打开夸克网盘';
  await publish(null);
  assert.equal(await loc('#updateStatus').innerText(), state.update);
  await click('#quark');
  assert.deepEqual((await poll()).action, {op:'setting',id:'quark'});
  await click('#setup');
  assert.equal((await poll()).action.id,'install');
  await page.keyboard.press('Escape');
  assert(await loc('#query').isVisible());
  await click('.summary');
  const command = (await poll()).action;
  assert.equal(command.op,'resume');
  assert(sample.list.some(b => b.pages.some(p => b.bv + '_' + p.cid === command.id)));
  await ev('window.__yyGuideRemote2.show()');
  await page.setViewportSize({width:490,height:420});
  await poll();
  await shot('home-narrow');
  await ev('document.querySelector(".app_header").replaceWith(document.querySelector(".app_header").cloneNode(true))');
  await poll();
  assert.equal(await loc('#live').count(),1);
  assert.equal(await ev(script),'ready');
  assert.equal(await page.locator('#yy-guide-tools').count(),1);
  await ev('window.__yyGuideRemote2.remove()');
  assert.equal(await page.locator('#yy-guide-tools').count(),0);
  await page.goto('https://bilipc.bilibili.com/other.html');
  assert.equal(await ev(script), 'wrong');
  console.log('PASS home-only header, settings, update indicator, no preview capture, resume, remount and removal');
}

async function supportui(page) {
  const { ev, loc, click, shot, poll } = await mock(page);
  const roster = JSON.parse(fromFile('roster.json'));
  const state = { version:'3.1.0', installed:true, automatic:true, hotkeys:true,
    update:'从 GitHub 检查最新正式版', permissions: {
      running:[{id:'genshin',elevated:true}], pending:['原神'],
      stats:[{id:'genshin',observed:3,elevated:2}],
    } };
  const publish = () => page.evaluate(({state, roster}) =>
    window.__yyGuideRemote2.update(null, false, '', null, '', null, state, roster), {state,roster});
  await ev('fake.videoData.View.owner={mid:1773346,name:"莴苣某人"}');
  assert.equal(await ev(script),'ready');
  await publish();
  const part = await poll();
  assert.equal(part.now.owner,'1773346');
  assert(part.routes?.length);
  assert(await ev('window.__yyGuideRemote2.seek(window.fake.videoData.View.bvid,String(window.fake.cid),8)'));
  await click('#live');
  await loc('#accessNotice').evaluate(button => button.click());
  assert.ok(!(await poll()).action);
  await click('#accessNotice');
  assert.equal((await poll()).action.id,'admin');
  await click('#settings');
  await click('#manageSupport');
  await click('#sAdd');
  await shot('creators');
  await click('#sAdd');
  await click('[data-key="1773346"] [role=switch]');
  assert.deepEqual((await poll()).action,{op:'support',id:'creator',key:'1773346',on:false});
  roster.creators.find(c => c.uid === '1773346').enabled = false;
  await publish();
  assert.equal((await poll()).now,null);
  assert(!await ev('window.__yyGuideRemote2.seek(window.fake.videoData.View.bvid,String(window.fake.cid),8)'));
  await ev('fake.videoData.View.owner={mid:9876543,name:"示例作者"}');
  await click('#sAdd');
  await click('#sCurrent');
  assert.deepEqual((await poll()).action,{op:'support',id:'addCreator',key:'9876543',label:'示例作者'});
  roster.creators.push({uid:'9876543',name:'示例作者',enabled:true,custom:true});
  await publish();
  assert.equal((await poll()).now.owner,'9876543');
  await click('#sAdd');
  await loc('#sKey').fill('https://space.bilibili.com/654321?tab=video');
  await click('#sSubmit');
  assert.equal((await poll()).action.key,'654321');
  await click('#sGames');
  assert.equal(await loc('.sRow').count(),28);
  await shot('games');
  await loc('#preferences').evaluate(el => el.scrollTop = el.scrollHeight);
  for (const q of ['#sQuery', '#sPermissions']) {
    assert(await loc(q).evaluate(b => {
      const r = b.getBoundingClientRect();
      return b.getRootNode().elementFromPoint(r.left + 5, r.top + r.height / 2) === b;
    }), 'sticky management control ' + q);
  }
  await loc('#sQuery').fill('鸣潮');
  await click('#sList [role=switch]');
  assert.deepEqual((await poll()).action,{op:'support',id:'game',key:'wuwa',on:true});
  await click('#sAdd');
  await loc('#sKey').fill('ExampleGame.exe');
  await loc('#sLabel').fill('示例游戏');
  await click('#sSubmit');
  assert.deepEqual((await poll()).action,{op:'support',id:'addGame',key:'ExampleGame.exe',label:'示例游戏'});
  await click('#sPermissions');
  assert.equal(await loc('.sRow').count(),7);
  await shot('permissions');
  await loc('[data-key="genshin"] select').selectOption('required');
  assert.deepEqual((await poll()).action,{op:'support',id:'reminder',key:'genshin',label:'required'});
  await page.setViewportSize({width:370,height:380});
  await poll();
  await shot('permission-small');
  await page.keyboard.press('Escape');
  assert(await loc('#prefMain').isVisible());
  await page.keyboard.press('Escape');
  assert(await loc('#query').isVisible());
  console.log('PASS Woju seek, dynamic authors, current UP, space URL, all game settings, permissions and narrow navigation');
}

async function miniReasons(page) {
  const { ev, loc, click, shot, poll } = await mock(page);
  const roster = JSON.parse(fromFile('roster.json'));
  await page.evaluate(() => {
    document.querySelector('.app_player--header-right').insertAdjacentHTML('beforeend',
      '<span class="app_player--header-icon" style="display:inline-flex" title="小窗模式（S）"><svg class="icon-mini" width="32" height="32"></svg></span>');
    window.opened = 0;
    document.querySelector('.app_player--header-icon').onclick = () => window.opened++;
    window.fake.videoData.View.owner = {mid: 7654321, name: '示例作者'};
  });
  assert.equal(await ev(script), 'ready');
  const update = second => page.evaluate(({second,roster}) =>
    window.__yyGuideRemote2.update(null,second,'',null,'',{enabled:true,corner:1,size:1},
      {version:'3.3.2',installed:true,canRepair:true,simulateSingle:!second},roster), {second,roster});
  await update(false);
  const disabled = await poll();
  assert(disabled.blockedCreator && !disabled.now && !disabled.viewport);
  const native = page.locator('.app_player--header-icon');
  assert(await native.isHidden());
  await click('#mini');
  assert.match(await loc('#miniInfo span').textContent(),/小窗未显示.*示例作者/);
  await shot('mini-reason');
  await page.setViewportSize({width: 420, height: 394});
  await poll();
  await shot('mini-reason-small');
  await page.setViewportSize({width:1280,height:672});
  await poll();
  const drag = () => ev("document.querySelector('.app_player--header').style.getPropertyValue('-webkit-app-region')");
  assert.equal(await drag(), 'no-drag');
  await page.mouse.click(288,18);
  assert(await loc('section').isHidden());
  assert.equal(await drag(), '');
  await click('#live');
  await click('#miniCreator');
  assert.equal(await loc('#sKey').inputValue(),'7654321');
  assert.equal(await loc('#sLabel').inputValue(),'示例作者');
  assert.equal((await poll()).action,undefined);
  await click('#sSubmit');
  assert.deepEqual((await poll()).action,{op:'support',id:'addCreator',key:'7654321',label:'示例作者'});
  roster.creators.push({uid:'7654321',name:'示例作者',enabled:false,custom:true});
  await update(false);
  await click('#close'); await click('#live'); await click('#miniCreator');
  assert.equal(await loc('#sQuery').inputValue(), '7654321');
  assert(await loc('[data-key="7654321"] [role=switch]').isVisible());
  roster.creators.at(-1).enabled = true;
  await update(false);
  assert(!(await poll()).blockedCreator);
  await click('#close'); await click('#live');
  await click('#nativeMini');
  assert.equal(await ev('window.opened'),1);
  assert(await loc('section').isHidden());
  await update(true);
  assert(await native.isVisible());
  await update(false);
  await click('#live');
  await click('#settings');
  await click('#repair');
  assert.equal((await poll()).action.id,'repair');
  await click('#resident');
  assert.equal((await poll()).action.id,'resident');
  await ev('window.__yyGuideRemote2.remove()');
  assert.equal(await drag(),'');
  assert.equal(await native.evaluate(n=>n.style.display),'inline-flex');
  console.log('PASS mini blocker, author setup, native mini handoff, titlebar dismiss, repair, resident and cleanup');
}

async function independentMini(page) {
  const { ev, loc, click, poll } = await mock(page);
  await ev('document.title="演示攻略";window.v=document.querySelector("video");v.style.cssText="width:900px;height:510px;object-fit:contain";Object.defineProperties(v,{videoWidth:{value:1920},videoHeight:{value:1080}})');
  const roster = JSON.parse(fromFile('roster.json'));
  const settings = {enabled:true,size:1,corner:1};
  const prefs = {version:'3.3.4',separateMini:true,simulateSingle:true,permissions:{running:[{id:'genshin'}]}};
  const sync = async (second=false) => {
    await page.evaluate(({settings,prefs,roster,second}) =>
      window.__yyGuideRemote2.update(null,second,'',null,'',settings,prefs,roster), {settings,prefs,roster,second});
    return poll();
  };
  const capture = async name => {
    await page.mouse.move(2,2);
    await page.waitForTimeout(170);
    const b = await loc('#miniMenu').boundingBox(), size = page.viewportSize();
    assert(b.width < 300 && b.x>=0 && b.y>=0 && b.x+b.width<=size.width && b.y+b.height<=size.height);
    await loc('#miniMenu').screenshot({path:path.join(output,name+'.png')});
  };
  await page.evaluate(() => {
    const btn = document.createElement('span');
    btn.title = '小窗模式（S）';
    btn.className = 'app_player--header-icon';
    btn.innerHTML = '<svg class="icon-mini" width="32" height="32"></svg>';
    window.countMini = 0;
    btn.onclick = () => window.countMini++;
    document.querySelector('.app_player--header-right').append(btn);
    window.fake.videoData.View.owner = {mid:7654321,name:'示例作者'};
  });
  assert.equal(await ev(script),'ready');
  assert((await sync()).blockedCreator);
  assert.equal(await loc('#mini').getAttribute('data-status'),'wait');
  await click('#mini');
  assert(await loc('#guides').isHidden() && await loc('#miniMenu').isVisible());
  assert(await loc('#popNative').isVisible());
  assert.match(await loc('#popWhy').textContent(),/示例作者/);
  assert.equal((await poll()).action,undefined);
  await capture('mini-independent');
  await click('#popEnable');
  assert.deepEqual((await poll()).action,{op:'support',id:'addCreator',key:'7654321',label:'示例作者'});
  roster.creators.push({uid:'7654321',name:'示例作者',enabled:true,custom:true});
  const ready = await sync();
  assert(ready.showing && !ready.viewport && !ready.blockedCreator);
  assert(await loc('#popEnable').isHidden());
  assert.equal(await loc('#mini').getAttribute('data-status'),'ready');
  await capture('mini-ready');
  await ev('window.v.style.display="none"');
  await poll();
  assert.equal(await loc('#mini').getAttribute('data-status'),'wait');
  assert.match(await loc('#popWhy').textContent(),/完整画面/);
  await ev('window.v.style.display="block"');
  prefs.permissions.running=[];
  await sync();
  assert.match(await loc('#popWhy').textContent(),/未检测到/);
  prefs.permissions.running=[{id:'genshin'}];
  await sync();
  assert.match(await loc('#popWhy').textContent(),/悬停可打开 B 站/);
  await click('#popCorner [aria-label="左下角"]');
  assert.deepEqual((await poll()).action,{op:'overlay',id:'corner3',key:'simulation'});
  await click('#popSize button:last-child');
  assert.equal((await poll()).action.id,'size2');
  settings.size=2;settings.corner=3;
  await sync();
  assert.equal(await loc('#popSize [aria-pressed=true]').textContent(),'大');
  assert.equal(await loc('#popCorner [aria-pressed=true]').getAttribute('aria-label'),'左下角');
  await click('#popToggle');
  assert.equal((await poll()).action.id,'off');
  settings.enabled=false;
  await sync();
  assert.equal(await loc('#mini').getAttribute('data-status'),'off');
  assert.equal(await loc('#popToggle').getAttribute('aria-checked'),'false');
  await click('#popToggle');
  assert.equal((await poll()).action.id,'on');
  settings.enabled=true;
  await sync();
  await page.keyboard.press('Escape');
  assert(await loc('#miniMenu').isHidden());
  assert((await poll()).viewport);
  await click('#mini');
  await page.mouse.click(289,16);
  assert(await loc('#miniMenu').isHidden());
  await click('#mini');
  await click('#live');
  assert(await loc('#miniMenu').isHidden() && await loc('#guides').isVisible());
  assert(await loc('#miniTools').isHidden() && await loc('#miniInfo').isHidden());
  await click('#mini');
  assert(await loc('#guides').isHidden() && await loc('#miniMenu').isVisible());
  await click('#popManage');
  assert(await loc('#roster').isVisible() && await loc('#miniMenu').isHidden());
  await click('#close');
  await click('#mini');
  await click('#popNative');
  assert.equal(await ev('window.countMini'),1);
  assert(await loc('#miniMenu').isHidden());
  await poll();
  await click('#live');
  await click('#settings');
  await click('#separateMini');
  assert.equal((await poll()).action.id,'miniLegacy');
  prefs.separateMini=false;
  await sync();
  await click('#close');await click('#mini');
  assert(await loc('#guides').isVisible() && await loc('#miniTools').isVisible());
  await click('#settings');await click('#separateMini');
  assert.equal((await poll()).action.id,'miniSeparate');
  prefs.separateMini=true;
  await sync();
  await click('#close');
  await page.setViewportSize({width:360,height:350});
  await ev('window.v.style.width="315px";window.v.style.height="176px";document.documentElement.classList.remove("bili_dark")');
  await poll();
  assert(await loc('#mini').isHidden());
  await click('#live');await click('#tinyMini');
  assert(await loc('#guides').isHidden());
  await capture('mini-tight');
  await click('#popStop');
  assert.equal((await poll()).action.id,'simulateSingleOff');
  prefs.simulateSingle=false;
  await sync(true);
  assert(await loc('#miniMenu').isHidden() && await loc('#mini').isHidden());
  assert(await page.locator('.app_player--header-icon').isVisible());
  console.log('PASS independent mini menu, toggle, positioning, enabled author, native mode, close, compact fallback and live rollback');
}

async function main() {
  const browserNames = process.env.TEST_BROWSER ? [process.env.TEST_BROWSER] : ['chrome', 'msedge'];
  let browser;
  for (const channel of browserNames) {
    try {
      browser = await chromium.launch({
        channel,
        headless: true,
        args: ['--disable-background-networking', '--disable-default-apps', '--disable-sync'],
      });
      break;
    } catch (e) {
      if (channel === browserNames.at(-1)) throw e;
    }
  }
  try {
    await run(browser, independentMini);
    await run(browser, miniReasons);
    await run(browser, supportui);
    await run(browser, homeWindow);
    await run(browser, singleScreen);
    await run(browser, recentui);
    await run(browser, cues);
    await run(browser, archiveui);
    await run(browser, cuemedia);
  } finally {
    await browser.close();
  }
}
main().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
