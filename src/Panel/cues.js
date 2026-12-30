// Use only the active guide's Chinese timed captions. No changes to Bilibili's subtitle switch.
function installCues(root, api) {
  if (api.cuesInstalled) return;
  const q = (s) => root.querySelector(s),
    box = q('#now');
  if (!box) return;

  const bar = document.createElement('div'),
    toast = document.createElement('div');
  bar.id = 'cueBar';
  bar.setAttribute('role', 'group');
  bar.setAttribute('aria-label', '指令自动暂停');
  bar.innerHTML =
    '<span class="cueLabel">自动暂停</span>' +
    '<button id="cueFight" type="button"><i class="cueCheck"></i>清怪</button>' +
    '<button id="cueTalk" type="button"><i class="cueCheck"></i>对话/剧情</button>' +
    '<span id="cueInfo"></span><button id="cueRetry" type="button" hidden>重试</button>';
  toast.id = 'cuePause';
  toast.hidden = true;
  toast.setAttribute('role', 'status');
  toast.innerHTML = '<b></b><span>End 继续</span>';
  root.append(toast);
  box.append(bar);
  const names = ['清怪', '对话', '剧情'],
    buttons = [q('#cueFight'), q('#cueTalk')],
    info = q('#cueInfo'),
    retry = q('#cueRetry');
  const pref = 'yyGuide.cues.v1';
  let mask = 3;
  try {
    const x = localStorage.getItem(pref);
    if (/^[0-3]$/.test(x)) mask = Number(x);
  } catch {}
  // Dialogue and story share the saved preference, but deduplicate separately.
  const enabled = (k) => (mask & (k === 0 ? 1 : 2)) !== 0;
  const clock = (t) =>
    [
      ...(t >= 3600 ? [Math.floor(t / 3600)] : []),
      String(Math.floor(t / 60) % 60).padStart(2, '0'),
      String(Math.floor(t % 60)).padStart(2, '0'),
    ].join(':');
  const player = () =>
    document.querySelector('.bpx-player-video-wrap video') || document.querySelector('video');
  const store = () =>
    document.querySelector('#app')?.__vue_app__?.config?.globalProperties?.$pinia?._s?.get('usePlayerStore');
  let current = null,
    media = null,
    key = '',
    cues = [],
    state = '',
    error = '',
    fired = null,
    disposed = false;
  let request = null,
    loading = 0,
    timer = 0,
    toastTimer = 0,
    heartbeat = 0,
    prev = 0,
    index = 0,
    source = '';
  const cache = new Map(),
    recent = new Map();
  function status() {
    if (disposed) return;
    const pos = media?.currentTime || 0;
    const next = cues.find((c, i) => i >= index && c.at > pos && enabled(c.kind) && !wasUsed(c));
    const title = !mask
      ? '已关闭'
      : fired
        ? '已停在' + names[fired.kind] + '指令'
        : liveSeen && state !== 'ready'
          ? '跟随屏幕字幕'
          : state === 'loading'
            ? '读取字幕中…'
            : state === 'missing'
              ? error
              : next
                ? '下次 ' + clock(next.at) + ' · ' + names[next.kind]
                : cues.some((c) => enabled(c.kind))
                  ? '本集已无后续指令'
                  : '未匹配到指令';
    if (title !== info.textContent) info.textContent = title;
    info.title =
      (source ? source + ' · ' : '') +
      (next && !fired ? '下一处自动暂停 ' + clock(next.at) + ' · ' + names[next.kind] + '指令' : title);
    retry.hidden = !(mask && state === 'missing');
    buttons.forEach((b, i) => {
      const checked = String(enabled(i));
      if (b.getAttribute('aria-pressed') === checked) return;
      b.setAttribute('aria-pressed', checked);
      b.title = (enabled(i) ? '关闭' : '开启') + (i ? '对话及剧情' : '清怪及击败敌人') + '指令自动暂停';
      b.setAttribute('aria-label', b.title);
    });
  }
  function hide() {
    clearTimeout(toastTimer);
    toast.hidden = true;
    root.host.classList.remove('cuePaused');
  }
  function show(c) {
    hide();
    toast.querySelector('b').textContent = names[c.kind] + ' · 已自动暂停';
    root.host.classList.add('cuePaused');
    toast.hidden = false;
    toastTimer = setTimeout(hide, 5300);
  }

  function nativeTrack(v, len) {
    for (const tr of Array.from(v.textTracks || [])) {
      if (!/zh|cmn/i.test(tr.language) || !tr.cues?.length) continue;
      const hits = timeline(
        Array.from(tr.cues, (c) => ({ from: c.startTime, to: c.endTime, content: c.text })),
        len,
      );
      if (hits) return hits;
    }
    return null;
  }
  function matchesMedia() {
    const g = store(),
      a = g?.videoData?.View;
    return (
      !disposed &&
      media &&
      media === player() &&
      media.readyState >= 1 &&
      !g?.adLoading &&
      !g?.dataLoading &&
      api.supports(a?.owner?.mid) && String(a.owner.mid) === current?.owner &&
      a.bvid === current?.bv &&
      String(g.cid || window.getPlayerResumeInfo?.()?.query?.cid) === current.cid &&
      Math.abs(media.duration - current.len) < 4
    );
  }
  async function load(n, job, attempt) {
    const ac = new AbortController();
    request = ac;
    const giveUp = setTimeout(() => ac.abort(), 10500);
    let reason = '字幕读取失败',
      again = true;
    try {
      const aid = store()?.videoData?.View?.aid;
      if (!/^BV[a-zA-Z0-9]{10}$/.test(n.bv) || !/^\d{1,18}$/.test(n.cid) || !/^\d{1,18}$/.test(String(aid)))
        throw Error();
      const url =
        'https://api.bilibili.com/x/player/' +
        (attempt === 1
          ? 'v2?bvid=' + n.bv + '&cid=' + n.cid + '&aid=' + aid
          : 'wbi/v2?aid=' + aid + '&cid=' + n.cid);
      const res = await fetch(url, {
        credentials: 'include',
        cache: 'no-store',
        signal: ac.signal,
        redirect: 'error',
      });
      if (!res.ok) {
        if ([403, 412, 429].includes(res.status)) again = false;
        throw Error();
      }
      const d = await res.json(),
        data = d?.data;
      if (job !== loading || disposed) return;
      if (d.code !== 0) {
        if (d.code !== -404 && d.code !== -400) again = false;
        throw Error();
      }
      if (data?.bvid !== n.bv || String(data?.cid) !== n.cid || String(data?.aid) !== String(aid))
        throw Error();
      const tracks = (Array.isArray(data.subtitle?.subtitles) ? data.subtitle.subtitles : [])
        .filter((t) => t?.subtitle_url && /^(?:ai-)?(?:zh|cmn)(?:-|$)/i.test(t.lan))
        .sort((x, y) => Number(x.lan.startsWith('ai-')) - Number(y.lan.startsWith('ai-')));
      if (!tracks.length) {
        reason = '暂无中文字幕';
        throw Error();
      }
      for (const tr of tracks.slice(0, 3)) {
        if (job !== loading || disposed) return;
        if (ac.signal.aborted) break;
        try {
          const u = new URL(tr.subtitle_url, location.href);
          if (
            u.protocol !== 'https:' ||
            u.port ||
            u.username ||
            u.password ||
            !/(^|\.)(?:hdslb\.com|bilivideo\.com|bilibili\.com)$/i.test(u.hostname)
          )
            continue;
          // The current AI CDN names its files with aid + cid followed by a hexadecimal suffix.
          const file = u.pathname.match(/\/ai_subtitle\/prod\/(\d{20,}[a-f\d]{14,})$/i);
          if (file && !file[1].startsWith(String(aid) + n.cid)) {
            reason = '字幕不匹配';
            continue;
          }
          const reply = await fetch(u.href, { credentials: 'omit', signal: ac.signal, redirect: 'error' });
          if (!reply.ok || Number(reply.headers.get('content-length')) > 8000000) continue;
          const trData = await reply.json();
          if (job !== loading || disposed) return;
          const hits = timeline(trData.body, n.len);
          if (hits) {
            ready(hits, tr.lan.startsWith('ai-') ? 'AI 中文字幕' : '中文字幕');
            return;
          }
          reason = '字幕不匹配';
        } catch {}
      }
    } catch {
    } finally {
      clearTimeout(giveUp);
      if (request === ac) request = null;
    }
    if (job !== loading || disposed) return;
    if (again && attempt < 2) {
      timer = setTimeout(() => {
        if (job === loading && !disposed) load(n, job, attempt + 1);
      }, [1650, 5200][attempt]);
    } else {
      state = 'missing';
      error = reason;
      status();
    }
  }
  function invalidate() {
    ++loading;
    clearTimeout(timer);
    request?.abort();
    request = null;
  }
  function ready(hits, name) {
    invalidate();
    liveRow = livePrev = null;
    cues = hits;
    source = name;
    state = 'ready';
    cache.set(key, { hits, name });
    if (cache.size > 12) cache.delete(cache.keys().next().value);
    resetPosition();
    status();
  }
  function start(force = false) {
    invalidate();
    liveRow = livePrev = null;
    liveAt = -100;
    liveKind = -1;
    liveSeen = false;
    cues = [];
    index = 0;
    state = '';
    source = '';
    error = '';
    if (!mask || !current || !media) {
      status();
      return;
    }
    const saved = cache.get(key);
    if (saved && !force) {
      ready(saved.hits, saved.name);
      return;
    }
    const native = nativeTrack(media, current.len);
    if (native) {
      ready(native, '播放器字幕');
      return;
    }
    const job = loading,
      n = current;
    state = 'loading';
    status();
    timer = setTimeout(
      () => {
        if (!disposed && job === loading) load(n, job, 0);
      },
      force ? 0 : 250,
    );
  }

  let deadline = 0;
  const usedId = (c) => key + '@' + c.kind + '@' + Math.round(c.at * 10);
  const wasUsed = (c) => recent.has(usedId(c)) || (liveKind === c.kind && Math.abs(liveAt - c.at) < 2);
  function stopAt(c) {
    if (!enabled(c.kind) || wasUsed(c) || !matchesMedia() || media.ended || media.seeking || media.paused)
      return false;
    try {
      media.pause();
    } catch {
      return false;
    }
    if (!media.paused) return false;
    recent.set(usedId(c), true);
    if (recent.size > 120) recent.delete(recent.keys().next().value);
    fired = c;
    show(c);
    return true;
  }
  // If the caption download is unavailable, follow only the rendered primary subtitles.
  // Never inspect danmaku, comments, secondary translations or the game's audio.
  let liveRow = null,
    livePrev = null,
    liveAt = -100,
    liveKind = -1,
    liveSeen = false,
    lastPos = 0;
  function visibleCaption() {
    const v = media,
      pos = v.currentTime;
    if (!mask || v.seeking || v.ended || v.paused || v.readyState < 2 || !matchesMedia()) {
      liveRow = livePrev = null;
      lastPos = pos;
      return;
    }
    if (pos < lastPos - 0.05 || pos - lastPos > Math.max(1.35, v.playbackRate * 1.25))
      liveRow = livePrev = null;
    lastPos = pos;
    const group = document.querySelector(
      '.bpx-player-subtitle-wrap .bili-subtitle-x-subtitle-panel-major-group',
    );
    const line = group?.getClientRects().length ? clean((group.innerText || '').slice(0, 240)) : '';
    if (line === liveRow?.text) return;
    if (liveRow) {
      const old = liveRow;
      liveRow = null;
      if (pos - old.from >= 0.16 && pos - old.from <= 20) {
        livePrev = parseRow({ from: old.from, to: pos, content: old.text }, livePrev);
        const k = livePrev.kind;
        if (k >= 0 && (liveKind !== k || pos - liveAt > 7.5) && stopAt({ kind: k, at: pos })) {
          liveKind = k;
          liveAt = pos;
          status();
          return;
        }
      } else livePrev = null;
    }
    if (line) {
      liveRow = { text: line, from: pos };
      if (!liveSeen) {
        liveSeen = true;
        status();
      }
    }
  }
  function resetPosition() {
    clearTimeout(deadline);
    deadline = 0;
    prev = media?.currentTime || 0;
    index = 0;
    while (index < cues.length && cues[index].at <= prev) index++;
    for (const c of cues) if (c.at - prev >= 15) recent.delete(usedId(c));
    if (fired && Math.abs(fired.at - prev) > 1) {
      fired = null;
      hide();
    }
    status();
  }
  function check() {
    clearTimeout(deadline);
    deadline = 0;
    const v = media;
    if (disposed || !mask || !v || !current) return;
    const pos = v.currentTime;
    if (!v.paused && fired) {
      fired = null;
      hide();
      status();
    }
    if (state !== 'ready') return;
    if (v.seeking || pos < prev - 0.05 || pos - prev > Math.max(1.25, v.playbackRate * 1.2)) {
      resetPosition();
      return;
    }
    if (v.paused || v.ended || v.readyState < 2 || Date.now() - heartbeat > 2400) return;
    let changed = false;
    while (index < cues.length && cues[index].at <= pos) {
      const c = cues[index++];
      changed = true;
      if (c.at > prev && pos - c.at <= 1.05 && stopAt(c)) break;
    }
    prev = pos;
    if (changed) status();
    if (!v.paused && index < cues.length && v.playbackRate > 0) {
      const ms = ((cues[index].at - pos) * 1000) / v.playbackRate;
      if (ms > 0 && ms < 800) deadline = setTimeout(check, Math.max(24, ms + 4));
    }
  }
  function seek() {
    liveRow = livePrev = null;
    if (media && liveAt - media.currentTime >= 15) {
      liveAt = -100;
      liveKind = -1;
    }
    fired = null;
    hide();
    resetPosition();
  }
  function playStart() {
    // A manual pause can straddle the caption endpoint. Never catch up a cue on resume.
    fired = null;
    hide();
    resetPosition();
    check();
  }
  function paused() {
    clearTimeout(deadline);
    liveRow = livePrev = null;
    if (media && !media.seeking) {
      const pos = media.currentTime;
      for (const c of cues)
        if (c.at >= pos - 0.25 && c.at - pos < 0.55 && enabled(c.kind)) recent.set(usedId(c), true);
      resetPosition();
    }
  }
  function bind(v, action) {
    if (!v) return;
    v[action]('play', playStart);
    v[action]('pause', paused);
    for (const e of ['timeupdate', 'playing', 'ratechange']) v[action](e, check);
    for (const e of ['seeking', 'seeked', 'emptied']) v[action](e, seek);
  }
  function sync(n) {
    if (disposed) return;
    heartbeat = Date.now();
    const v = n ? player() : null,
      token = n && v ? n.bv + '_' + n.cid + '_' + Math.round(n.len) : '';
    if (token !== key || v !== media) {
      bind(media, 'removeEventListener');
      clearTimeout(deadline);
      hide();
      fired = null;
      media = v;
      key = token;
      current = n;
      bind(media, 'addEventListener');
      start();
    }
    if (!n || !v) return;
    if (mask && state !== 'ready') visibleCaption();
    if (state === 'missing') {
      const native = nativeTrack(v, n.len);
      if (native) ready(native, '播放器字幕');
    }
    check();
  }
  buttons.forEach(
    (b, i) =>
      (b.onclick = () => {
        const before = mask;
        mask ^= 1 << i;
        try {
          localStorage.setItem(pref, String(mask));
        } catch {}
        if (!mask || !before) {
          fired = null;
          hide();
          start();
        } else {
          resetPosition();
          status();
        }
      }),
  );
  retry.onclick = () => {
    if (!retry.hidden) start(true);
  };
  const poll = api.poll,
    remove = api.remove;
  api.poll = function (probe) {
    const s = poll.call(this, probe);
    try {
      sync(s.now);
    } catch {}
    return s;
  };
  api.remove = function () {
    disposed = true;
    invalidate();
    bind(media, 'removeEventListener');
    clearTimeout(deadline);
    hide();
    cache.clear();
    recent.clear();
    bar.remove();
    toast.remove();
    return remove.call(this);
  };
  api.clearCues = () => sync(null);
  api.cuesInstalled = true;
  status();
}
