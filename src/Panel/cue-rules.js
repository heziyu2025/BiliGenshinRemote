// Phrase matching is deliberately restricted to instructions, not every appearance of 怪 or 剧情.
function clean(s) {
  return String(s || '')
    .normalize('NFKC')
    .replace(/<[^>]*>|\{\\[^}]*\}/g, '')
    .replace(/\s+/g, '')
    .replace(
      /[話劇這們敵戰擊殺與過對來個會隻裡後開掉給裏續觸發]/g,
      (c) =>
        '话剧这们敌战击杀与过对来个会只里后开掉给里续触发'[
          '話劇這們敵戰擊殺與過對來個會隻裡後開掉給裏續觸發'.indexOf(c)
        ],
    )
    .replace(/BOSS/gi, '首领')
    .replace(/NPC/gi, '角色');
}
const enemy = '(?:小怪|精英怪|怪物?|敌人|魔物|首领|丘丘人|史莱姆|盗宝团|守卫)';
const area =
  '(?:这边|那边|周围|附近|这里|这里面|前面|前方|下面|旁边|里面|宝箱旁边|平台上|刷出来|出现|挡路|剩余|剩下|眼前|面前|场上)?的?';
const qty =
  '(?:这|那|所有|全部|这些|这几|那几|一|两|三|四|几|最后一|这两|这三)?(?:堆|个|波|批|群|只|组|名|部分)?';
const fight = '(?:清理|清掉|清除|清空|清|消灭|击败|打败|击杀|处理掉?|解决掉|解决|干掉|打掉|打|杀)';
const suffix =
  '(?!物?的(?:话|时候|地方|方法)|后|之前|之后|过|完|了|用|材料|路线|为主|时|环节|效率|阶段|才|速度)';
