// does what AMS2 Content Manager does to the game's folder and checks that the program explains it and leaves the files alone
import {spawn} from 'node:child_process';import fs from 'node:fs';import path from 'node:path';import crypto from 'node:crypto';
const [exe,game,data]=process.argv.slice(2),port=8798,U='http://localhost:'+port,F=path.join(game,'Pakfiles/PHYSICSPERSISTENT.bff'),O=F+'.orig',B=path.join(game,'UserData/OficinaAMS2');let ok=0,bad=0;const t=(n,c,x='')=>{c?ok++:bad++;console.log(c?'ok    ':'FAILED',n,c?'':x)};
const md=f=>fs.existsSync(f)?crypto.createHash('md5').update(fs.readFileSync(f)).digest('hex'):null,wait=ms=>new Promise(r=>setTimeout(r,ms));
let proc,S;const start=async n=>{proc=spawn(exe,['--game',path.resolve(game),'--data',path.resolve(data),'--port',String(port),'--no-window','--ignore-running-game'],{stdio:'ignore'});for(let i=0;i<n;i++){await wait(250);try{S=(await(await fetch(U+'/')).text()).match(/S='([0-9a-f]+)'/)[1];return true}catch{}}return false},stop=async()=>{proc.kill();await wait(800)};
const api=async(u,d)=>{const r=await fetch(U+u,{method:d?'POST':'GET',headers:{'X-Workshop':S},body:d?JSON.stringify(d):undefined}),j=await r.json();return r.ok?j:{error:j.error}},active=e=>e.cars?.filter(c=>c.inGame).length;
const clean=md(F);t('starts with every file in place',await start(60));const car=(await api('/api/cars')).find(b=>b.name==='Chevrolet Chevette');
fs.renameSync(F,O);let e=await api('/api/state');t('mods: explains',/^Car mods are installed/.test(e.error||''),JSON.stringify(e).slice(0,200));console.log(e.error);e=await api('/api/uninstallall',{});t('mods: refuses to change the game',/^Car mods/.test(e.error||'')&&!fs.existsSync(F));fs.renameSync(O,F);
fs.renameSync(F,data+'-aside');e=await api('/api/state');t('missing: explains',/^A file is missing.*PHYSICSPERSISTENT/.test(e.error||''),JSON.stringify(e).slice(0,200));console.log(e.error);fs.renameSync(data+'-aside',F);
e=await api('/api/state');t('works again when the file is back',active(e)===0,e.error);
e=await api('/api/save',{car:{id:'',name:'T grip',baseCar:car.fileName,mode:'original',carClass:'',power:100,kg:car.kg,cg:car.cg,rear:car.rear,drag:car.drag,grip:150},install:true});const changed=md(F);t('grip active',active(e)===1&&changed!==clean,e.error);
fs.renameSync(F,O);e=await api('/api/state');t('mods over an active car: explains',/^Car mods/.test(e.error||''));e=await api('/api/uninstallall',{});t('mods over an active car: does not restore',/^Car mods/.test(e.error||'')&&!fs.existsSync(F));await stop();
t('opening with mods does not start',!await start(12));await stop();t('opening with mods leaves the files alone',!fs.existsSync(F)&&md(O)===changed&&fs.existsSync(B));fs.renameSync(O,F);
t('opens after the mods are gone',await start(60));e=await api('/api/state');t('the car is still active',active(e)===1&&md(F)===changed,e.error);await stop();
fs.rmSync(F);t('a change that stopped halfway still opens',await start(60));e=await api('/api/state');t('and the original is back',active(e)===0&&md(F)===clean,e.error);await stop();
console.log(`${ok} passed, ${bad} failed`);process.exit(bad?1:0);
