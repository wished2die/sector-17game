// Discord release announcements for the public Sector 17 repository. No dependencies.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import { pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';

const GUILD = '1584925868298346609', CHANNEL = '1584926162851991552';
const REPO = 'wished2die/sector-17game';
const SHA = /^[a-f0-9]{40}$/;
const fleetRelease = '0.65 · Автопарк крупным планом';
const fleet = 'Buggy_2Mod Pickup_3Mod Sedan_Scrap Armored_RaidCar HeavyTruck_6x6 Camper_Van Muscle_Interceptor'.split(' ');
const captions = ['Багги','Пикап','Седан','Броневик','Цистерна 6×6','Кемпер','Перехватчик'];
function withFleetPhotos(body) {
  // Fixed paths only. Neither push metadata nor the composed message can supply filenames.
  const form = new FormData();
  let total = 0;
  body.attachments = fleet.map((name,id)=>{
    const filename = 'Rust_'+name+'.jpg';
    const bytes = fs.readFileSync(new URL('../Docs/Fleet/Discord/'+filename,import.meta.url));
    total += bytes.length;
    if (total > 9*1024*1024 || bytes.readUInt16BE(0)!==0xffd8 || bytes.readUInt16BE(bytes.length-2)!==0xffd9)
      throw new Error('Проверьте размер и формат семи снимков автопарка.');
    form.append('files['+id+']',new Blob([bytes],{type:'image/jpeg'}),filename);
    return {id,filename,description:captions[id]+' · Unity HDRP'};
  });
  form.append('payload_json',JSON.stringify(body));
  return form;
}

const GAME = ['Assets', 'Packages', 'ProjectSettings'];
const zero = /^0{40}$/;
const charLimit = (s, n) => s.length <= n ? s : s.slice(0, n - 1).replace(/[\uD800-\uDBFF]$/u, '') + '…';
function git(...args) {
  try {
    return execFileSync('git', args, {encoding:'utf8', stdio:['pipe','pipe','pipe'], timeout:20000, maxBuffer:16*1024*1024});
  } catch {
    throw new Error('Не удалось сверить историю Git. Проверьте ветку, ревизию и наличие полной истории.');
  }
}

