import {JSDOM} from 'jsdom';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import assert from 'node:assert/strict';
const code=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-catalog.js',import.meta.url),'utf8');
const tick=()=>new Promise(r=>setTimeout(r,30));
function setup(){
 const dom=new JSDOM('<main id="content"></main>',{runScripts:'outside-only',url:'http://localhost',pretendToBeVisual:true});const d=dom.window.document,calls=[];
 const videos=[{id:7,code:'V007',name:'共用文化影片',courseCount:2,requireWatch:true,hours:1,media:{state:'Ready',originalName:'culture.mp4'}}];
 const courses=[{id:1,code:'C001',name:'第一課程',types:7,hours:2.5,instructor:'講師',classroom:'教室',capacity:10,videoIds:[7]},{id:2,code:'C002',name:'第二課程',types:4,hours:1,videoIds:[7]}];
 const api=async(path,body)=>{calls.push({path,body});if(body)return {id:body.id||1};if(path==='/api/pipeline/videos')return videos;if(path.endsWith('/files'))return [];return courses;};
 const closeDialog=()=>d.querySelector('#dialog')?.remove();
 const dialog=html=>{closeDialog();const el=d.createElement('div');el.id='dialog';el.innerHTML='<button data-close-dialog>關閉</button>'+html;d.body.append(el);el.querySelector('[data-close-dialog]').onclick=closeDialog;return el;};
 dom.window.eval(code);const catalog=dom.window.NtcuCatalog({api,dialog,closeDialog,esc:x=>String(x??'').replaceAll('<','&lt;'),message:()=>{},mayWrite:()=>true,csrf:()=>'',play:async(_,path)=>calls.push({path})});
 return {dom,d,calls,catalog};
}
test('course editor restores three types and shared video; saves order and decimal hours',async()=>{
 const t=setup();try{await t.catalog.mount('courses',t.d.querySelector('main'));assert.match(t.d.querySelector('main').textContent,/第一課程/);t.d.querySelector('[data-edit="1"]').click();await tick();
 assert.equal(t.d.querySelector('#dialog'),null);assert.ok(t.d.querySelector('main #catalog-course-form'));assert.equal(t.d.querySelector('[data-catalog-list]').hidden,true);
 const f=t.d.querySelector('#catalog-course-form');assert.equal(f.querySelectorAll('[name=types]:checked').length,3);assert.match(t.d.querySelector('#catalog-selected').textContent,/共用文化影片/);f.elements.hours.value='3.25';f.dispatchEvent(new t.dom.window.Event('submit',{cancelable:true}));await tick();
 const saved=t.calls.find(x=>x.path==='/api/pipeline/catalog/courses/1'&&x.body);assert.equal(saved.body.types,7);assert.equal(saved.body.hours,3.25);assert.deepEqual(Array.from(saved.body.videoIds),[7]);
 assert.equal(t.calls.filter(x=>x.path.includes('/media')).length,0);
 assert.equal(t.d.querySelector('[data-catalog-list]').hidden,false);assert.equal(t.d.querySelector('#catalog-course-form'),null);t.d.querySelector('#catalog-add').click();assert.ok(t.d.querySelector('main #catalog-course-form'));assert.equal(t.d.querySelector('#dialog'),null);t.d.querySelector('[data-close-dialog]').click();assert.equal(t.d.querySelector('[data-catalog-list]').hidden,false);
 }finally{t.catalog.dispose();t.dom.window.close();}
});
test('video catalog is separate and metadata editor restores completion conditions',async()=>{
 const t=setup();try{await t.catalog.mount('videos',t.d.querySelector('main'));assert.match(t.d.querySelector('main').textContent,/2 門課程選用/);assert.doesNotMatch(t.d.querySelector('main').textContent,/第一課程/);t.d.querySelector('[data-edit="7"]').click();await tick();
 const f=t.d.querySelector('#catalog-video-form');assert.equal(f.elements.requireWatch.checked,true);f.elements.requireExam.checked=true;f.dispatchEvent(new t.dom.window.Event('submit',{cancelable:true}));await tick();const saved=t.calls.find(x=>x.path==='/api/pipeline/videos/7'&&x.body);assert.equal(saved.body.requireExam,true);assert.equal(saved.body.requireWatch,true);
 }finally{t.catalog.dispose();t.dom.window.close();}
});
