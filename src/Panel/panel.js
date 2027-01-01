(() => {
  const key = '__yyGuideRemote2';
  let authors = new Set(initialCreators);
  const supported = uid => authors.has(String(uid ?? ''));
  const home = location.pathname === '/index.html';
  if (location.origin !== 'https://bilipc.bilibili.com' || (!home && location.pathname !== '/player.html'))
    return 'wrong';
  window[key]?.remove();
  const host = document.createElement('div'),
    root = host.attachShadow({ mode: 'open' });
  host.id = 'yy-guide-tools';
  host.classList.toggle('home', home);
  const icons = {
    settings: '<path d="M4 5h16M4 12h16M4 19h16"/><g fill="var(--surface)"><circle cx="9" cy="5" r="2.5"/><circle cx="15" cy="12" r="2.5"/><circle cx="9" cy="19" r="2.5"/></g>',
    update: '<path d="M20 5v5h-5M4 19v-5h5M5 9a7.5 7.5 0 0 1 14.5.5M19 15A7.5 7.5 0 0 1 4.5 14"/>',
    cloud: '<path d="M6 18a5 5 0 0 1-.7-9.9 7 7 0 0 1 13.5 1.4A4.3 4.3 0 0 1 18 18M12 11v10m-3-3 3 3 3-3"/>',
    external: '<path d="M13 4h7v7m0-7L10 14m-1-9H4v15h15v-5"/>',
    archive: '<path d="M3 4h18v4H3zM5 8v12h14V8M9 12h6"/>',
    finish: '<circle cx="12" cy="12" r="9"/><path d="m8 12 2.7 2.7L16 9.3"/>',
    restore: '<path d="M4 10a8.3 8.3 0 1 1 2.2 8.1M4 4.5V10h5.5"/><path d="M12 8v4l3 2"/>',
    volume: '<path d="M3 9h4l5-4v14l-5-4H3zM16 9a4 4 0 0 1 0 6M19 6a8 8 0 0 1 0 12"/>',
    star: '<path d="m12 2.9 2.8 5.8 6.4 1-4.6 4.4 1 6.5-5.6-3-5.7 3 1.1-6.5-4.6-4.4 6.4-1Z"/>',
    edit: '<path d="m4 16-1 5 5-1 12-12a2.93 2.93 0 0 0-4-4ZM14 6l4 4"/>',
    arrow: '<path d="m9 5 7 7-7 7"/>',
    back: '<path d="m14 5-7 7 7 7"/>',
    route: '<path d="M9 6h12M9 12h12M9 18h12M3.5 6H4m-.5 6H4m-.5 6H4" />',
    filter:
      '<path d="M3 7.5h4m4 0h10M3 16.5h10m4 0h4"/><circle cx="9" cy="7.5" r="2.4"/><circle cx="15" cy="16.5" r="2.4"/>',
    folder:
      '<path d="M2 7V5c0-1 .8-1.5 1.5-1.5h6l2.5 3h8c1.2 0 2 .9 2 2v9.8c0 1.3-.8 2.2-2 2.2H4c-1 0-2-1-2-2V7Zm0 3h20"/>',
    pin: '<path d="M6.5 4h11m-9 0v6l-3 4v1h13v-1l-3-4V4M12 15v6"/>',
    rewind: '<path d="M4 10a8 8 0 1 1 .8 6.2M4 4v6h6"/>',
    tick: '<path d="m5 12 4 4 10-9"/>',
    book: '<path d="M6 3h12a1 1 0 0 1 1 1v17l-7-4.6L5 21V4a1 1 0 0 1 1-1Z"/><path d="m10 7 4 2.6-4 2.6Z" fill="currentColor" stroke-width="1.1"/>',
    save: '<path d="M6 3h12a1 1 0 0 1 1 1v17l-7-4.6L5 21V4a1 1 0 0 1 1-1Z"/><path d="M9 9.5h6m-3-3v6"/>',
    search: '<circle cx="10" cy="10" r="6.5"/><path d="m15 15 5.5 5.5"/>',
    close: '<path d="m6 6 12 12M18 6 6 18"/>',
    play: '<path d="M7 5.5v13l11-6.5Z" fill="currentColor" stroke-width="1.4"/>',
    check: '<path d="m4 12 5 5L20 6"/>',
    main: '<rect x="2" y="3.5" width="20" height="13.5" rx="2.2"/><path d="M12 17v3.5m-4 0h8M10.6 8.2l1.8-1.1v6.2"/>',
    overlay: '<rect x="2" y="4" width="20" height="16" rx="2"/><rect x="11" y="11" width="8" height="6" rx="1" fill="currentColor" stroke="none"/><path d="m5.2 7 3.7 3.7m0-3v3h-3" stroke-width="1.5"/>',
    second:
      '<rect x="2" y="3.5" width="20" height="13.5" rx="2.2"/><path d="M12 17v3.5m-4 0h8M10 8.6a2 1.9 0 0 1 4 .2c0 1.6-2.6 2.8-4 4.5h4.2" stroke-width="1.55"/>',
  };
  const icon = (k) =>
    '<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">' +
    icons[k] +
    '</svg>';
  function btn(id, title, k, cl = '') {
    return (
      '<button id="' +
      id +
      '" type="button" aria-label="' +
      title +
      '" data-tip="' +
      title +
      '" class="ic ' +
      cl +
      '">' +
      icon(k) +
      '</button>'
    );
  }
  root.innerHTML =
    '<style>' +
    panelStyles +
    '</style>' +
    '<div id="bar" role="toolbar" aria-label="攻略与显示器"><button id="soundChip" type="button" hidden>' +
    icon('volume') +
    '<span></span></button>' +
    '<button id="accessChip" type="button" hidden>热键授权</button>' +
    btn('live', '原神攻略遥控器', 'book') +
    btn('mini', '游戏悬浮窗', 'overlay') +
    btn('main', '1 号屏 · 恢复窗口', 'main') +
    btn('second', '2 号屏 · 界面最大化', 'second') +
    '</div>' +
    '<aside id="miniMenu" role="dialog" aria-label="小窗设置" hidden>' +
    '<div class="popHead">' + icon('overlay') + '<strong>游戏小窗</strong>' +
    '<button type="button" id="popToggle" role="switch" aria-label="游戏小窗"></button></div>' +
    '<div class="popLine"><span>位置</span><div id="popCorner" role="group" aria-label="小窗位置">' +
    ['左上角','右上角','右下角','左下角'].map((name,i) =>
      '<button type="button" title="' + name + '" aria-label="' + name + '"><i class="place p' + i + '"></i></button>').join('') +
    '</div></div><div class="popLine"><span>大小</span><div id="popSize" role="group" aria-label="小窗大小">' +
    ['小','标准','大'].map(name => '<button type="button">' + name + '</button>').join('') + '</div></div>' +
    '<div id="popState"><div id="popWhy" role="status"></div>' +
    '<button type="button" id="popEnable" hidden>＋ 启用当前 UP 主</button><small id="popScope" hidden>同时启用该作者的进度、暂停和降音联动</small></div>' +
    '<div id="popNote" role="status" hidden></div>' +
    '<button type="button" id="popNative" hidden>' + icon('overlay') + '使用 B 站原生小窗' + icon('arrow') + '</button>' +
    '<div class="popFoot"><button type="button" id="popManage">配置 UP 主</button>' +
    '<button type="button" id="popStop" hidden>退出模拟</button></div></aside>' +
    '<section id="guides" role="dialog" aria-label="原神攻略遥控器" hidden>' +
    '<header id="head">' +
    btn('back', '返回', 'back') +
    '<strong class="trim">原神攻略遥控器</strong><button id="completed" type="button">' +
    icon('archive') +
    '已完成<b></b></button><button id="finishGroup" type="button" hidden></button>' +
    btn('tinyMini', '小窗设置', 'overlay') +
    btn('save', '保存当前定位点', 'save') +
    btn('settings', '插件设置与更新', 'settings') +
    btn('close', '收起', 'close') +
    '</header>' +
    '<div id="preferences" hidden><div id="prefMain">' +
    '<div class="prefBlock rosterLink"><button type="button" id="manageSupport" class="prefRow"><div><b>游戏与 UP 主</b><small id="supportCount">管理游戏预设和攻略作者</small></div>' + icon('arrow') + '</button></div>' +
    '<div class="prefBlock" id="audioPrefs" hidden>' +
    '<div class="prefRow"><div><b>游戏自动降音</b><small>攻略播放时最多 20%，B 站音量不变</small></div>' +
    '<button role="switch" aria-label="游戏自动降音" id="audioEnabled"></button></div>' +
    '<div class="prefRow" id="pauseRow"><div><b>攻略暂停时</b><small>手动和自动暂停均生效，不超过原音量</small></div>' +
    '<select id="pauseLevel" aria-label="攻略暂停时的游戏音量"><option value="20">保持 20%</option>' +
    [30,40,50,60].map(n => '<option value="' + n + '">最多 ' + n + '%</option>').join('') +
    '<option value="100">恢复原音量</option></select></div>' +
    '<div class="prefRow" id="tipsRow"><b>暂停和继续时显示音量提示</b><button role="switch" aria-label="暂停和继续时显示音量提示" id="pauseTips"></button></div></div>' +
    '<div class="prefBlock"><div class="prefRow"><div><b id="build"></b><small id="updateStatus" role="status"></small></div>' +
    '<button id="checkUpdate" class="prefAction">' + icon('update') + '<span>检查更新</span></button></div>' +
    '<button id="updateNow" class="prefAction" hidden></button>' +
    '<div class="downloads" role="group" aria-label="下载正式版">' +
    '<button id="quark" class="prefAction">' + icon('cloud') + '夸克网盘下载</button>' +
    '<button id="download" class="prefAction">' + icon('external') + 'GitHub 正式版</button></div>' +
    '<div class="prefRow"><div><b>自动检查更新</b><small>每天检查一次，GitHub 失败时尝试备用源</small></div>' +
    '<button role="switch" aria-label="自动检查更新" id="automatic"></button></div>' +
    '<div class="prefRow"><div><b>自动下载安装</b><small id="installHelp"></small></div>' +
    '<button role="switch" aria-label="自动下载安装" id="autoInstall"></button></div></div>' +
    '<div class="prefBlock"><div class="prefRow"><div><b>游戏热键</b><small id="keyMode"></small></div>' +
    '<button role="switch" aria-label="启用游戏热键" id="useKeys"></button></div>' +
    '<div class="prefRow" id="keyRow"><div id="keySummary"></div><button class="prefAction" id="editKeys">按键设置</button></div>' +
    '<div class="prefRow"><div><b id="privilege"></b><small id="privilegeNote"></small></div>' +
    '<button id="grant" class="prefAction">申请权限</button></div></div>' +
    '<div class="prefBlock"><div class="prefRow"><div><b>独立小窗菜单</b><small>关闭后恢复旧版，改在攻略书签中调整小窗</small></div>' +
    '<button type="button" role="switch" aria-label="独立小窗菜单" id="separateMini"></button></div>' +
    '<div class="prefRow"><div><b>调试模式 · 模拟单屏</b><small id="simulationHint"></small></div>' +
    '<button type="button" role="switch" aria-label="调试模式 · 模拟单屏" aria-describedby="simulationHint" id="simulateSingle"></button></div></div>' +
    '<div id="linkOptions" class="prefBlock" hidden><div class="prefRow"><div><b>登录启动并常驻检测</b><small>从网页或 EXE 打开 B 站时提醒重连。关闭后随 B 站退出。</small></div>' +
    '<button type="button" role="switch" id="resident" aria-label="登录启动并常驻检测"></button></div>' +
    '<div class="prefRow"><div><b>启动入口</b><small>自动修复个人快捷方式，公共入口需授权</small></div><button class="prefAction" id="repair">检查修复</button></div></div>' +
    '<div class="prefBlock"><div class="prefRow"><div><b id="installState"></b><small id="installNote"></small></div>' +
    '<button id="setup" class="prefAction"></button></div></div>' +
    '<p>连接仅限本机。其他本机程序可能访问已登录页面。完全退出 B 站可关闭端口。</p></div><div id="roster" hidden></div></div>' +
    '<button id="accessNotice" hidden><span class="trim"></span><b>申请权限</b></button>' +
    '<div id="compact">' +
    btn('one', '1 号屏 · 恢复窗口', 'main') +
    btn('two', '2 号屏 · 界面最大化', 'second') +
    '</div>' +
    '<div id="miniTools" role="group" aria-label="单屏游戏小窗" hidden>' +
    '<button id="miniToggle" type="button">' + icon('overlay') + '<span>游戏小窗</span></button>' +
    '<select id="miniCorner" aria-label="小窗位置" title="小窗位置"><option>左上角</option><option>右上角</option><option>右下角</option><option>左下角</option></select>' +
    '<select id="miniSize" aria-label="小窗大小" title="小窗大小"><option>小</option><option>标准</option><option>大</option></select>' +
    '<button type="button" id="stopSimulation" hidden title="退出模拟，恢复自动识别屏幕">退出模拟</button></div>' +
    '<div id="miniInfo" hidden><span role="status"></span><button type="button" id="miniCreator">配置 UP 主</button><button id="nativeMini" type="button" hidden title="改用 B 站自带的小窗模式（S）">B 站小窗</button></div>' +
    '<div id="soundLine" role="status" aria-live="polite" hidden></div>' +
    '<div id="now" hidden><div class="line"><span class="here">当前</span><span id="current" class="trim"></span><span id="activeDone" hidden>已完成</span><span id="time"></span></div><div id="partLine" class="line"><span id="number" class="tag"></span><span id="part" class="trim"></span></div><div class="track"><i class="fill"></i></div></div>' +
    '<div id="tools"><div class="search">' +
    icon('search') +
    '<input id="query" aria-label="搜索攻略及分 P" placeholder="搜攻略、UP 主、版本、分 P" maxlength="80" spellcheck="false" autocomplete="off"><button id="clear" type="button" aria-label="清空搜索" hidden>' +
    icon('close') +
    '</button></div>' +
    btn('favorite', '只看收藏', 'star') +
    btn('filter', '筛选和分组', 'filter') +
    '</div>' +
    '<div id="filters" hidden></div><div class="label"><span id="count"></span><span id="applied" class="trim"></span><button id="reset" hidden>重置筛选</button></div><div id="list"></div>' +
    '<div id="editForm" hidden><div id="original"></div><label>攻略名称<input id="alias" maxlength="72" autocomplete="off" placeholder="留空使用识别名"></label><label>我的分组<input id="folder" maxlength="24" autocomplete="off" placeholder="输入新分组或选择已有分组"></label><div class="choices" id="folders"></div><div class="line"><button class="flat" id="restoreName">恢复识别名</button><button id="commit" class="mini">' +
    icon('check') +
    '保存</button></div></div>' +
    '<span id="msg" role="status"></span></section>';
  const el = (s) => root.querySelector(s),
    panel = el('#guides'),
    pop = el('#miniMenu'),
    list = el('#list'),
    input = el('#query'),
    live = el('#live');
  el('#one').append('恢复窗口');
  el('#two').append('界面最大化');
  el('#mini').hidden = true;
  if (home) {
    for (const id of ['one', 'two', 'compact', 'main', 'second', 'save']) el('#' + id).hidden = true;
    el('#bar').setAttribute('aria-label', '攻略书签');
  }
  let prefs = null;
  const bindingNames = () => prefs?.keyNames || ['End', 'Del', 'PgDn', 'Ctrl+End', 'Ctrl+PgDn'];
  const preferences = el('#preferences');
  el('#settings').hidden = true;
  const manager = installSupport(el, queue, notifySupport, position, home);
  function notifySupport(text) { notify(text); }
  function paintSettings(state) {
    if (!state) return;
    prefs = state;
    manager.permissions(state);
    el('#settings').hidden = false;
    el('#build').textContent = '原神攻略遥控器 v' + state.version;
    el('#updateStatus').textContent = state.update;
    el('#checkUpdate').disabled = !!state.checking || !!state.installing || !!state.ready;
    el('#checkUpdate span').textContent = state.checking ? '检查中' : '检查更新';
    const canInstall = state.canUpdate && state.automatic;
    el('#updateNow').hidden = !state.latest || !state.canUpdate;
    el('#updateNow').disabled = !!state.installing || !!state.checking;
    el('#updateNow').textContent = state.installing ? '正在下载安装…' : '下载并安装 v' + state.latest;
    el('#installHelp').textContent = !state.canUpdate ? '启用启动联动并从已安装版本运行后可用' :
      !state.automatic ? '先开启自动检查更新' : '游戏中延后，可能需系统授权，下次启动生效';
    el('#automatic').disabled = !!state.installing;
    el('#autoInstall').disabled = !canInstall || !!state.installing;
    el('#autoInstall').setAttribute('aria-checked', String(!!(canInstall && state.autoInstall)));
    host.classList.toggle('hasUpdate', !!state.latest);
    el('#automatic').setAttribute('aria-checked', String(!!state.automatic));
    el('#useKeys').setAttribute('aria-checked', String(!!state.hotkeys));
    el('#separateMini').setAttribute('aria-checked', String(!!state.separateMini));
    const testing = !!state.simulateSingle;
    host.classList.toggle('simulating', testing);
    el('#simulateSingle').setAttribute('aria-checked', String(testing));
    el('#simulationHint').textContent = testing
      ? '模拟中 · 仅显示已启用 UP 主的视频。请勿最小化播放窗口，切回游戏测试。'
      : '多屏下临时测试游戏小窗，保留 Windows 显示设置。';
    el('#keyMode').textContent = state.keyMode || '标准键盘';
    const names = bindingNames();
    const actions = ['暂停 / 继续', '回退', '快进'];
    el('#keySummary').replaceChildren(...actions.map((label, i) => {
      const item = document.createElement('span'), key = document.createElement('kbd');
      key.textContent = names[i];
      item.append(key, label);
      return item;
    }));
    const resume = el('#cuePause span');
    if (resume) resume.textContent = state.hotkeys ? names[0] + ' 继续' : '点击视频继续';
    el('#grant').disabled = !!state.elevated;
    el('#grant').textContent = state.elevated ? '已授权' : '申请权限';
    el('#privilege').textContent = state.elevatedHost ? '高权限连接' : state.elevated ? '管理员热键' : '普通权限';
    el('#privilegeNote').textContent = state.elevatedHost ? '遥控器已使用管理员权限，可从托盘关闭连接' :
      state.elevated ? '仅热键进程使用管理员权限' : '点申请后由 Windows 授权，仅用于游戏热键';
    el('#installState').textContent = state.installed ? '已随 B 站启动' : '随 B 站启动';
    el('#installNote').textContent = state.installed ? '卸载会还原快捷方式，保留攻略记录' : '备份并联动现有的 B 站快捷方式';
    el('#setup').textContent = state.installed ? '卸载插件' : '启用联动';
    el('#setup').classList.toggle('danger', !!state.installed);
    el('#setup').disabled = !!state.installing;
    el('#linkOptions').hidden = !state.canRepair;
    el('#resident').setAttribute('aria-checked', String(!!state.resident));
    el('#repair').disabled = !!state.installing;
  }
  function showPreferences(show) {
    manager.close();
    preferences.hidden = !show;
    panel.classList.toggle('configuring', show);
    el('#settings').setAttribute('aria-expanded', String(show));
    if (show) {
      el('#head strong').textContent = '插件设置';
      el('#back').hidden = false;
      el('#back').focus({ preventScroll: true });
    } else {
      dirty = true;
      draw();
    }
    position();
  }
  el('#settings').onclick = () => showPreferences(true);
  for (const [id, action] of Object.entries({
    repair: 'repair', resident: 'resident', checkUpdate: 'check', automatic: 'auto', useKeys: 'keys', editKeys: 'editKeys', download: 'release', quark: 'quark',
    autoInstall: 'autoInstall', updateNow: 'updateNow',
  })) el('#' + id).onclick = () => queue('setting', action);
  el('#grant').onclick = (event) => {
    if (event.isTrusted) queue('setting', 'admin');
  };
  el('#separateMini').onclick = () => queue('setting', prefs?.separateMini ? 'miniLegacy' : 'miniSeparate');
  el('#simulateSingle').onclick = () => queue('setting', prefs?.simulateSingle ? 'simulateSingleOff' : 'simulateSingleOn');
  el('#stopSimulation').onclick = () => queue('setting', 'simulateSingleOff');
  el('#setup').onclick = () => queue('setting', prefs?.installed ? 'uninstall' : 'install');
  live.setAttribute('aria-controls', 'guides');
  live.setAttribute('aria-expanded', 'false');
  live.setAttribute('aria-haspopup', 'dialog');
  let now = null,
    rows = [],
    seen = Date.now(),
    touch = seen,
    dirty = true,
    notifyTimer = 0,
    disposed = false;
  const clock = (n) => {
    n = Math.max(0, Math.floor(n || 0));
    return (
      (n >= 3600 ? Math.floor(n / 3600) + ':' : '') +
      String(Math.floor(n / 60) % 60).padStart(2, '0') +
      ':' +
      String(n % 60).padStart(2, '0')
    );
  };
  const progress = (r) => Math.max(0, Math.min(100, (100 * r.sec) / (r.len || 1))) + '%';
  const video = () =>
    document.querySelector('.bpx-player-video-wrap video') || document.querySelector('video');
  let miniSettings = null;
  let blockedCreator = false;
  function miniStatus() {
    const info = el('#miniInfo'), mini = el('#mini');
    info.hidden = !miniSettings || !!prefs?.separateMini;
    blockedCreator = false;
    if (!miniSettings) return;
    const owner = manager.currentCreator(), v = video();
    blockedCreator = !!owner && !supported(owner.uid);
    const noGame = prefs?.permissions?.running?.length === 0;
    const why = !miniSettings.enabled ? '小窗已关闭，点上方「开启小窗」'
      : blockedCreator ? '小窗未显示 · 未启用 UP 主「' + (owner.name || owner.uid) + '」'
      : v?.ended ? '视频已结束，重播或切换分 P 后再试'
      : !now ? '等待正片就绪，请确认已加载视频'
      : noGame ? '未检测到已启用的游戏，请检查游戏名单并启动游戏'
      : '收起面板并切回已启用的游戏，播放窗口不要最小化';
    if (prefs?.separateMini) {
      const frameMissing = miniSettings.enabled && !blockedCreator && now && !v?.ended && !noGame && !viewport(true);
      const waiting = miniSettings.enabled && (blockedCreator || !now || v?.ended || noGame || frameMissing);
      const status = !miniSettings.enabled ? 'off' : waiting ? 'wait' : 'ready';
      const text = !miniSettings.enabled ? '已关闭，打开上方开关即可启用'
        : blockedCreator ? '未启用 UP 主「' + (owner.name || owner.uid) + '」'
        : frameMissing ? '未获取完整画面，请还原播放窗口'
        : status === 'ready' ? '切回游戏显示小窗，悬停可打开 B 站' : why;
      const reason = el('#popWhy');
      if (reason.textContent !== text) reason.textContent = text;
      mini.dataset.status = pop.dataset.status = status;
      if (pop.dataset.owner !== (owner?.uid || '')) {
        pop.dataset.owner = owner?.uid || '';
        el('#popNote').hidden = true;
      }
      el('#popEnable').hidden = el('#popScope').hidden = !blockedCreator || !miniSettings.enabled;
      setTip(mini, (prefs.simulateSingle ? '模拟单屏 · ' : '') +
        (blockedCreator && miniSettings.enabled ? '当前 UP 主未启用' : waiting ? '等待游戏或视频就绪' :
          miniSettings.enabled ? '游戏小窗已就绪' : '游戏小窗已关') + ' · 小窗设置');
      return;
    }
    const line = el('#miniInfo span');
    if (line.textContent !== why) line.textContent = why;
    const warn = miniSettings.enabled && blockedCreator;
    info.classList.toggle('warning', warn);
    mini.classList.toggle('blocked', warn);
    const tip = warn ? '当前 UP 主未启用 · 点击查看' : nativeButton ? '游戏小窗 / B 站小窗'
      : !miniSettings.enabled ? '开启游戏小窗' : !now || v?.ended || noGame ? why : '游戏小窗已开 · 请勿最小化 B 站';
    setTip(mini, (prefs?.simulateSingle ? '模拟单屏 · ' : '') + tip);
  }
  el('#popManage').onclick = el('#miniCreator').onclick = () => {
    if (panel.hidden) live.click();
    showPreferences(true);
    manager.configureCreator();
  };
  function setMini(second, settings) {
    miniSettings = second ? null : settings || { enabled: true, corner: 1, size: 1 };
    host.classList.toggle('single', !!miniSettings);
    el('#main').hidden = el('#second').hidden = !!miniSettings;
    el('#compact').hidden = !!miniSettings;
    const separate = !!(miniSettings && prefs?.separateMini);
    const mini = el('#mini');
    host.classList.toggle('separate', separate);
    mini.hidden = !miniSettings;
    el('#miniTools').hidden = !miniSettings || separate;
    el('#tinyMini').hidden = !separate;
    if (separate) {
      mini.classList.remove('blocked');
      mini.removeAttribute('aria-pressed');
      mini.setAttribute('aria-haspopup','dialog');
      mini.setAttribute('aria-controls','miniMenu');
      mini.setAttribute('aria-expanded',String(!pop.hidden));
      el('#popToggle').setAttribute('aria-checked', String(miniSettings.enabled));
      for (const [group,key] of [['popCorner','corner'],['popSize','size']]) {
        el('#' + group).querySelectorAll('button').forEach((button, index) => {
          button.setAttribute('aria-pressed', String(miniSettings[key] === index));
        });
      }
      el('#popStop').hidden = !prefs.simulateSingle;
    } else {
      closeMini();
      delete mini.dataset.status;
      for (const att of ['aria-haspopup','aria-controls','aria-expanded']) mini.removeAttribute(att);
    }
    el('#stopSimulation').hidden = !miniSettings || !prefs?.simulateSingle;
    miniStatus();
    if (!miniSettings || separate) return;
    const title = (prefs?.simulateSingle ? '模拟单屏 · ' : '') +
      (miniSettings.enabled ? '点击关闭游戏小窗' : '在游戏中悬浮显示攻略');
    for (const node of [el('#mini'), el('#miniToggle')])
      node.setAttribute('aria-pressed', String(miniSettings.enabled));
    const keys = bindingNames();
    const enabled = prefs?.hotkeys !== false;
    setTip(el('#miniToggle'), title + (enabled ? ' · ' + keys[3] + ' 临时隐藏或显示 · ' + keys[4] + ' 换角' : ''));
    setTip(el('#miniCorner'), '小窗位置' + (enabled ? ' · ' + keys[4] + ' 换角' : ''));
    el('#miniToggle span').textContent = miniSettings.enabled ? '游戏小窗' : '开启小窗';
    el('#miniCorner').selectedIndex = miniSettings.corner;
    el('#miniSize').selectedIndex = miniSettings.size;
  }
  // Normalized player coordinates exclude the title bar, comments and letterboxing.
  function viewport(checkFrame = false) {
    const v = video();
    if (!miniSettings?.enabled || (!checkFrame && (!panel.hidden || !pop.hidden)) || !now || !v?.videoWidth || !v.videoHeight || v.ended) return null;
    const rect = v.getBoundingClientRect();
    if (rect.width < 32 || rect.height < 18 || !innerWidth || !innerHeight) return null;
    let { x, y, width, height } = rect;
    if (getComputedStyle(v).objectFit === 'contain') {
      const scale = Math.min(width / v.videoWidth, height / v.videoHeight);
      x += (width - v.videoWidth * scale) / 2;
      y += (height - v.videoHeight * scale) / 2;
      width = v.videoWidth * scale;
      height = v.videoHeight * scale;
    }
    if (x < -1 || y < -1 || x + width > innerWidth + 1 || y + height > innerHeight + 1) return null;
    const left = Math.max(0, x), top = Math.max(0, y);
    return {
      x: left / innerWidth, y: top / innerHeight,
      w: (Math.min(x + width, innerWidth) - left) / innerWidth,
      h: (Math.min(y + height, innerHeight) - top) / innerHeight,
      aspect: innerWidth / innerHeight, title: document.title.slice(0, 512),
    };
  }
  function read() {
    const v = video(),
      g = document
        .querySelector('#app')
        ?.__vue_app__?.config?.globalProperties?.$pinia?._s?.get('usePlayerStore');
    const a = g?.videoData?.View,
      r = window.getPlayerResumeInfo?.(),
      q = r?.query;
    if (
      !v ||
      !(v.duration > 0) ||
      !Number.isFinite(v.duration) ||
      v.readyState < 1 ||
      g?.adLoading ||
      g?.dataLoading ||
      !a?.bvid ||
      !r ||
      (q?.bvid && q.bvid !== a.bvid)
    )
      return null;
    const cid = Number(g?.cid || q?.cid),
      page = a.pages?.find((o) => Number(o.cid) === cid);
    if (!page || Math.abs(v.duration - page.duration) > 4 || !supported(a.owner?.mid))
      return null;
    return {
      bv: a.bvid,
      cid: String(cid),
      p: +page.page,
      title: a.title,
      part: page.part,
      owner: String(a.owner?.mid || ''),
      uploader: String(a.owner?.name || '').slice(0, 64),
      sec: v.currentTime,
      len: v.duration,
      paused: v.paused,
      visible: document.visibilityState === 'visible' || !v.paused,
    };
  }
  const filters = { game: '', creator: '', kind: '', version: '', folder: '' };
  const filterLabels = { game: '游戏', creator: 'UP 主', kind: '类型', version: '版本', folder: '分组' };
  let completedView = false,
    priorList = null,
    lastView = '',
    lastAction = -Infinity;
  const inScope = (b) => !!b.completed === completedView;
  const scope = () => rows.filter(inScope);
  const subtle = (node, frames, duration = 145) => {
    if (!node || panel.hidden || !node.animate || matchMedia('(prefers-reduced-motion: reduce)').matches)
      return;
    node.animate(frames, { duration, easing: 'cubic-bezier(.2,.7,.35,1)' });
  };
  let onlyStar = false,
    detail = '',
    series = null,
    editing = '',
    homeQuery = '',
    homeScroll = 0,
    pageFocus = '',
    lastRoutes = '',
    lastRoutesAt = 0;
  const commands = [];
  const byId = (id) => rows.find((b) => b.bv === id);
  const recent = (b) => b.pages.find((p) => p.cid === b.latest) || b.pages[0];
  const groupNames = () =>
    Array.from(new Set(rows.map((r) => r.folder).filter(Boolean))).sort((a, b) =>
      a.localeCompare(b, 'zh-CN'),
    );
  const kinds = (b) => b.kinds || [b.kind];
  const isQuest = (s) => s === '开图主线' || s === '世界任务';
  const fieldValue = (b, k) => k === 'creator' ? b.owner : b[k];
  function fieldLabel(k, value) {
    if (!value) return '全部';
    if (value === '_none_') return '未分组';
    if (k !== 'creator') return value;
    const name = rows.find(b => b.owner === value)?.creator;
    if (!name) return 'UID ' + value;
    return rows.some(b => b.creator === name && b.owner !== value) ? name + ' · ' + value : name;
  }
  const labels = (k) =>
    Array.from(
      new Set(
        scope()
          .flatMap((r) => (k === 'kind' ? kinds(r) : [fieldValue(r,k)]))
          .filter(Boolean),
      ),
    ).sort((a, b) =>
      k === 'version' ? b.localeCompare(a, 'zh-CN', { numeric: true }) : a.localeCompare(b, 'zh-CN'),
    );
  const normalize = (t) =>
    String(t || '')
      .normalize('NFKC')
      .toLowerCase()
      .replace(/[·\s，、\-_\/（）()]/g, '');
  const notify = (text, ms = 2100, undo = '') => {
    clearTimeout(notifyTimer);
    const note = el('#popNote');
    note.hidden = pop.hidden || !text;
    if (!note.hidden) note.textContent = text;
    el('#msg').classList.toggle('canUndo', !!undo);
    el('#msg').textContent = panel.hidden ? '' : text;
    if (undo && !panel.hidden) {
      const cancel = document.createElement('button');
      cancel.type = 'button';
      cancel.id = 'undoCompletion';
      cancel.textContent = '撤销';
      cancel.onclick = () => {
        cancel.disabled = true;
        queue('undoCompletion', undo);
      };
      el('#msg').append(cancel);
    }
    el('#save').innerHTML = icon(text.startsWith('已保存定位点') ? 'check' : 'save');
    notifyTimer = setTimeout(() => {
      note.hidden = true;
      el('#msg').textContent = '';
      el('#save').innerHTML = icon('save');
    }, ms);
  };
  function queue(op, id = '', fields = {}) {
    if (commands.length > 4) return;
    commands.push({ op, id, ...fields });
    if (['save', 'edit'].includes(op)) notify('保存中…', 3000);
  }
  function setTip(node, text) {
    node.setAttribute('aria-label', text);
    if (node.classList.contains('ic')) node.dataset.tip = text;
    else node.title = text;
  }
  let sound = null;
  const soundClicks = new Map();
  function paintAudio(options) {
    if (!options) return;
    el('#audioPrefs').hidden = false;
    const enabled = options.mode !== 'off';
    const limit = options.mode === 'playing' ? 100 : options.pauseLevel;
    el('#audioEnabled').setAttribute('aria-checked', String(enabled));
    el('#pauseRow').hidden = !enabled;
    el('#pauseLevel').value = String(limit);
    el('#tipsRow').hidden = !enabled || limit === 20;
    el('#pauseTips').setAttribute('aria-checked', String(options.pauseTips));
  }
  for (const [id, prefix] of [['audioEnabled', ''], ['pauseTips', 'tips-']]) {
    const control = el('#' + id);
    control.onclick = () => queue('setting', 'audio:' + prefix + (control.getAttribute('aria-checked') === 'true' ? 'off' : 'on'));
  }
  el('#pauseLevel').onchange = e => queue('setting', 'audio:pause-' + e.target.value);
  const audioRows = () => (sound?.games?.length ? sound.games : [sound]);
  function soundCommand(item) {
    const game = item?.game || 'default';
    if (!sound?.visible || !item?.button || Date.now() - (soundClicks.get(game) || 0) < 650) return;
    soundClicks.set(game, Date.now());
    queue('sound', item.id || item.kind);
  }
  function setSound(next) {
    if (JSON.stringify(next) === JSON.stringify(sound)) return;
    sound = next;
    const shown = !!sound?.visible,
      chip = el('#soundChip'),
      line = el('#soundLine');
    chip.hidden = line.hidden = !shown;
    line.replaceChildren();
    host.classList.toggle('audioShown', shown);
    host.classList.toggle('softVolume', shown && ['bypass', 'manual', 'kept'].includes(sound.kind));
    host.classList.toggle('warnVolume', shown && sound.kind === 'error');
    host.classList.toggle('pausedVolume', shown && sound.kind === 'raised');
    if (shown) {
      chip.querySelector('span').textContent = sound.text;
      const items = audioRows(),
        multi = items.length > 1;
      chip.disabled = !multi && !sound.button;
      const help = multi
        ? '分游戏设置音量'
        : sound.button === '恢复'
          ? '恢复原音量，本次不再降低'
          : sound.button;
      setTip(chip, sound.detail + (help ? '，点击' + help : ''));
      items.forEach((item, i) => {
        const row = document.createElement('div');
        row.className = 'volumeRow';
        row.dataset.game = item.game || '';
        row.classList.toggle('soft', ['bypass', 'manual', 'kept'].includes(item.kind));
        row.classList.toggle('warn', item.kind === 'error');
        row.classList.toggle('raised', item.kind === 'raised');
        row.innerHTML = icon('volume') + '<span class="trim"></span>';
        row.querySelector('span').textContent = multi
          ? item.detail.replace(/\s*·\s*B 站(?:音量)?不变$/, '')
          : item.detail;
        row.title = item.detail;
        if (item.button) {
          const action = document.createElement('button');
          action.type = 'button';
          action.className = 'soundToggle';
          if (!i) action.id = 'soundToggle';
          action.textContent = item.button;
          setTip(
            action,
            (item.game || '') + ' · ' + (item.button === '恢复' ? '恢复原音量，本次不再降低' : item.button),
          );
          action.onclick = () => soundCommand(item);
          row.append(action);
        }
        line.append(row);
      });
      poke();
    }
    layout();
  }
  el('#soundChip').onclick = () => {
    if (!sound?.visible) return;
    const items = audioRows();
    if (items.length > 1) {
      if (panel.hidden) live.click();
      el('#soundLine').scrollTop = 0;
      return;
    }
    soundCommand(items[0]);
  };
  function clearSearch() {
    input.value = '';
    el('#clear').hidden = true;
  }
  function redraw(top = false) {
    dirty = true;
    draw();
    if (top) list.scrollTop = 0;
  }
  function setFavorite() {
    el('#favorite').setAttribute('aria-pressed', String(onlyStar));
    setTip(el('#favorite'), onlyStar ? '显示全部攻略' : '只看收藏');
  }
  function changeScope(done) {
    if (done === completedView) return;
    if (done)
      priorList = { query: input.value, star: onlyStar, filters: { ...filters }, scroll: list.scrollTop };
    completedView = done;
    if (done) {
      reset();
      position();
      return;
    }
    const prev = priorList;
    priorList = null;
    onlyStar = !!prev?.star;
    setFavorite();
    for (const k in filters) filters[k] = prev?.filters?.[k] || '';
    input.value = prev?.query || '';
    el('#clear').hidden = !input.value;
    refreshFilters();
    showFilters(false);
    list.scrollTop = prev?.scroll || 0;
    position();
  }
  function completeItem(id, node) {
    if (!id || Date.now() - lastAction < 320) return;
    lastAction = Date.now();
    subtle(
      node,
      [
        { transform: 'scale(1)' },
        { transform: 'scale(.97)', opacity: 0.63 },
        { transform: 'scale(1)', opacity: 1 },
      ],
      170,
    );
    queue(completedView ? 'restore' : 'complete', id);
  }
  function updateCompletionButton(button, id, count = 0) {
    const op = completedView ? '恢复' : '标记完成';
    const help = count
      ? (completedView ? '恢复本栏的 ' : '标记完成并归档本栏的 ') + count + ' 集'
      : completedView
        ? '恢复到常用列表'
        : '标记完成并归档，保留进度与分组';
    const group = button.id === 'finishGroup';
    const key = [op, count, group].join('/');
    if (button.dataset.op !== key) {
      button.dataset.op = key;
      button.innerHTML = icon(completedView ? 'restore' : 'finish');
      if (group) button.append(count ? (completedView ? '整栏恢复' : '整栏完成') : op);
      setTip(button, help);
    }
    button.onclick = () => completeItem(id, group ? button : button.closest('.card'));
  }
  function refreshFilters() {
    const box = el('#filters');
    box.replaceChildren();
    Object.keys(filters).forEach((k) => {
      const values = labels(k);
      if (k === "creator" && values.length < 2) { filters.creator = ""; return; }
      const wrap = document.createElement('div');
      wrap.className = 'chips';
      const head = document.createElement('span');
      head.textContent = filterLabels[k];
      const group = document.createElement('div');
      group.className = 'choices';
      wrap.append(head, group);
      if (filters[k] && !values.includes(filters[k]) && filters[k] !== '_none_') filters[k] = '';
      if (k === 'folder' && scope().some((b) => !b.folder)) values.push('_none_');
      for (const value of ['', ...values]) {
        const chip = document.createElement('button');
        chip.type = 'button';
        chip.textContent = fieldLabel(k, value);
        chip.dataset.field = k;
        chip.dataset.value = value;
        chip.setAttribute('aria-pressed', String(filters[k] === value));
        chip.onclick = () => {
          filters[k] = value;
          for (const x of group.children) x.setAttribute('aria-pressed', String(x === chip));
          redraw(true);
        };
        group.append(chip);
      }
      box.append(wrap);
    });
  }
  function showFilters(on) {
    el('#filters').hidden = !on;
    el('#filter').setAttribute('aria-pressed', String(on));
    if (on) refreshFilters();
    redraw();
  }
  function reset() {
    onlyStar = false;
    setFavorite();
    for (const k in filters) filters[k] = '';
    clearSearch();
    refreshFilters();
    showFilters(false);
    redraw(true);
  }
  function matches(b) {
    if (!inScope(b)) return [];
    if (detail && detail !== b.bv) return [];
    if (series && series.key !== b.seriesKey) return [];
    if (!detail && !series) {
      if (onlyStar && !b.fav) return [];
      if (
        Object.entries(filters).some(
          ([k, v]) => v && (k === 'kind' ? !kinds(b).includes(v) : v === '_none_' ? !!b[k] : v !== fieldValue(b, k)),
        )
      )
        return [];
    }
    const words = input.value
      .trim()
      .split(/\s+/)
      .filter(Boolean)
      .map((w) => (/^[①-⑳]$/.test(w) ? '开图主线' : '') + w.normalize('NFKC').toLowerCase());
    const base = normalize(
      [
        b.game,
        b.creator,
        b.owner,
        b.name,
        b.original,
        b.title,
        b.area,
        b.kind,
        b.version,
        b.bv,
        b.folder,
        b.seriesTitle,
        b.episodeTitle,
      ].join(' '),
    );
    const numbered =
      /^(#|[风岩雷草水火冰]?神瞳|影生翼滴|枪械蓝图|宝箱|摩拉堆|玉帛|纹路精巧的纽扣|绯红玉髓|流明晶石|地灵龛)(\d{1,5})$/;
    const types = words.filter(isQuest);
    if (!detail && !series && filters.kind) types.push(filters.kind);
    const pages = types.length
      ? b.pages.filter((p) => types.every((t) => (p.types || kinds(b)).includes(t)))
      : b.pages;
    const chapter = /^开图主线(\d{1,3})$/;
    const rest = words.filter(
      (w) =>
        !isQuest(w) &&
        (chapter.test(w) || /^p\d+$/i.test(w) || numbered.test(w) || !base.includes(normalize(w))),
    );
    if (!rest.length) return pages;
    return pages.filter((r) =>
      rest.every((w) => {
        if (/^p\d+$/i.test(w)) return r.p === Number(w.slice(1));
        const part = chapter.exec(w);
        if (part)
          return (
            (r.types || kinds(b)).includes('开图主线') &&
            (r.types ? r.partChapter : b.chapter) === Number(part[1])
          );
        const m = numbered.exec(w);
        if (!m) return normalize(r.part).includes(normalize(w));
        const tag = m[1].endsWith('神瞳') ? '神瞳' : m[1],
          n = Number(m[2]);
        return r.label?.ranges?.some(
          (x) => (x.name === tag || (tag === '宝箱' && x.name === '#')) && x.from <= n && x.to >= n,
        );
      }),
    );
  }
  function openSeries(item) {
    series = { key: item.id, title: item.b.seriesTitle, query: input.value, scroll: list.scrollTop };
    clearSearch();
    el('#filters').hidden = true;
    el('#filter').setAttribute('aria-pressed', 'false');
    redraw(true);
    position();
    if (item.hits < item.total) {
      const n = [...list.children].find((t) => t.dataset.id === item.b.bv);
      if (n) list.scrollTop = Math.max(0, n.offsetTop - list.offsetTop - 12);
    }
  }
  function closeSeries() {
    const prev = series;
    series = null;
    input.value = prev.query;
    el('#clear').hidden = !input.value;
    redraw();
    list.scrollTop = prev.scroll;
    position();
  }
  function showPage(id, match, keep = false) {
    if (!detail) {
      homeQuery = input.value;
      homeScroll = list.scrollTop;
    }
    detail = id;
    editing = '';
    pageFocus = match || '';
    input.value = keep ? homeQuery : '';
    el('#clear').hidden = !input.value;
    el('#filters').hidden = true;
    el('#filter').setAttribute('aria-pressed', 'false');
    redraw(true);
    position();
    if (pageFocus) {
      const target = [...list.children].find((n) => n.dataset.id === pageFocus);
      if (target) list.scrollTop = Math.max(0, target.offsetTop - list.offsetTop - 22);
    }
  }
  function back() {
    if (!preferences.hidden && manager.visible()) return manager.close();
    if (!preferences.hidden) return showPreferences(false);
    if (editing) {
      editing = '';
      redraw();
      position();
      return;
    }
    if (detail) {
      detail = '';
      input.value = homeQuery;
      el('#clear').hidden = !input.value;
      redraw();
      list.scrollTop = homeScroll;
      position();
      return;
    }
    if (series) {
      closeSeries();
      return;
    }
    if (!el('#filters').hidden) {
      showFilters(false);
      return;
    }
    if (completedView) {
      changeScope(false);
      return;
    }
    dismiss();
  }
  function edit(id) {
    const b = byId(id);
    if (!b) return;
    editing = id;
    el('#alias').value = b.alias || '';
    el('#alias').placeholder = b.original;
    el('#original').textContent = b.title;
    el('#folder').value = b.folder || '';
    const container = el('#folders');
    container.replaceChildren();
    const choices = Array.from(new Set(['', ...groupNames(), '正在跟跑', '稍后补漏']));
    for (const label of choices) {
      const chip = document.createElement('button');
      chip.type = 'button';
      chip.textContent = label || '未分组';
      chip.onclick = () => {
        el('#folder').value = label;
        el('#folder').oninput();
      };
      chip.dataset.group = label;
      container.append(chip);
    }
    el('#folder').oninput = () => {
      for (const n of container.children)
        n.setAttribute('aria-pressed', String(n.dataset.group === el('#folder').value.trim()));
    };
    el('#folder').oninput();
    showFilters(false);
    redraw();
    position();
    el('#alias').focus({ preventScroll: true });
  }
  function apply() {
    if (!editing) return;
    queue('edit', editing, { folder: el('#folder').value.trim(), alias: el('#alias').value.trim() });
    back();
  }
  function jump(b, r, op = 'resume') {
    if (b.owner && !supported(b.owner)) return notify('请先在插件设置中启用该 UP 主');
    queue(op, b.bv + '_' + r.cid);
    dismiss();
  }
  function mini(cls, key, title, fn) {
    const m = document.createElement('button');
    m.type = 'button';
    m.className = 'mini ' + cls;
    m.innerHTML = icon(key);
    setTip(m, title);
    m.onclick = fn;
    return m;
  }
  function makeCard(id, grouped = false) {
    const b = document.createElement('article');
    b.className = 'card';
    b.dataset.id = id;
    b.innerHTML =
      '<button class="headline"><span class="game trim"></span><span class="version"></span><span class="trim heading"></span></button><div class="actions"></div><div class="details"></div>' +
      '<button class="summary"><div class="line"><span class="resume">' +
      icon('play') +
      '</span><div class="body"><div class="line"><span class="tag"></span><span class="routeTitle trim"></span></div><div class="meta"><span class="track"><i class="fill"></i></span><span class="duration"></span><time></time></div></div></div></button><button class="go"></button>';
    if (grouped) {
      b.classList.add('series');
      b.querySelector('.actions').append(document.createElement('span'));
      b.querySelector('.go').innerHTML = '选集' + icon('arrow');
    } else
      b.querySelector('.actions').append(
        mini('mark', 'star', '收藏', () => queue('star', id)),
        mini('manage', 'edit', '重命名和分组', () => edit(id)),
      );
    b.querySelector('.actions').append(mini('finish', 'finish', '标记完成', () => {}));
    return b;
  }
  function resumePage(b, matching) {
    const last = recent(b);
    return matching.includes(last) ? last : matching.find((p) => p.stamp) || matching[0];
  }
  function fillProgress(card, b, r) {
    const pick = (s) => card.querySelector(s);
    pick('.summary').onclick = () => jump(b, r);
    setTip(
      pick('.summary'),
      (r.stamp ? '继续播放' : '从头播放') + ' P' + r.p + ' · ' + r.part + ' · ' + clock(r.sec) +
        (r.stamp ? ' · 上次观看 ' + r.stamp : ''),
    );
    pick('.duration').textContent = r.stamp ? clock(r.sec) + ' / ' + clock(r.len) : '未看 · ' + clock(r.len);
    pick('.fill').style.width = progress(r);
    pick('time').textContent = series ? String(r.stamp || '').replace(new Date().getFullYear() + '-', '') : '';
  }
  function overview(hits) {
    // Input is in last-played order. Keep the first matching episode as the resume target.
    const totals = new Map(),
      groups = new Map(),
      result = [];
    for (const b of rows)
      if (inScope(b) && b.seriesKey) totals.set(b.seriesKey, (totals.get(b.seriesKey) || 0) + 1);
    for (const x of hits) {
      const id = x.b.seriesKey;
      if (!id) {
        result.push(x);
        continue;
      }
      if (!groups.has(id)) {
        const item = { ...x, id, total: totals.get(id), hits: 0 };
        groups.set(id, item);
        result.push(item);
      }
      groups.get(id).hits++;
    }
    return result;
  }
  function overviewParts(b, r) {
    const game = b.game === '其他' ? '' : b.game;
    const type = b.seriesKey ? '开图主线' : r?.overviewType ?? (b.kind === '其他' ? '' : b.kind);
    return [game, b.version, type || (!game ? b.name : '')];
  }
  function fillHeading(card, b, r) {
    const parts = series ? ['', '', b.episodeTitle] : overviewParts(b, r);
    const title = card.querySelector('.headline');
    ['.game', '.version', '.heading'].forEach((selector, i) => {
      const part = title.querySelector(selector);
      part.hidden = !parts[i];
      part.textContent = parts[i] || '';
    });
    let by = card.querySelector('.by');
    if (!by) {
      by = document.createElement('span');
      by.className = 'by trim';
      card.querySelector('.routeTitle').after(by);
    }
    by.textContent = b.creator === '你的影月月' ? '影月月' : b.creator || '';
    by.hidden = !b.creator;
    by.title = b.creator ? b.creator + ' · UID ' + b.owner : '';
    return [...parts, b.creator].filter(Boolean).join(' ');
  }
  function fillSeries(card, x) {
    const { b, m, total, hits } = x,
      r = resumePage(b, m),
      pick = (s) => card.querySelector(s);
    const label = fillHeading(card, b, r);
    pick('.actions span').textContent =
      hits === total
        ? (completedView ? '已完成 ' : '已收录 ') + total + ' 集'
        : '匹配 ' + hits + ' / ' + total + ' 集';
    pick('.finish').hidden = hits !== total;
    if (hits === total) updateCompletionButton(pick('.finish'), x.id, total);
    pick('.tag').textContent = hits < total ? '匹配' : r.stamp ? '续看' : '播放';
    pick('.routeTitle').textContent = b.episodeTitle + (b.pages.length > 1 ? ' · P' + r.p : '');
    pick('.headline').onclick = pick('.go').onclick = () => openSeries(x);
    setTip(
      pick('.headline'),
      label + '，查看' + (completedView ? '已完成' : '已收录') + '的 ' + total + ' 集',
    );
    setTip(pick('.go'), '按章节查看、收藏和管理各集');
    fillProgress(card, b, r);
  }
  function fillCard(card, b, matching) {
    const r = resumePage(b, matching);
    const pick = (s) => card.querySelector(s);
    const labelText = fillHeading(card, b, r);
    const title = pick('.headline');
    title.title = b.title;
    title.setAttribute('aria-label', labelText + '，' + (b.alias || r.overviewDetail || b.name) + '，查看分 P');
    const show = () => showPage(b.bv, r.cid, matching.length !== b.pages.length);
    title.onclick = show;
    pick('.go').onclick = show;
    const mark = pick('.mark');
    mark.classList.toggle('on', !!b.fav);
    mark.setAttribute('aria-pressed', String(b.fav));
    setTip(mark, b.fav ? '取消收藏' : '收藏攻略');
    updateCompletionButton(pick('.finish'), b.bv);
    const desc = pick('.details');
    const info = series
      ? [b.bv === now?.bv ? '当前播放' : '', kinds(b).includes('世界任务') ? '世界任务' : '']
          .filter(Boolean)
          .join(' · ')
      : '';
    const tagKey = [b.folder, info].join('\n');
    if (desc.dataset.info !== tagKey) {
      desc.dataset.info = tagKey;
      desc.replaceChildren();
      if (b.folder) {
        const f = document.createElement('span');
        f.className = 'folder';
        f.innerHTML = icon('folder') + '<span class="trim"></span>';
        f.lastElementChild.textContent = b.folder;
        f.title = b.folder;
        desc.append(f);
      }
      if (info) {
        const sub = document.createElement('span');
        sub.className = 'trim';
        sub.textContent = info;
        sub.title = info;
        desc.append(sub);
      }
    }
    pick('.tag').textContent = 'P' + r.p;
    const detailText = series ? r.caption || r.label?.text || r.part : r.overviewDetail;
    pick('.routeTitle').textContent = detailText || (labelText === b.name ? '' : b.name);
    pick('.routeTitle').title = [b.area, r.part, r.stamp].filter(Boolean).join(' · ');
    fillProgress(card, b, r);
    const go = pick('.go');
    const label =
      matching.length !== b.pages.length
        ? matching.length + ' 个匹配'
        : b.indexed && b.pages.length > 1
          ? '选集 ' + b.pages.length
          : '详情';
    if (go.dataset.label !== label) {
      go.dataset.label = label;
      go.innerHTML = icon('arrow');
      go.prepend(label);
    }
    setTip(go, b.indexed ? '查看所有分 P' : '查看已记录的分 P');
  }
  function makeRoute(cid) {
    const wrap = document.createElement('div');
    wrap.className = 'routeBox';
    wrap.dataset.id = cid;
    wrap.innerHTML =
      '<button class="routeBtn"><span class="tag"></span><div class="body"><b class="trim"></b><small class="trim"></small><div class="meta"><span class="track"><i class="fill"></i></span><span class="duration"></span><time></time></div></div><span class="resume">' +
      icon('play') +
      '</span></button><div class="extra"></div>';
    return wrap;
  }
  function fillRoute(card, b, r) {
    const pick = (q) => card.querySelector(q);
    pick('.tag').textContent = 'P' + r.p;
    pick('.tag').classList.toggle('seen', !!r.stamp);
    pick('b').textContent = r.caption || r.label?.text || r.part || b.name;
    pick('small').textContent = r.quest || r.label?.description || '';
    pick('small').hidden = !pick('small').textContent;
    const current = r.cid === now?.cid && b.bv === now?.bv;
    pick('.duration').textContent = r.stamp ? clock(r.sec) + ' / ' + clock(r.len) : '未看 · ' + clock(r.len);
    pick('.track').hidden = !r.stamp;
    pick('.fill').style.width = progress(r);
    pick('time').textContent = current
      ? '当前分 P'
      : String(r.stamp || '').replace(new Date().getFullYear() + '-', '');
    const go = pick('.routeBtn');
    go.onclick = () => jump(b, r);
    setTip(go, (r.stamp ? '继续播放' : '从头播放') + ' P' + r.p + ' · ' + r.part);
    const extra = pick('.extra');
    const id = String(r.anchor) + '_' + r.pinned + '_' + (r.sec > 2);
    if (extra.dataset.state !== id) {
      extra.dataset.state = id;
      extra.replaceChildren();
      if (r.anchor != null) {
        const link = mini('flat saved', 'pin', '跳转到定位点', () => jump(b, r, 'anchor'));
        link.append((r.pinned ? '定位点 ' : '上次位置 ') + clock(r.anchor));
        extra.append(link);
      }
      if (r.sec > 2) {
        const start = mini('flat', 'rewind', '从头播放', () => jump(b, r, 'begin'));
        start.append('从头播放');
        extra.append(start);
      }
      extra.hidden = !extra.children.length;
    }
  }
  function draw() {
    if (panel.hidden || !dirty || !preferences.hidden) return;
    const local = scope();
    if (detail && !local.some((b) => b.bv === detail)) {
      input.value = homeQuery;
      detail = '';
      el('#clear').hidden = !input.value;
    }
    if (series && !local.some((b) => b.seriesKey === series.key)) {
      input.value = series.query;
      series = null;
      detail = '';
      el('#clear').hidden = !input.value;
    }
    if (editing && !local.some((b) => b.bv === editing)) editing = '';
    const book = byId(detail);
    const editMode = !!editing;
    el('#back').hidden = !detail && !series && !editMode && !completedView;
    el('#head strong').textContent = editMode
      ? '编辑攻略'
      : book
        ? book.name
        : series
          ? series.title
          : completedView
            ? '已完成'
            : '原神攻略遥控器';
    el('#head strong').title = book?.title || '';
    el('#save').hidden = home || editMode;
    const completed = el('#completed'),
      totalDone = rows.filter((b) => b.completed).length;
    completed.hidden = editMode || !!detail || !!series || completedView;
    completed.querySelector('b').textContent = totalDone || '';
    setTip(completed, '查看已完成的攻略 · ' + totalDone + ' 份');
    const groupBtn = el('#finishGroup');
    groupBtn.hidden = editMode || (!detail && !series) || (!!series && !detail && !!input.value);
    if (!groupBtn.hidden)
      updateCompletionButton(
        groupBtn,
        detail || series.key,
        detail ? 0 : local.filter((b) => b.seriesKey === series.key).length,
      );
    el('#now').hidden = editMode || !!detail || !!series || completedView || !now;
    el('#activeDone').hidden = !byId(now?.bv)?.completed;
    el('#tools').hidden = el('.label').hidden = list.hidden = editMode;
    el('#favorite').hidden = el('#filter').hidden = !!detail || !!series;
    el('#editForm').hidden = !editMode;
    if (editMode) {
      dirty = false;
      return;
    }
    input.placeholder = book
      ? '输入路线、P3、#12 或神瞳10'
      : series
        ? '在本版本内搜任务、章节或分 P'
        : completedView
          ? '搜索已完成的攻略'
          : '搜攻略、区域、P 序号或神瞳编号';
    const hits = [];
    for (const b of rows) {
      const m = matches(b);
      if (m.length) hits.push({ b, m });
    }
    if (completedView && !book && !series) hits.sort((x, y) => y.b.completedAt - x.b.completedAt);
    const byVersion = !book && !series && filters.kind === '开图主线';
    const items = book ? hits[0]?.m || [] : series ? hits : overview(hits);
    if (byVersion) items.sort((x, y) => y.b.versionOrder - x.b.versionOrder);
    if (series && !book)
      items.sort((x, y) => x.b.chapterOrder - y.b.chapterOrder || x.b.partOrder - y.b.partOrder);
    const selected = [
      ...Object.entries(filters)
        .filter(([, value]) => value)
        .map(([k, value]) => fieldLabel(k, value)),
      onlyStar ? '收藏' : '',
    ].filter(Boolean);
    el('#filter').classList.toggle('active', Object.values(filters).some(Boolean));
    el('#count').textContent = book
      ? input.value
        ? '匹配 ' + items.length + ' 个分 P'
        : book.indexed
          ? '已记录 ' + book.count + ' / ' + book.pages.length + ' 个分 P'
          : '已记录 ' + book.count + ' 个分 P'
      : series
        ? (input.value ? '匹配 ' : completedView ? '已完成 ' : '已收录 ') + items.length + ' 集'
        : (byVersion
            ? '按版本'
            : input.value
              ? '搜索结果'
              : onlyStar
                ? '我的收藏'
                : completedView
                  ? '最近完成'
                  : '最近观看') +
          ' · ' +
          items.length;
    el('#applied').textContent = book
      ? book.indexed
        ? ''
        : '播放该视频可补全选集'
      : series
        ? '按章节排列'
        : selected.join(' · ');
    el('#reset').hidden = !!book || !!series || (!selected.length && !input.value);
    const old = new Map();
    const keyOf = (x) => (book ? x.cid : x.id || x.b.bv);
    const wanted = new Set(items.map(keyOf));
    for (const child of Array.from(list.children)) {
      if (!wanted.has(child.dataset.id)) child.remove();
      else old.set(child.dataset.id, child);
    }
    if (!items.length) {
      const empty = document.createElement('div');
      empty.id = 'empty';
      empty.innerHTML = icon(rows.length ? 'search' : 'book');
      empty.append(
        !local.length && completedView
          ? '还没有已完成的攻略。点击攻略右侧的勾即可归档。'
          : !rows.length
            ? '播放已启用 UP 主的视频后，攻略会自动出现在这里'
            : !local.length
              ? '攻略都已完成，点上方「已完成」可查看或恢复。'
              : book
                ? '没有匹配的分 P'
                : onlyStar
                  ? '暂无匹配的收藏，点击星标收藏攻略'
                  : '没有匹配的攻略，试着换个关键词或重置筛选',
      );
      list.append(empty);
    }
    items.forEach((x, i) => {
      const id = keyOf(x);
      const node = old.get(id) || (book ? makeRoute(id) : makeCard(id, !!x.id));
      if (list.children[i] !== node) list.insertBefore(node, list.children[i] || null);
      if (book) fillRoute(node, book, x);
      else if (x.id) fillSeries(node, x);
      else fillCard(node, x.b, x.m);
    });
    const view = [completedView, series?.key, detail, onlyStar, ...Object.values(filters)].join('|');
    if (lastView && lastView !== view)
      subtle(list, [
        { opacity: 0.66, transform: 'translateY(4px)' },
        { opacity: 1, transform: 'translateY(0)' },
      ]);
    lastView = view;
    dirty = false;
  }
  function receive(data) {
    if (!data) return;
    let previous = data.reset ? new Map() : new Map(rows.map((b) => [b.bv, b]));
    const adjusted =
      !panel.hidden &&
      !data.reset &&
      data.list?.some((b) => previous.has(b.bv) && !!previous.get(b.bv).completed !== !!b.completed);
    const prior = adjusted
      ? new Map(Array.from(list.children, (n) => [n.dataset.id, n.getBoundingClientRect().top]))
      : null;
    for (const b of data.list || []) previous.set(b.bv, b);
    rows = data.order.map((bv) => previous.get(bv)).filter(Boolean);
    dirty = true;
    const filterKey = JSON.stringify(rows.map((b) => [b.game, kinds(b), b.version, b.folder, !!b.completed]));
    if (filterKey !== el('#filters').dataset.key) {
      el('#filters').dataset.key = filterKey;
      refreshFilters();
    }
    draw();
    if (prior) {
      for (const n of list.children) {
        const pos = prior.get(n.dataset.id);
        if (pos == null)
          subtle(
            n,
            [
              { transform: 'translateY(4px)', opacity: 0.35 },
              { transform: 'translateY(0)', opacity: 1 },
            ],
            165,
          );
        else {
          const delta = Math.max(-12, Math.min(12, pos - n.getBoundingClientRect().top));
          if (Math.abs(delta) > 1)
            subtle(n, [{ transform: 'translateY(' + delta + 'px)' }, { transform: 'translateY(0)' }], 155);
        }
      }
      subtle(
        el('#completed'),
        [{ transform: 'scale(.97)' }, { transform: 'scale(1.035)' }, { transform: 'scale(1)' }],
        195,
      );
    }
  }
  el('#back').onclick = back;
  el('#completed').onclick = () => changeScope(true);
  el('#filter').onclick = () => showFilters(el('#filters').hidden);
  el('#favorite').onclick = () => {
    onlyStar = !onlyStar;
    setFavorite();
    redraw(true);
  };
  el('#reset').onclick = reset;
  el('#commit').onclick = apply;
  el('#restoreName').onclick = () => {
    el('#alias').value = '';
    el('#alias').focus();
  };
  setFavorite();
  function getRoutes() {
    if (!now?.visible) return null;
    const a = document
      .querySelector('#app')
      ?.__vue_app__?.config?.globalProperties?.$pinia?._s?.get('usePlayerStore')?.videoData?.View;
    if (!a || !supported(a.owner?.mid) || a.bvid !== now.bv || !Array.isArray(a.pages))
      return null;
    const stamp =
      now.bv + '_' + a.pages.length + '_' + a.pages[0]?.cid + '_' + a.pages[a.pages.length - 1]?.cid;
    if (lastRoutes === stamp && Date.now() - lastRoutesAt < 90000) return null;
    lastRoutes = stamp;
    lastRoutesAt = Date.now();
    return a.pages
      .slice(0, 5000)
      .map((p) => ({
        cid: String(p.cid),
        part: String(p.part || ''),
        p: Number(p.page),
        len: Number(p.duration),
      }));
  }
  const poke = () => {
    touch = Date.now();
    host.classList.remove('hiddenbar');
  };
  function closeMini() {
    if (pop.hidden) return;
    pop.hidden = true;
    el('#popNote').hidden = true;
    el('#mini').setAttribute('aria-expanded', 'false');
    syncDrag();
    poke();
  }
  function dismiss() {
    closeMini();
    if (panel.hidden) return;
    panel.hidden = true;
    syncDrag();
    if (!preferences.hidden) showPreferences(false);
    live.setAttribute('aria-expanded', 'false');
    editing = '';
    el('#filters').hidden = true;
    el('#filter').setAttribute('aria-pressed', 'false');
    el('#msg').textContent = '';
    if (detail) {
      detail = '';
      input.value = homeQuery;
      el('#clear').hidden = !input.value;
    }
    if (series) {
      input.value = series.query;
      series = null;
      el('#clear').hidden = !input.value;
    }
    if (completedView) changeScope(false);
    root.activeElement?.blur();
    poke();
  }
  function position() {
    if (!pop.hidden) {
      const trigger = el('#mini'), anchor = (trigger.offsetWidth ? trigger : live).getBoundingClientRect();
      const top = Math.max(6, Math.round(anchor.bottom + 9));
      pop.style.top = top + 'px';
      pop.style.maxHeight = Math.max(100, innerHeight - top - 10) + 'px';
      pop.style.right = Math.max(10, Math.min(innerWidth - pop.offsetWidth - 10, Math.round(innerWidth - anchor.right))) + 'px';
    }
    if (panel.hidden) return;
    const bar = el('#bar').getBoundingClientRect();
    panel.style.top = Math.round(Math.max(0, bar.bottom + 10)) + 'px';
    panel.style.right =
      Math.round(Math.max(10, Math.min(innerWidth - panel.offsetWidth - 10, innerWidth - bar.right + 3))) +
      'px';
  }
  live.onclick = () => {
    closeMini();
    if (!panel.hidden) {
      dismiss();
      return;
    }
    poke();
    panel.hidden = false;
    syncDrag();
    live.setAttribute('aria-expanded', 'true');
    dirty = true;
    draw();
    position();
    input.focus({ preventScroll: true });
  };
  el('#close').onclick = dismiss;
  input.oninput = () => {
    el('#clear').hidden = !input.value;
    dirty = true;
    draw();
    list.scrollTop = 0;
  };
  el('#clear').onclick = () => {
    input.value = '';
    input.oninput();
    input.focus();
  };
  el('#main').onclick = el('#one').onclick = () => {
    queue('main');
    dismiss();
  };
  el('#second').onclick = el('#two').onclick = () => {
    queue('second');
    dismiss();
  };
  const changeMini = id => queue('overlay', id, prefs?.simulateSingle ? { key: 'simulation' } : {});
  el('#popToggle').onclick = () => el('#miniToggle').click();
  el('#popStop').onclick = () => el('#stopSimulation').click();
  el('#popNative').onclick = () => el('#nativeMini').click();
  el('#popEnable').onclick = () => {
    const owner = manager.currentCreator();
    if (!owner || owner.uid !== pop.dataset.owner || supported(owner.uid) || !miniSettings?.enabled) {
      miniStatus();
      return notify('视频已变化，请核对当前 UP 主');
    }
    queue('support', 'addCreator', { key: owner.uid, label: owner.name });
  };
  for (const [id,key] of [['popCorner','corner'],['popSize','size']])
    el('#' + id).querySelectorAll('button').forEach((b,i) => { b.onclick = () => changeMini(key + i); });
  el('#tinyMini').onclick = el('#mini').onclick = () => {
    miniStatus();
    if (miniSettings && prefs?.separateMini) {
      if (!pop.hidden) return closeMini();
      if (!panel.hidden) dismiss();
      pop.hidden = false;
      el('#mini').setAttribute('aria-expanded','true');
      poke();
      syncDrag();
      position();
      pop.scrollTop = 0;
      el('#popToggle').focus({preventScroll:true});
      return;
    }
    if (nativeButton || (miniSettings?.enabled && blockedCreator)) {
      if (panel.hidden) live.click();
      else if (!preferences.hidden) showPreferences(false);
      else dismiss();
    } else el('#miniToggle').click();
  };
  el('#miniToggle').onclick = () => {
    if (miniSettings) changeMini(miniSettings.enabled ? 'off' : 'on');
  };
  el('#miniCorner').onchange = (e) => changeMini('corner' + e.target.selectedIndex);
  el('#miniSize').onchange = (e) => changeMini('size' + e.target.selectedIndex);
  el('#save').onclick = () => queue('save');
  // Electron consumes pointer events in its native drag region. Release only
  // the title bar while the panel is open, restoring existing inline rules.
  let dragArea = null, nativeButton = null;
  const overrides = new Map();
  function override(node, property, value) {
    if (!node) return;
    const css = node.style;
    if (value) {
      overrides.set(node, [css.getPropertyValue(property), css.getPropertyPriority(property), value]);
      css.setProperty(property, value, 'important');
    } else {
      const original = overrides.get(node);
      if (original && css.getPropertyValue(property) === original[2]) css.setProperty(property, original[0], original[1]);
      overrides.delete(node);
    }
  }
  function syncDrag() {
    const next = (panel.hidden && pop.hidden) || disposed || !host.isConnected ? null :
      document.querySelector(home ? '.app_header .app_header--dragbar' : '.app_player--header');
    if (next === dragArea) return;
    override(dragArea, '-webkit-app-region', null);
    dragArea = next;
    override(dragArea, '-webkit-app-region', 'no-drag');
  }
  function findNative() {
    const button = document.querySelector('.app_player--header-right .app_player--header-icon[title^="小窗模式"]');
    return button?.querySelector('svg.icon-mini') ? button : null;
  }
  function mergeNative(button) {
    if (button === nativeButton) return;
    override(nativeButton, 'display', null);
    nativeButton = button;
    override(nativeButton, 'display', 'none');
    el('#popNative').hidden = el('#nativeMini').hidden = !button;
  }
  el('#nativeMini').onclick = () => {
    if (!nativeButton || findNative() !== nativeButton) return layout();
    const original = nativeButton;
    dismiss();
    mergeNative(null);
    original.click();
  };
  const outside = (e) => {
    if ((!panel.hidden || !pop.hidden) && !e.composedPath().includes(host)) dismiss();
  };
  const escape = (e) => {
    if (!pop.hidden && e.key === 'Escape') {
      e.preventDefault();
      e.stopImmediatePropagation();
      closeMini();
      (el('#mini').offsetWidth ? el('#mini') : live).focus({preventScroll:true});
      return;
    }
    if (panel.hidden) return;
    const ours = e.composedPath().includes(host);
    if (e.key === 'Escape') {
      e.preventDefault();
      e.stopImmediatePropagation();
      back();
      return;
    }
    if (!ours || !preferences.hidden) return;
    if (e.key === 'Enter' && !e.isComposing) {
      if (root.activeElement === input) {
        e.preventDefault();
        el(detail ? '.routeBtn' : '.summary')?.click();
      } else if (editing && root.activeElement?.tagName === 'INPUT') {
        e.preventDefault();
        apply();
      }
    }
    if ((e.key === 'ArrowDown' || e.key === 'ArrowUp') && !editing && !e.isComposing) {
      const a = [...root.querySelectorAll(detail ? '.routeBtn' : '.summary')];
      const at = a.indexOf(root.activeElement);
      if (!a.length || (at < 0 && root.activeElement !== input)) return;
      e.preventDefault();
      const step = e.key === 'ArrowDown' ? 1 : -1;
      if (at + step < 0) input.focus();
      else a[Math.min(a.length - 1, at + step)].focus();
    }
  };
  for (const evt of [
    'keydown',
    'keyup',
    'keypress',
    'mousedown',
    'mouseup',
    'click',
    'dblclick',
    'wheel',
    'contextmenu',
  ])
    host.addEventListener(evt, (e) => e.stopPropagation());
  // The main window positions its search field independently of the flex header.
  // Position beside the visible field without resizing Bilibili's controls.
  function layoutHome() {
    const header = document.querySelector('.app_header');
    const search = header?.querySelector('.header_search--input');
    const tools = header?.querySelector('.app_header--right-btns, .app_header--right');
    const anchor = search?.offsetWidth ? search : tools;
    if (!header || !anchor || !anchor.offsetWidth || !document.body || document.fullscreenElement) {
      host.remove();
      return;
    }
    const box = anchor.getBoundingClientRect();
    const bar = header.getBoundingClientRect();
    if (host.parentElement !== document.body) document.body.appendChild(host);
    host.classList.toggle('dark', document.documentElement.classList.contains('bili_dark'));
    const top = Math.round(bar.top + (bar.height - 32) / 2);
    const left = Math.round(box.left - (anchor === search ? 44 : 52));
    host.style.left = left + 'px';
    host.style.top = top + 'px';
    host.hidden = left < bar.left || top < 0 || innerWidth < 340 || innerHeight < 260;
    if (host.hidden && !panel.hidden) dismiss();
    position();
  }
  function layout() {
    if (disposed) return;
    if (home) { layoutHome(); syncDrag(); return; }
    const full = document.fullscreenElement;
    const right = document.querySelector('.app_player--header-right');
    const dest = full || right;
    if (!dest) {
      closeMini();
      mergeNative(null);
      host.remove();
      syncDrag();
      return;
    }
    if (host.parentElement !== dest || (!full && dest.firstElementChild !== host)) {
      if (full) dest.appendChild(host);
      else dest.prepend(host);
    }
    host.classList.toggle('full', !!full);
    host.classList.toggle('dark', document.documentElement.classList.contains('bili_dark'));
    syncDrag();
    const native = !full && miniSettings && innerWidth >= 340 && innerHeight >= 260 ? findNative() : null;
    if (native !== nativeButton) {
      mergeNative(native);
      miniStatus();
    }
    const left = right?.parentElement?.querySelector('.app_player--header-left');
    const gap = full
      ? 1000
      : innerWidth - (left?.offsetWidth || 0) - (right.offsetWidth - host.offsetWidth) - 24;
    const small = !full && gap < (sound?.visible ? 207 : 164) - (miniSettings ? 42 : 0);
    host.classList.toggle('shortAudio', !full && gap < (el("#accessChip").hidden ? 280 : 355));
    host.classList.toggle('compact', small);
    host.classList.toggle('tinyMini', !!prefs?.separateMini && !!miniSettings && gap < 70);
    host.hidden = innerWidth < 340 || innerHeight < 260 || gap < 32;
    if (host.hidden) { closeMini(); mergeNative(null); }
    if (host.hidden && !panel.hidden) dismiss();
    host.classList.toggle(
      'hiddenbar',
      !!full && panel.hidden && pop.hidden && !host.matches(':hover') && Date.now() - touch > 2600,
    );
    position();
  }
  const fullChanged = () => {
    poke();
    layout();
  };
  const blur = () => {
    closeMini();
    if (root.activeElement) root.activeElement.blur();
    const testingSettings = prefs?.simulateSingle && !manager.visible();
    if (miniSettings?.enabled && !panel.hidden && !editing && (preferences.hidden || testingSettings)) dismiss();
  };
  window.addEventListener('blur', blur);
  document.addEventListener('pointermove', poke, true);
  document.addEventListener('pointerdown', outside, true);
  document.addEventListener('fullscreenchange', fullChanged);
  window.addEventListener('resize', layout);
  window.addEventListener('keydown', escape, true);
  const timer = setInterval(() => {
    if (Date.now() - seen > 15000) api.remove();
    else layout();
  }, 600);
  const api = {
    show(manage = false) {
      if (panel.hidden) live.click();
      if (manage) { showPreferences(true); manager.open(); }
      return true;
    },
    remove() {
      disposed = true;
      syncDrag();
      mergeNative(null);
      window.removeEventListener('blur', blur);
      clearInterval(timer);
      clearTimeout(notifyTimer);
      document.removeEventListener('pointermove', poke, true);
      document.removeEventListener('pointerdown', outside, true);
      document.removeEventListener('fullscreenchange', fullChanged);
      window.removeEventListener('resize', layout);
      window.removeEventListener('keydown', escape, true);
      host.remove();
      delete window[key];
    },
    supports: supported,
    poll(probe = false) {
      seen = Date.now();
      layout();
      now = home ? null : read();
      if (!home) miniStatus();
      const own = supported(now?.owner);
      live.classList.toggle('tracking', own);
      live.dataset.tip = own ? '原神攻略遥控器 · P' + now.p + ' · ' + clock(now.sec) : '原神攻略遥控器';
      el('#now').hidden = !own || !!detail || !!series || !!editing || completedView;
      el('#save').disabled = !own;
      el('#activeDone').hidden = !byId(now?.bv)?.completed;
      if (own) {
        const book = byId(now.bv);
        const active = book?.pages.find((r) => r.cid === now.cid);
        el('#current').textContent = book ? overviewParts(book, active).filter(Boolean).join('  ·  ') : now.title.split('/')[0];
        el('#current').title = now.title;
        el('#number').textContent = 'P' + now.p;
        el('#part').textContent = (book?.seriesKey ? book.episodeTitle : active?.overviewDetail) || active?.caption || active?.label?.text || now.part;
        el('#part').title = now.part;
        el('#time').textContent = clock(now.sec) + ' / ' + clock(now.len);
        el('#now .fill').style.width = progress(now);
      }
      draw();
      return {
        now,
        blockedCreator: !home && blockedCreator,
        viewport: home || probe ? null : viewport(),
        ended: !home && !!video()?.ended,
        seeking: !home && !!video()?.seeking,
        action: probe ? null : commands.shift(),
        routes: probe ? null : getRoutes(),
        showing: !panel.hidden || !pop.hidden,
        full: !!document.fullscreenElement,
      };
    },
    update(data, second, message, badge, undo, settings, plugin, roster) {
      if (roster) {
        authors = new Set(roster.creators.filter(c => c.enabled).map(c => c.uid));
        if (now && !supported(now.owner)) {
          now = null;
          lastRoutes = '';
          api.clearCues?.();
          el('#now').hidden = true;
        }
        manager.receive(roster);
      }
      paintAudio(badge?.audio);
      if (!home && badge !== undefined) setSound(badge);
      receive(data);
      paintSettings(plugin);
      if (!home) setMini(second, settings);
      layout();
      if (message) notify(message, undo ? 5000 : 2100, undo || '');
      return true;
    },
    seek(bv, cid, seconds) {
      if (home) return false;
      const n = read();
      if (n?.bv !== bv || n.cid !== cid || !supported(n.owner)) return false;
      const v = video();
      v.currentTime = Math.min(seconds, Math.max(0, v.duration - 0.3));
      v.play().catch(() => {});
      return true;
    },
    exitVideo() {
      if (!document.fullscreenElement) return true;
      document.exitFullscreen().catch(() => {});
      return true;
    },
  };

  if (!home) installCues(root, api);
  window[key] = api;
  layout();
  return 'ready';
})();