const attackFirst = new RegExp(
  fight + '(?:一下子?|一打|一清|下|一波|一批|掉)?' + area + qty + enemy + suffix,
);
const targetFirst = new RegExp(
  enemy +
    '(?:我们|来|需要|这边|过来|先|都|全部|给|它|他|其|们|直接|顺便|一起|再|把|稍微|快速|就|去|也|要|帮忙|麻烦|大家|可以){0,8}' +
    '(?:清理|清|打|杀|解决|击败|击杀|消灭|干|处理)(?:一?下|一清|一打|掉|干净|光|死|了吧|了就行|了就好|就行|即可|吧|$)',
);
const directFight = new RegExp(
  '(?:把|将)' +
    area +
    qty +
    enemy +
    '(?:都|全部|给它|给他|给|先|直接){0,4}(?:击败|击杀|消灭|清掉|清理掉|解决掉|解决|打掉|打死|杀掉|干掉)(?!了|后|之|时)',
);
const speech = [
  /(?:过|走|看|跳过|跳|点|做)(?:一下子?|下|一遍|一段|一小段|一个|一段小|个|段|这段|这个|下这段|一下这段|一下这个|一下这里的|这里的|一波|一小会儿?)?(?:小|任务|后续|接下来的)?(?:对话|剧情)(?!里|中|时|之后|以后|前|的地方|了吗|了|完)/,
  /(?:等|等待)(?:一下|下|着)?(?:这|那)?(?:个|段|边)?(?:下面|下方|底下|左下角|这里的)?(?:的)?(?:剧情|对话)(?:过完|结束|说完|播完|走完|播放完毕|走一下|$)/,
  /(?:跟|与|和|找|去找)(?!着)[\u4e00-\u9fff0-9·]{1,10}?(?:进行一下|进行|来|去|点|互动|再)?对(?:一下|下|个)?话(?!过|后|时|了|完|框|选项|之|的)/,
  /(?:点(?:击)?|进行|触发|接取|继续)(?:一个|个|这个|一下|下|这段|一段|下一个)?(?:剧情|对话)(?!会|就|时|了|完|框|选项|之|的)/,
  /(?:^|来|再|去|直接|然后|先|这边|这里|过去|上去|下来|靠近|需要|我们|大家|继续|点击|点他|点她|接着)对话(?:一下|下|一遍|一次|就行|即可|吧|啊|哦|好|$)/,
  /(?:把|将)(?:这个|这段|下方|下面|这里的)?(?:对话|剧情)(?:给它|给他|给)?(?:过|跳|点|做)(?:一?下|掉|了吧|了就行|一下就好|$)/,
];
function classify(line) {
  const txt = clean(line);
  for (const raw of txt.split(/[，,。；;！!、…\n]/)) {
    let s = raw;
    if (
      !s ||
      /[?？]|要不要|用不用|需不需要|是不是|能不能|有没有|为什么|应该已经|我之前|刚才|上次|演示|假如|例如|比如说|不知道|不能|没必要|没让/.test(
        s,
      )
    )
      continue;
    const no =
      /(?:不需要|不用|先别|不要|不必|无需|无须|别去|暂时不|不去|不打|不清|不跟|不与|不想|别急|别清|别打|别过|可以不|可以跳过这一步|不建议|先不|不对话|还没|没有|没清|没打|没去|没法|无法|已经|之前|刚刚|做过|提前做完|等会我|一会儿我|我会|有些人)/.exec(
        s,
      );
    if (no) {
      const pivot = s
        .slice(no.index + no[0].length)
        .match(/(?:但是|而是|只需要|只要|接下来|然后我们|直接去)(.{2,})$/);
      if (!pivot) continue;
      s = pivot[1];
    }
    s = s.replace(
      /^.*?(?:过完(?:这段|这个)?(?:剧情|对话)|(?:剧情|对话)(?:结束|过完|说完)|(?:清|打|杀|击败|解决)完.{0,5}(?:怪物?|敌人|首领)|(?:怪物?|敌人|首领).{0,3}(?:清|打|杀)完)(?:了)?(?:之|以)?后/,
      '',
    );
    if (
      !s ||
      /(?:清|杀|解决|击败|过)完|打完|对话(?:完|过后)|清理过|清过|打过了|打了个|清掉了|清了|过了(?:一段|个|一下)?(?:剧情|对话)|触发了|对过话|对话的时候|清怪的时候|打怪的时候|对话框|对话选项|怪不得|奇怪|别怪我|难怪|如果|要是|打怪用|打怪的地方|清怪的地方|首领的盾|怪物的盾|怪的盾|清一下怪物的|怎么打|(?:会有|会触发|会进入|会过|会自动|可能会).{0,3}(?:剧情|对话)/.test(
        s,
      )
    ) {
      if (
        !/^(?:然后|接着|我们|这里|来|再)*(?:等|等待)(?:一下|下)?(?:这|那)?(?:个|段|边)?(?:下面|下方|底下|左下角|这里的)?的?(?:剧情|对话)过完$/.test(
          s,
        )
      )
        continue;
    }
    for (const pattern of speech) {
      const match = pattern.exec(s);
      if (match) return match[0].includes('剧情') ? 2 : 1;
    }
    if (
      attackFirst.test(s) ||
      targetFirst.test(s) ||
      directFight.test(s) ||
      /(?:来|开始|先|进行)(?:一场|一下|这场|一波)?战斗(?:吧|$|就行|就好)/.test(s)
    )
      return 0;
  }
  return -1;
}
function parseRow(row, prevLine) {
  const s = clean(row.content);
  let k = classify(s);
  if (prevLine && row.from - prevLine.to < 0.55 && row.to - prevLine.from < 7.5) {
    const prefix = prevLine.text;
    if (
      /(?:不用|无需|不需要|不必|别去|没必要|不要|没有必要|千万别|不能|先别|暂时不|不用去|不要去|别急着|不需要去|不要再|已经|如果|要是)$/.test(
        prefix,
      )
    )
      k = -1;
    else if (
      k < 0 &&
      /过(?:一|一下|一下剧)?$/.test(prefix) &&
      /^(?:一下剧情|下剧情|这段剧情|情)/.test(s)
    )
      k = classify(prefix + s);
    else if (
      k < 0 &&
      /(?:把.{0,8}(?:怪物?|敌人)|(?:清理|清|过|打)(?:一下|下|一个|一波|这段)|(?:跟|和|与).{1,5}|这边有.{0,3}怪|等下方对话)$/.test(
        prefix,
      ) &&
      /^(?:清|打|击败|消灭|解决|敌人|怪|小怪|对话|剧情|过完|给他|给它|都给|进行对话)/.test(s)
    )
      k = classify(prefix + s);
  }
  return { kind: k, text: s, to: row.to, from: row.from };
}
function timeline(lines, len) {
  if (!Array.isArray(lines) || !lines.length || lines.length > 30000) return null;
  const rows = lines
    .filter(
      (x) =>
        x &&
        Number.isFinite(x.from) &&
        Number.isFinite(x.to) &&
        x.to > x.from &&
        x.from >= 0 &&
        x.to - x.from < 45 &&
        typeof x.content === 'string' &&
        x.content.length < 512,
    )
    .sort((a, b) => a.from - b.from);
  // A stale response can even have a different runtime. Never use it for another part.
  const last = rows[rows.length - 1]?.to;
  if (!last || last > len + 6 || (len > 60 && last < len * 0.64)) return null;
  const hits = [];
  let prevLine = null,
    kindLast = -1,
    atLast = -100;
  for (const row of rows) {
    prevLine = parseRow(row, prevLine);
    const k = prevLine.kind;
    if (k < 0 || row.to >= len - 0.1) continue;
    if (k !== kindLast || row.to - atLast > 7.5) hits.push({ at: row.to, kind: k });
    kindLast = k;
    atLast = row.to;
  }
  return hits;
}
