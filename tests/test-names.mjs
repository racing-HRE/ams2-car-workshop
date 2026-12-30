// two cars may have configurations with the same name; one car may not. Uses a separate data folder and doesn't change the game
import {spawn} from 'node:child_process';import fs from 'node:fs';
const [exe,data]=process.argv.slice(2),U='http://localhost:8799';let ok=0,bad=0;const t=(n,c,x='')=>{c?ok++:bad++;console.log(c?'ok    ':'FAILED',n,c?'':x)};
fs.rmSync(data,{recursive:true,force:true});const p=spawn(exe,['--data',data,'--port','8799','--no-window'],{stdio:'ignore'});let h;for(let i=0;i<80&&!h;i++){await new Promise(r=>setTimeout(r,250));h=await fetch(U).then(r=>r.text()).catch(()=>0)}
const s=h.match(/[0-9a-f]{32}/)[0],api=async(u,d)=>(await fetch(U+u,{method:d?'POST':'GET',headers:{'X-Workshop':s},body:d?JSON.stringify(d):undefined})).json();
const cars=await api('/api/cars'),A=cars.find(b=>b.name==='Chevrolet Chevette'),B=cars.find(b=>b.name==='Alpine A110 GT4 Evo'),c=(b,name,id='',mode='original')=>({car:{id,name,baseCar:b.fileName,mode,carClass:'',power:100,kg:b.kg,cg:b.cg,rear:b.rear,drag:b.drag,grip:100,brake:100,downforce:b.downforce},install:false});
let e=await api('/api/save',c(A,'400'));t('first car',e.cars?.length===1,e.error);e=await api('/api/save',c(B,'400'));t('another car, same name',e.cars?.length===2,e.error);
t('different ids and numbers',new Set(e.cars.map(x=>x.p.id)).size===2&&new Set(e.cars.map(x=>x.p.number)).size===2);
e=await api('/api/save',c(A,'400'));t('same car, same name: rejected',/^This car already has/.test(e.error||''),JSON.stringify(e).slice(0,200));e=await api('/api/save',c(A,'400','','copy'));t('also as a copy',/^This car already has/.test(e.error||''));
e=await api('/api/save',c(A,'500'));t('same car, other name',e.cars?.length===3,e.error);const x=e.cars.find(y=>y.p.name==='500').p;e=await api('/api/save',c(A,'400',x.id));t('renaming to a name the car already has: rejected',/^This car already has/.test(e.error||''));
e=await api('/api/save',c(A,'500',x.id));t('saving again under its own name',e.cars?.length===3,e.error);
await fetch(U+'/exit?s='+s,{method:'POST'}).catch(()=>{});await new Promise(r=>p.on('exit',r));console.log(`${ok} passed, ${bad} failed`);process.exit(bad?1:0);
