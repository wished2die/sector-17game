// All transport is injected; these tests never talk to Discord or read a real webhook.
import test from 'node:test';
import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdtempSync, writeFileSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseNotes, publish, webhookEndpoint } from './discord-patchnotes.mjs';

const script = fileURLToPath(new URL('./discord-patchnotes.mjs', import.meta.url));
const hook = 'https://discord.com/api/webhooks/123456789012345678/' + 'A'.repeat(68);
const channel = '1584926162851991552', guild = '1584925868298346609';
const sample = { embeds: [{title:'Сектор 17', description:'Тестовая заметка'}], allowed_mentions:{parse:[]} };
const json = (body,status=200) => Response.json(body,{status});
const meta = (fields={}) => json({type:1, guild_id:guild, channel_id:channel, ...fields});

test('first public release is separate from the archive and keeps Russian text and commands', () => {
  const notes = '# Игра\n## Живая природа Зоны\n- В лесах встречаются олени.\n- Вызов: summon ram.\n## Старое обновление\n- Вернитесь к капоту.';
  const current = parseNotes(notes);
  assert.match(current.title, /Живая природа Зоны/);
  assert.equal(current.bullets.length, 2);
  assert.match(current.bullets.join('\n'), /summon ram/);
  assert.doesNotMatch(current.bullets.join('\n'), /капоту|болты/);
});

test('compose a dry-run push in a disposable two-commit repository', t => {
  const dir = mkdtempSync(join(tmpdir(), 'sector17-patchnotes-'));
  t.after(() => rmSync(dir,{recursive:true,force:true}));
  // A synthetic repository, without machine tokens, git credentials or a network remote.
  const env = Object.fromEntries(['PATH','Path','SystemRoot','COMSPEC','TMP','TEMP','HOME'].filter(k=>process.env[k]).map(k=>[k,process.env[k]]));
  Object.assign(env,{GIT_CONFIG_NOSYSTEM:'1', GIT_CONFIG_GLOBAL:process.platform==='win32'?'NUL':'/dev/null',
    GITHUB_EVENT_NAME:'push',GITHUB_REPOSITORY:'wished2die/sector-17game',GITHUB_REF:'refs/heads/main',GITHUB_REF_NAME:'main',GITHUB_SERVER_URL:'https://github.com'});
  const git=(...args)=>execFileSync('git',['-c','user.name=Test','-c','user.email=test@example.invalid',...args],{cwd:dir,env,encoding:'utf8'}).trim();
  git('init','--quiet','-b','main');
  writeFileSync(join(dir,'PATCHNOTES.md'),'## Старый выпуск\n- Только в архиве.\n');
  git('add','PATCHNOTES.md');git('commit','--quiet','-m','Initial notes');
  const before=git('rev-parse','HEAD');
  const lines=Array.from({length:80},(_,i)=>'- Район '+(i+1)+': ёлки и птицы 🐦; обновили оформление заброшенных домов.');
  writeFileSync(join(dir,'PATCHNOTES.md'),['# Заметки','## Новый выпуск','- В команде "ворон" используйте Tab. @everyone',...lines,'## Старый выпуск','- Только в архиве.'].join('\n'));
  git('add','PATCHNOTES.md');git('commit','--quiet','-m','Update curated notes');
  const after=git('rev-parse','HEAD');
  env.GITHUB_SHA=after;
  const event={before,after,ref:'refs/heads/main',repository:{full_name:env.GITHUB_REPOSITORY,default_branch:'main',html_url:'https://github.com/'+env.GITHUB_REPOSITORY}, commits:[{id:after,message:'Update curated notes',added:[],modified:['PATCHNOTES.md'],removed:[]}]};
  const ev=join(dir,'event.json'),out=join(dir,'payload.json');
  writeFileSync(ev,JSON.stringify(event));
  const result=spawnSync(process.execPath,[script,'compose','--event',ev,'--output',out],{cwd:dir,env,encoding:'utf8'});
  assert.equal(result.status,0,result.stderr||result.stdout);
  const payload=JSON.parse(readFileSync(out,'utf8'));
  assert.deepEqual(payload.allowed_mentions,{parse:[]});
  assert.equal(payload.embeds.length,1);
  const embed=payload.embeds[0];
  assert.match(embed.description,/ворон/);
  assert.doesNotMatch(embed.description,/Только в архиве/);
  assert.ok(embed.title.length<=256 && embed.description.length<=4096);
  assert.ok(embed.title.length+embed.description.length+(embed.footer?.text.length||0)<=6000);
});

test('ordinary channel links are not webhook endpoints', () => {
  assert.throws(()=>webhookEndpoint('https://discord.com/channels/'+guild+'/'+channel));
});

test('preflight verifies target and POST requests a receipt', async () => {
  const seen=[];
  const request = async (url,options={})=>{
    seen.push(options.method??'GET');
    if(seen.length===1)return meta();
    assert.equal(new URL(url).searchParams.get('wait'),'true');
    assert.deepEqual(JSON.parse(options.body).allowed_mentions,{parse:[]});
    return json({id:'123456789012345678',channel_id:channel});
  };
  const msg=await publish(sample,hook,request);
  assert.deepEqual(seen,['GET','POST']);
  assert.equal(msg.channel_id,channel);
  assert.equal(msg.id,'123456789012345678');
});

test('wrong channel or guild never receives a POST',async ()=>{
  for(const changed of [{channel_id:'111111111111111111'},{guild_id:'222222222222222222'}]){
    const seen=[];
    await assert.rejects(publish(sample,hook,async(_url,options={})=>{seen.push(options.method??'GET');return meta(changed);}));
    assert.deepEqual(seen,['GET']);
  }
});

test('rate limit does not duplicate a POST or disclose the hook in errors',async ()=>{
  let calls=0;
  await assert.rejects(publish(sample,hook,async()=>++calls===1?meta():json({retry_after:1.0},429)),
    err=>{assert.match(err.message,/429/); assert.ok(!err.message.includes('A'.repeat(68)));return true;});
  assert.equal(calls,2);
});

test('fleet release posts seven Unity JPEGs in one verified channel message',async ()=>{
  let calls=0;
  const receipt=await publish({...sample,gallery:'fleet-065'},hook,async(_url,options)=>{
    if(++calls===1)return meta();
    const form=options.body;
    assert.ok(form instanceof FormData);
    assert.equal(options.headers,undefined);
    const data=JSON.parse(form.get('payload_json'));
    assert.deepEqual(data.allowed_mentions,{parse:[]});
    assert.equal(data.attachments.length,7);
    for(const {id,filename} of data.attachments) {
      const file=form.get('files['+id+']');
      assert.equal(file.name,filename);
      assert.equal(file.type,'image/jpeg');
      assert.ok(file.size>50000);
    }
    return json({id:'123456789012345678',channel_id:channel,attachments:data.attachments});
  });
  assert.equal(calls,2);
  assert.equal(receipt.channel_id,channel);
});

test('missing attachments in a Discord receipt are reported without a retry',async ()=>{
  let calls=0;
  await assert.rejects(publish({...sample,gallery:'fleet-065'},hook,async()=>
    ++calls===1?meta():json({id:'123456789012345678',channel_id:channel,attachments:[]})),/семь снимков/);
  assert.equal(calls,2);
});
