import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {JSDOM} from 'jsdom';
const source=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/js/app.js',import.meta.url),'utf8');
const bundle=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-notifications.js',import.meta.url),'utf8');
for(const fails of [true,false])test(fails?'failed login shows Sonner error and stays on login':'successful login shows Sonner success and returns my courses',async()=>{
 const dom=new JSDOM('<form id="loginForm"><input name="email" value="learner@example.test"><input name="password" value="sample"><input name="rememberMe" type="checkbox"></form>',{url:'http://localhost',runScripts:'outside-only'}),w=dom.window;
 w.requestAnimationFrame=fn=>setTimeout(fn,0);w.cancelAnimationFrame=clearTimeout;w.matchMedia=()=>({matches:false,addEventListener(){},removeEventListener(){}});
 w.eval(bundle);w.state={demoPreview:false,user:null};let navigation=null;w.nav=p=>navigation=p;w.reloadMy=async()=>{};w.updateHeader=()=>{};
 w.api=async path=>{if(path==='/login'){if(fails)throw Error('電子郵件或密碼錯誤。');return{id:1,name:'測試教師'};}return{csrf:'token'};};
 w.eval(source.slice(source.indexOf('function toast('),source.indexOf('async function api(')));
 w.eval(source.slice(source.indexOf('function values('),source.indexOf('// Education Center 風格橫幅')));
 try{await w.submitForm(w.document.querySelector('form'));await new Promise(r=>setTimeout(r,100));const notice=w.document.querySelector('[data-sonner-toast]');assert.ok(notice);assert.equal(notice.dataset.type,fails?'error':'success');assert.equal(navigation,fails?null:'mine');assert.match(notice.textContent,fails?/密碼錯誤/:/登入成功/);assert.equal(w.document.querySelector('[name=email]').value,'learner@example.test');}
 finally{w.NtcuNotify.dispose();w.close();}
});
