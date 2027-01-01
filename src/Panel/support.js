// Both bookmark windows are views of one desktop-owned list. Use textContent for all labels.
function installSupport(el, queue, notify, position, home) {
  const box = el('#roster');
  box.innerHTML =
    '<nav aria-label="管理名单"><button id="sAuthors">UP 主</button><button id="sGames">游戏</button><button id="sPermissions">权限提醒</button></nav>' +
    '<p id="sHint"></p>' +
    '<div id="sBar"><input id="sQuery" maxlength="64" autocomplete="off" placeholder="搜索" aria-label="搜索名单">' +
    '<button class="prefAction" id="sOnly">只看启用</button><button class="prefAction" id="sAdd">＋ 添加</button></div>' +
    '<div id="sForm" class="prefBlock" hidden><input id="sKey" maxlength="128" autocomplete="off"><input id="sLabel" maxlength="24" autocomplete="off">' +
    '<div class="line"><button class="prefAction" id="sCurrent">添加当前视频的 UP 主</button><button id="sSubmit" class="prefAction">确认添加</button></div></div>' +
    '<div id="sTotals"><strong></strong><div><button id="sAll">全选预设</button><button id="sNone">全关预设</button><button id="sDefault">默认 7 款</button></div></div>' +
    '<div id="sList"></div>';
  const main = el('#prefMain'), query = el('#sQuery'), form = el('#sForm'), key = el('#sKey'), label = el('#sLabel');
  const tabs = ['sAuthors', 'sGames', 'sPermissions'].map(id => el('#' + id));
  let tab = 0, data = null, permissions = null, only = false;
  const visible = () => !box.hidden;
  const send = (id, fields = {}) => queue('support', id, fields);
  const add = (target, tag, text, cls = '') => {
    const node = document.createElement(tag);
    node.textContent = text;
    if (cls) node.className = cls;
    target.append(node);
    return node;
  };
  function edit(show) {
    form.hidden = !show;
    el('#sAdd').textContent = show ? '取消' : '＋ 添加';
    key.value = label.value = '';
    key.placeholder = tab === 0 ? '输入 UID 或粘贴 B 站个人空间链接' : '进程文件名，如 MyGame.exe';
    label.placeholder = tab === 0 ? '备注名（选填）' : '游戏名称';
    for (const field of [key, label]) field.setAttribute('aria-label', field.placeholder);
    el('#sCurrent').hidden = home || tab !== 0;
    if (show) {
      el('#preferences').scrollTop = 0;
      key.focus();
    }
  }
  function submit(uid, name) {
    let value = uid.trim();
    if (tab === 0) {
      const match = /^(?:(?:https?:\/\/)?space\.bilibili\.com\/|(?:https?:\/\/)?m\.bilibili\.com\/space\/|uid\s*[:：]?\s*)?([1-9]\d{0,17})(?:[/?#].*)?$/i.exec(value);
      if (!match) return notify('请输入 UID 或个人空间链接');
      value = match[1];
      if (data.creators.some(c => c.uid === value && c.enabled)) return notify('该 UP 主已启用');
    } else if (!name.trim() || !value || /[\\/:*?"<>|]/.test(value)) {
      return notify('请填游戏名称和进程名，不含路径');
    }
    send(tab === 0 ? 'addCreator' : 'addGame', { key: value, label: name.trim().slice(0, 24) });
  }
  el('#sSubmit').onclick = () => submit(key.value, label.value);
  for (const field of [key, label]) field.onkeydown = e => {
    if (e.key === 'Enter' && !e.isComposing) submit(key.value, label.value);
  };
  function currentCreator() {
    if (home) return null;
    const store = document.querySelector('#app')?.__vue_app__?.config?.globalProperties?.$pinia?._s?.get('usePlayerStore');
    const view = store?.videoData?.View;
    const query = window.getPlayerResumeInfo?.()?.query;
    const cid = store?.cid || query?.cid;
    if (!view?.owner?.mid || !view.bvid || store.adLoading || store.dataLoading ||
        (query?.bvid && query.bvid !== view.bvid) || !cid ||
        !view.pages?.some(p => String(p.cid) === String(cid))) return null;
    return { uid: String(view.owner.mid), name: String(view.owner.name || '').slice(0, 24) };
  }
  el('#sCurrent').onclick = () => {
    const owner = currentCreator();
    if (!owner) return notify('请先打开视频，等加载完成后再试');
    submit(owner.uid, owner.name);
  };
  function render() {
    if (!visible() || !data) return;
    const games = tab !== 0, admin = tab === 2;
    const stats = permissions?.stats || [], running = permissions?.running || [];
    const items = games ? data.games : data.creators;
    const term = query.value.trim().toLowerCase();
    const high = new Set(stats.filter(s => s.elevated > 0).map(r => r.id));
    const needed = data.games.filter(g => g.reminder === 'required' && g.enabled).length;
    const enabled = items.filter(x => x.enabled).length;
    const isRunning = x => running.some(r => r.id === x.id);
    const list = items.filter(x => (!only || x.enabled) &&
      [x.name, x.uid, x.process, x.keywords].join(' ').toLowerCase().includes(term));
    if (admin) list.sort((a,b) => {
      const rank = g => (g.enabled ? 8 : 0) + (isRunning(g) ? 4 : 0) + (g.reminder === 'required' ? 2 : 0) + Number(high.has(g.id));
      return rank(b) - rank(a);
    });
    el('#sHint').textContent = [
      '只记录已启用作者的视频。停用或移除后，已有进度和归档仍保留。',
      '控制游戏热键、小窗和降音。游戏开关不影响攻略记录。',
      '自动模式仅在检测到游戏以管理员权限运行时提醒。若普通热键确实无效，可标记「需授权」。',
    ][tab];
    if (admin && permissions?.failed) el('#sHint').textContent += ' 统计暂时无法保存。';
    el('#sTotals strong').textContent = admin ?
      '曾高权限运行 ' + data.games.filter(g => high.has(g.id)).length + ' 款 · 标记需授权 ' + needed + ' 款' :
      '已启用 ' + enabled + ' / ' + items.length;
    el('#sTotals div').hidden = tab !== 1;
    const body = el('#sList');
    body.replaceChildren();
    if (!list.length) add(body, 'p', only ? '未找到匹配项，可取消「只看启用」' : '无匹配结果，可更换关键词或添加');
    for (const g of list) {
      const id = games ? g.id : g.uid;
      const row = add(body, 'div', '', 'sRow');
      row.dataset.key = id;
      const wrap = add(row, 'div', '', 'sInfo');
      const heading = add(wrap, 'div', '', 'sName');
      add(heading, 'b', g.name, 'trim').title = g.name;
      if (g.custom) add(heading, 'em', '自定义');
      if (admin) {
        const stat = stats.find(x => x.id === id);
        const live = running.filter(r => r.id === id);
        const current = !g.enabled ? '已停用' : !live.length ? '' : live.some(r => r.elevated) ? '管理员' :
          live.some(r => r.elevated == null) ? '权限未知' : '普通权限';
        if (current) add(heading, 'em', current, current === '管理员' ? 'warn' : '');
        add(wrap, 'small', stat ? '高权限 ' + stat.elevated + ' 次 / 检测 ' + stat.observed + ' 次' : '暂无有效检测记录');
        const mode = add(row, 'select', '');
        mode.setAttribute('aria-label', g.name + '权限提醒');
        for (const [value, name] of [['auto','自动'],['required','需授权'],['muted','不提醒']])
          add(mode, 'option', name).value = value;
        mode.value = g.reminder || 'auto';
        mode.onchange = () => send('reminder', { key: id, label: mode.value });
      } else {
        const detail = games ? g.process : 'UID ' + id;
        add(wrap, 'small', detail, 'trim').title = detail;
        if (isRunning(g) && games) add(heading, 'em', '运行中');
        if (g.custom) {
          const remove = add(row, 'button', '移除', 'sDrop');
          remove.setAttribute('aria-label', '移除' + g.name);
          remove.onclick = () => {
            if (remove.dataset.armed) send(games ? 'dropGame' : 'dropCreator', { key: id });
            else {
              remove.textContent = '确认移除';
              remove.dataset.armed = '1';
              setTimeout(() => { remove.textContent = '移除'; delete remove.dataset.armed; }, 3500);
            }
          };
        }
        const toggle = add(row, 'button', '');
        toggle.setAttribute('role','switch');
        toggle.setAttribute('aria-label','启用' + g.name);
        toggle.setAttribute('aria-checked', String(g.enabled));
        toggle.onclick = () => send(games ? 'game' : 'creator', { key: id, on: !g.enabled });
      }
    }
    position();
  }
  function select(index) {
    tab = index;
    tabs.forEach((b, i) => b.setAttribute('aria-pressed',String(i === tab)));
    el('#sAdd').hidden = tab === 2;
    query.placeholder = tab === 0 ? '搜索 UP 主或 UID' : '搜索游戏或进程名';
    query.value = '';
    only = tab === 2;
    el('#sOnly').setAttribute('aria-pressed',String(only));
    edit(false);
    render();
    el('#preferences').scrollTop = 0;
  }
  const open = () => {
    if (!data) return notify('正在读取设置，请稍候');
    main.hidden = true;
    box.hidden = false;
    el('#head strong').textContent = '游戏与 UP 主';
    select(0);
  };
  function close() {
    if (!visible()) return;
    box.hidden = true;
    main.hidden = false;
    el('#head strong').textContent = '插件设置';
    el('#preferences').scrollTop = 0;
    position();
  }
  tabs.forEach((btn, i) => btn.onclick = () => select(i));
  el('#manageSupport').onclick = open;
  query.oninput = render;
  el('#sOnly').onclick = () => {
    only = !only;
    el('#sOnly').setAttribute('aria-pressed',String(only));
    render();
  };
  el('#sAdd').onclick = () => edit(form.hidden);
  for (const [button, key] of [['sDefault','default'],['sAll','all'],['sNone','none']])
    el('#' + button).onclick = () => send('presets', { key });
  const chip = el('#accessChip'), banner = el('#accessNotice');
  chip.onclick = banner.onclick = (event) => {
    if (event.isTrusted) queue('setting','admin');
  };
  return {
    visible, open, close, currentCreator,
    configureCreator() {
      open();
      if (!data) return;
      const owner = currentCreator();
      if (!owner) return;
      if (data.creators.some(c => c.uid === owner.uid)) {
        query.value = owner.uid;
        render();
      } else {
        edit(true);
        key.value = owner.uid;
        label.value = owner.name;
      }
    },
    receive(next) {
      data = next;
      el('#supportCount').textContent = '已启用 ' + data.games.filter(g => g.enabled).length + ' 款游戏 · ' +
        data.creators.filter(c => c.enabled).length + ' 位 UP 主';
      if (visible() && !form.hidden) {
        edit(false);
        query.value = '';
      }
      render();
    },
    permissions(plugin) {
      permissions = plugin.permissions;
      const names = permissions?.pending || [];
      const hint = names.join('、') + ' · 热键可能需要管理员权限';
      chip.hidden = home || !names.length || !plugin.hotkeys || plugin.elevated;
      banner.hidden = !names.length || !plugin.hotkeys || plugin.elevated;
      el('#live').classList.toggle('needsGrant', !banner.hidden);
      chip.title = banner.title = hint;
      el('#accessNotice span').textContent = hint;
      render();
    }
  };
}