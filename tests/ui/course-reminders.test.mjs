import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
const source=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/course-reminders.js',import.meta.url),'utf8');
test('course settings open a dialog, load existing preference and save selected course; calendar supports multiple',async()=>{
 const dom=new JSDOM('<div id="app"><button data-course-reminder="24">設定</button></div>',{runScripts:'outside-only',url:'http://localhost'}),w=dom.window;
 w.HTMLDialogElement.prototype.showModal=function(){this.open=true;};w.HTMLDialogElement.prototype.close=function(){this.open=false;this.dispatchEvent(new w.Event('close'));};
 w.state={page:'mine',user:{id:2}};w.escapeHtml=s=>String(s);w.NtcuNotify={message(){},error(){}};const calls=[];
 w.api=async(path,options)=>{calls.push({path,options});return{courses:[{id:24,code:'TEST',name:'課程'},{id:25,code:'TEST2',name:'第二門'}],preferences:{dayBefore:true,threeHoursBefore:false,email:true,inApp:true},notices:[],emailConfigured:true};};
 const tick=()=>new Promise(r=>setTimeout(r,0));
 try{w.eval(source);await tick();assert.equal(w.document.querySelector('form'),null);w.document.querySelector('button').click();await tick();let dialog=w.document.querySelector('dialog'),form=dialog.querySelector('form');assert.ok(dialog.open);assert.equal(form.elements.dayBefore.checked,true);assert.equal(form.querySelector('[type=submit]').disabled,false);
 form.dispatchEvent(new w.Event('submit',{cancelable:true}));await tick();assert.equal(calls.find(c=>c.options).options.body.courseId,24);assert.equal(w.document.querySelector('dialog'),null);
 w.document.dispatchEvent(new w.CustomEvent('ntcu:reminder-courses',{detail:{ids:[24,25]}}));await tick();dialog=w.document.querySelector('dialog');form=dialog.querySelector('form');form.dispatchEvent(new w.Event('submit',{cancelable:true}));await tick();assert.deepEqual(calls.filter(c=>c.options).map(c=>c.options.body.courseId),[24,24,25]);
 w.document.dispatchEvent(new w.CustomEvent('ntcu:reminder-courses',{detail:{ids:[]}}));await tick();assert.equal(w.document.querySelector('dialog'),null);
 }finally{w.close();}
});