// Discord must never expand user mentions, arbitrary links or credentials from commit messages.
export function sanitize(value) {
  return String(value ?? '').normalize('NFKC').slice(0, 10000)
    .replace(/[\u0000-\u001f\u007f-\u009f\u200b-\u200f\u202a-\u202e\u2060-\u206f\ufeff]+/gu, ' ')
    .replace(/\[([^\]\n]{0,300})\]\([^\s)]*\)/gu, '$1')
    .replace(/\b[a-z][a-z0-9+.-]*:\/\/[^\s<>]+/giu, '')
    .replace(/(?:[\p{L}\d_+.-]+@)?(?:[\p{L}\d-]+\.)+[\p{L}]{2,}(?::[0-9]+)?(?:[/?#][^\s<>]*)?/giu, '')
    .replace(/(?:\/api(?:\/v[0-9]+)?\/webhooks\/)[^\s<>]+/giu, '')
    .replace(/\b(?:github_pat_[\w]+|gh[pousr]_[\w]+|[A-Za-z0-9_-]{35,})\b/gu,'[скрыто]')
    .replace(/<[@#:/][^>]*>/gu, '')
    .replace(/[@<>*_~\x60\\[\]|]/gu,'')
    .replace(/\s+/gu, ' ').trim();
}

export function parseNotes(text) {
  let title = '', found = false;
  const bullets = [];
  for (const raw of String(text ?? '').split(/\r?\n/u)) {
    const line = raw.trim();
    if (/^##\s+\S/u.test(line)) {
      if (found) break;
      found = true; title = sanitize(line.replace(/^##\s+/u,'')); continue;
    }
    if (found && /^[-*]\s+\S/u.test(line)) {
      const note = sanitize(line.replace(/^[-*]\s+/u, ''));
      if (note && !bullets.includes(note)) bullets.push(note);
    }
  }
  return {title,bullets};
}

function notesAt(sha) {
  if (!sha || !git('ls-tree','--name-only',sha,'--','PATCHNOTES.md').trim()) return null;
  return parseNotes(git('show',sha+':PATCHNOTES.md'));
}
function gamePaths(paths) {
  return paths.filter(path => GAME.some(dir => path.startsWith(dir+'/')));
}
function changesSummary(paths) {
  const groups = [
    [/^Assets\/.*\.cs$/iu,'игровой код'],
    [/^Assets\/.*\.(unity|prefab)$/iu,'сцены и игровые объекты'],
    [/^Assets\/.*\.(fbx|obj|blend|png|tga|jpg|mat|shader|asset|wav|mp3|ogg)$/iu,'игровые ресурсы'],
    [/^Packages\//u,'зависимости проекта'],
    [/^ProjectSettings\//u,'настройки игры']
  ];
  const labels = groups.filter(([pattern]) => paths.some(path => pattern.test(path))).map(([,label]) => label);
  return labels.length ? 'Затронуты: '+labels.join(', ')+'.' : 'Обновлены файлы игрового проекта.';
}

export function compose(event, eventName, expectedSha) {
  if (!['push','workflow_dispatch'].includes(eventName)) throw new Error('Неизвестный тип события GitHub.');
  const manual = eventName === 'workflow_dispatch';
  if (!manual && (event.ref !== 'refs/heads/main' || event.deleted || event.forced)) return {skip:'Необычное обновление ветки: публикация только вручную.'};
  const head = git('rev-parse','--verify','HEAD').trim();
  if (!SHA.test(head) || (expectedSha && expectedSha !== head) || (!manual && event.after !== head)) throw new Error('HEAD не совпадает с ревизией события.');
  let base;
  if (manual) {
    base = git('rev-list','--parents','-1',head).trim().split(/\s+/u)[1] || null;
  } else {
    if (!SHA.test(event.before ?? '')) throw new Error('Некорректная исходная ревизия.');
    base = zero.test(event.before) ? null : event.before;
  }
  if (base) git('merge-base','--is-ancestor',base,head);
  const paths = (base ? git('diff','--no-ext-diff','--no-renames','--name-only','-z',base,head,'--',...GAME,'PATCHNOTES.md') :
                        git('ls-tree','-r','--name-only','-z',head,'--',...GAME,'PATCHNOTES.md')).split('\0').filter(Boolean);
  const game = gamePaths(paths);
  const current = notesAt(head);
  const curated = current?.bullets.length && (manual || (paths.includes('PATCHNOTES.md') && JSON.stringify(current)!==JSON.stringify(notesAt(base))));
  let title = 'Обновление игры', bullets = [];
  if (curated) {
    title = current.title || title;
    bullets = current.bullets;
  } else if (game.length) {
    const range = base ? base+'..'+head : head;
    const subjects = git('log','--no-merges','-12','--format=%s',range,'--',...GAME).trim().split(/\r?\n/u);
    bullets = Array.from(new Set(subjects.map(sanitize).filter(s=>s && !/^(?:fix|update|wip|changes|исправление|обновление)[.! ]*$/iu.test(s))));
    bullets.push(changesSummary(game));
  } else {
    return {skip:'В сборке нет новых заметок или изменений файлов игры.'};
  }
  const lines = [...new Set(bullets)].slice(0,8).map(s=>'• '+charLimit(s,205));
  if (bullets.length > 8) lines.push('Остальные изменения доступны по ссылке на ревизию.');
  const gallery = curated && title===fleetRelease ? 'fleet-065' : undefined;
  return {gallery,allowed_mentions:{parse:[]}, embeds:[{title:charLimit('Сектор 17 · '+title,200), description:lines.join('\n\n'), color:0x66886e,
    ...(gallery ? {fields:[{name:'Салоны и кузова',value:'[Все 14 кадров Unity](https://github.com/'+REPO+'/tree/'+head+'/Docs/Fleet)'}]} : {}),
    url:'https://github.com/'+REPO+'/commit/'+head, footer:{text:'main · '+head.slice(0,8)}}]};
}

export function webhookEndpoint(raw) {
  if (!/^https:\/\/discord\.com\/api\/(?:v[0-9]{1,2}\/)?webhooks\/([0-9]{17,20})\/([A-Za-z0-9_-]{30,256})$/u.test(raw ?? '')) {
    throw new Error('Секрет Discord должен содержать HTTPS URL входящего вебхука discord.com без параметров.');
  }
  return raw;
}
async function requestJson(request, url, method, data) {
  let result;
  try {
    result = await request(url, {method, redirect:'error', signal:AbortSignal.timeout(data instanceof FormData ? 60000 : 15000),
      ...(data instanceof FormData ? {body:data} : data ? {headers:{'Content-Type':'application/json'},body:JSON.stringify(data)} : {})});
  } catch {
    throw new Error('Сеть Discord недоступна или превышен таймаут. Перед повтором проверьте канал.');
  }
  if (!result.ok) throw new Error('Discord вернул HTTP '+Number(result.status)+'. Проверьте настройки вебхука и канал.');
  try { return await result.json(); }
  catch { throw new Error('Discord вернул неожиданный ответ. Перед повтором проверьте канал.'); }
}

export async function publish(payload, raw, request=fetch) {
  const url = webhookEndpoint(raw);
  if (!payload || payload.embeds?.length !== 1 || typeof payload.embeds[0].description !== 'string') throw new Error('Отсутствует сформированный текст патчноута.');
  const info = await requestJson(request, url, 'GET');
  if (info.guild_id !== GUILD || info.channel_id !== CHANNEL || info.type !== 1) throw new Error('Вебхук не принадлежит нужному серверу и каналу Discord или не является входящим. Публикация отменена.');
  const body = {embeds:payload.embeds,allowed_mentions:{parse:[]}};
  const message = await requestJson(request,url+'?wait=true','POST',payload.gallery==='fleet-065' ? withFleetPhotos(body) : body);
  if (!/^[0-9]{17,20}$/u.test(message?.id ?? '') || message.channel_id !== CHANNEL) throw new Error('Ответ Discord не подтвердил нужный канал. Перед повтором проверьте канал.');
  if (body.attachments && !body.attachments.every(a=>message.attachments?.some(b=>b.filename===a.filename)))
    throw new Error('Discord не подтвердил все семь снимков. Проверьте сообщение перед повтором.');
  return {id:message.id,channel_id:message.channel_id};
}

async function main() {
  const [mode,...args] = process.argv.slice(2);
  const {values} = parseArgs({args, options:{event:{type:'string'},output:{type:'string'},input:{type:'string'}}});
  if (mode === 'compose') {
    const event = JSON.parse(fs.readFileSync(values.event,'utf8').replace(/^\uFEFF/u,''));
    const payload = compose(event, process.env.GITHUB_EVENT_NAME || (event.after ? 'push' : 'workflow_dispatch'), process.env.GITHUB_SHA);
    fs.writeFileSync(values.output, JSON.stringify(payload,null,2)+'\n', {encoding:'utf8',mode:0o600});
    if (payload.skip) console.log('Пропуск: '+payload.skip);
    else console.log('Предпросмотр: '+payload.embeds[0].title+'\n'+payload.embeds[0].description);
  } else if (mode === 'publish') {
    const payload = JSON.parse(fs.readFileSync(values.input,'utf8'));
    if (payload.skip) {console.log('Публикация не требуется.'); return;}
    if (payload.gallery && !process.env.DISCORD_PATCHNOTES_WEBHOOK) throw new Error('Для отправки снимков требуется секрет вебхука.');
    if (!process.env.DISCORD_PATCHNOTES_WEBHOOK) {console.log('Публикация выключена: секрет DISCORD_PATCHNOTES_WEBHOOK не настроен.'); return;}
    if (Number(process.env.GITHUB_RUN_ATTEMPT || 1)>1) {console.log('Повтор запуска не публикуется. После проверки канала доступен отдельный ручной запуск.'); return;}
    const message = await publish(payload,process.env.DISCORD_PATCHNOTES_WEBHOOK);
    const link='https://discord.com/channels/'+GUILD+'/'+CHANNEL+'/'+message.id;
    console.log('Опубликовано: '+link);
    if(process.env.GITHUB_STEP_SUMMARY) fs.appendFileSync(process.env.GITHUB_STEP_SUMMARY,
      '[Открыть патчноут'+(payload.gallery?' и семь снимков Unity':'')+' в Discord]('+link+')\n');
  } else throw new Error('Ожидалась команда compose или publish.');
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main().catch(error=>{console.error('Не выполнено: '+error.message);process.exitCode=1;});
}
