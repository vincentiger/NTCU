const notifyBundle=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-notifications.js',import.meta.url),'utf8');
function setupNotifications(dom){dom.window.requestAnimationFrame=cb=>dom.window.setTimeout(()=>cb(dom.window.performance.now()),16);dom.window.cancelAnimationFrame=id=>dom.window.clearTimeout(id);dom.window.matchMedia=()=>({matches:false,addEventListener(){},removeEventListener(){}});dom.window.eval(notifyBundle);}
import {JSDOM} from 'jsdom';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import assert from 'node:assert/strict';
const code=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-pipeline.js',import.meta.url),'utf8');
const catalogCode=readFileSync(new URL('../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-catalog.js',import.meta.url),'utf8');
const tick=()=>new Promise(resolve=>setTimeout(resolve,20));
function setup(superAdmin=false){
 const dom=new JSDOM('<nav id="nav"><a aria-label="返回管理總覽" href="#dashboard">Logo</a><ul id="menu"><li><a data-panel="courses" href="#courses">課程管理</a></li></ul><div class="user-container"><a class="user"><span class="name">管理員</span></a></div><ul class="menu-icons"><li><a href="#">工具</a></li></ul></nav><main id="ntcu-admin-main"></main>',{url:'http://localhost/admin-acorn-ecommerce/Dashboard.html',runScripts:'outside-only',pretendToBeVisual:true});
 let loggedIn=false,expired=false,reviewed=false;const calls=[];
 dom.window.fetch=async(path,options={})=>{calls.push([path,options]);let status=200,data={};
 if(path.endsWith('/session'))data={csrf:loggedIn?'signed-csrf':'anonymous-csrf',user:loggedIn?{name:'測試管理員'}:null,permissions:loggedIn?['courses.read','courses.write',...(superAdmin?['settings.read']:[])]:[],canReviewRegistrations:loggedIn&&superAdmin,isSuperAdmin:loggedIn&&superAdmin};
 else if(path.endsWith('/login')){if(JSON.parse(options.body).password==='correct-password'){loggedIn=true;}else{status=401;data={error:'帳號或密碼不正確。'};}}
 else if(path.endsWith('/register'))data={message:'註冊申請已送出，待超級管理者核准後即可登入。'};
 else if(path.endsWith('/logout'))loggedIn=false;
 else if(['/api/pipeline/courses','/api/pipeline/catalog/courses','/api/pipeline/videos'].includes(path)){if(expired){status=401;loggedIn=false;}else data=[];}
 else if(path==='/api/admin/registrations')data={roles:[{id:'course_admin',name:'課程管理員'},{id:'support',name:'行政承辦'}],items:[{id:42,name:'新承辦',email:'staff@example.test',status:reviewed?'Approved':'Pending',role:reviewed?'support':null}]};
 else if(path==='/api/admin/registrations/42/review'){reviewed=true;data={message:'已核准'};}
 else if(path==='/api/admin/help/architecture')data={markdown:'# 六層說明\n\n## L1 操作介面\n\n| 層 | 職責 |\n| --- | --- |\n| L3 | 資料 |\n\n<script>unsafe</script>'};
 else if(path==='/api/pipeline/audit')data=[];
 else if(path.endsWith('/forgot')){status=503;data={error:'郵件服務尚未設定，請聯絡系統管理員協助重設密碼。'};}
 return {ok:status>=200&&status<300,status,json:async()=>data};};
 dom.window.eval(catalogCode);dom.window.eval(readFileSync(new URL("../../src/NTCUTrainingWeb/wwwroot/admin-acorn-ecommerce/js/ntcu-course-management.js",import.meta.url),"utf8"));setupNotifications(dom);dom.window.eval(code);return {dom,calls,expire:()=>{expired=true;}};
}
function submit(dom,password){const d=dom.window.document;d.querySelector('#pipeline-login-email').value='admin@example.test';d.querySelector('#pipeline-login-password').value=password;d.querySelector('#pipeline-login-form').dispatchEvent(new dom.window.Event('submit',{bubbles:true,cancelable:true}));}
test('anonymous shell locks links, keeps inline error, then unlocks without navigation; logout relocks',async()=>{
 const {dom,calls}=setup();try{await tick();const d=dom.window.document;assert.ok(d.querySelector('#pipeline-login-form'));
 const link=d.querySelector('#menu a');assert.equal(link.getAttribute('aria-disabled'),'true');const event=new dom.window.MouseEvent('click',{bubbles:true,cancelable:true});link.dispatchEvent(event);assert.ok(event.defaultPrevented);
 assert.equal(calls.filter(x=>x[0]==='/api/pipeline/courses').length,0);
 submit(dom,'wrong');await tick();assert.match(d.querySelector('#pipeline-login-error').textContent,/不正確/);assert.ok(d.querySelector('#pipeline-login-form'));
 submit(dom,'correct-password');await tick();assert.equal(d.querySelector('#pipeline-login-form'),null);assert.equal(link.hasAttribute('aria-disabled'),false);assert.equal(dom.window.location.pathname,'/admin-acorn-ecommerce/Dashboard.html');
 d.querySelector('#pipeline-logout').click();await tick();assert.ok(d.querySelector('#pipeline-login-form'));assert.equal(link.getAttribute('aria-disabled'),'true');
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
});
test('forgot password and expired session stay inside Acorn shell',async()=>{
 const {dom,expire}=setup();try{await tick();const d=dom.window.document;d.querySelector('#pipeline-forgot').click();await tick();assert.ok(d.querySelector('#pipeline-recovery-form'));
 d.querySelector('#pipeline-recovery-email').value='admin@example.test';d.querySelector('#pipeline-recovery-form').dispatchEvent(new dom.window.Event('submit',{bubbles:true,cancelable:true}));await tick();assert.match(d.querySelector('#pipeline-login-error').textContent,/郵件服務尚未設定/);
 d.querySelector('#pipeline-back-login').click();await tick();submit(dom,'correct-password');await tick();expire();dom.window.location.hash='courses';await tick();await tick();assert.ok(d.querySelector('#pipeline-login-form'));assert.equal(d.querySelector('#menu a').getAttribute('aria-disabled'),'true');
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
});
test('rebuilt navigation retains the current authentication state',async()=>{
 const {dom}=setup();try{await tick();const d=dom.window.document;
 const stale=d.querySelector('#menu').cloneNode(true);
 submit(dom,'correct-password');await tick();d.querySelector('#menu').replaceWith(stale);await tick();
 assert.equal(d.querySelector('#menu a').hasAttribute('aria-disabled'),false);
 d.querySelector('#pipeline-logout').click();await tick();
 const fresh=d.createElement('a');fresh.href='#videos';fresh.textContent='影音教材';d.querySelector('#menu').append(fresh);await tick();
 assert.equal(fresh.getAttribute('aria-disabled'),'true');assert.equal(fresh.tabIndex,-1);
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
});
test('registration stays inline, checks confirmation and returns pending notice without logging in',async()=>{
 const {dom,calls}=setup();try{await tick();const d=dom.window.document;
 assert.equal(d.querySelector('#pipeline-login-email').type,'text');
 d.querySelector('#pipeline-register').click();assert.ok(d.querySelector('#pipeline-register-form'));
 d.querySelector('#pipeline-register-name').value='新承辦';d.querySelector('#pipeline-register-email').value='staff@example.test';
 d.querySelector('#pipeline-register-password').value='Staff-password-123!';d.querySelector('#pipeline-register-confirm').value='different';
 const send=()=>d.querySelector('#pipeline-register-form').dispatchEvent(new dom.window.Event('submit',{bubbles:true,cancelable:true}));
 send();await tick();assert.match(d.querySelector('#pipeline-login-error').textContent,/一致/);
 assert.equal(calls.filter(x=>x[0].endsWith('/register')).length,0);
 d.querySelector('#pipeline-register-confirm').value='Staff-password-123!';send();await tick();
 assert.ok(d.querySelector('#pipeline-login-form'));assert.match(d.querySelector('#pipeline-login-error').textContent,/待.*核准/);
 assert.equal(d.querySelector('#menu a').getAttribute('aria-disabled'),'true');
 assert.equal(calls.filter(x=>x[0]==='/api/pipeline/courses').length,0);
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
});

test('superadmin can choose approval role and rejection requires a reason',async()=>{
 const {dom,calls}=setup(true);try{await tick();submit(dom,'correct-password');await tick();dom.window.location.hash='roles';await tick();await tick();const d=dom.window.document;
 assert.ok(d.querySelector('[data-approve-registration="42"]'));
 d.querySelector('[data-reject-registration="42"]').click();await tick();assert.match(d.querySelector('#ntcu-notifications').textContent,/原因/);
 assert.equal(calls.filter(x=>x[0].endsWith('/review')).length,0);
 d.querySelector('[data-review-role]').value='support';d.querySelector('[data-approve-registration="42"]').click();await tick();
 assert.equal(JSON.parse(calls.find(x=>x[0].endsWith('/review'))[1].body).role,'support');
 assert.equal(d.querySelector('[data-approve-registration]'),null);assert.match(d.querySelector('#pipeline-registrations').textContent,/已核准/);
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
});
test('regular account cannot see registration approvals',async()=>{
 const {dom,calls}=setup();try{await tick();submit(dom,'correct-password');await tick();dom.window.location.hash='roles';await tick();await tick();
 assert.equal(calls.filter(x=>x[0]==='/api/admin/registrations').length,0);
 assert.equal(dom.window.document.querySelector('[data-approve-registration]'),null);
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
});
test('architecture help is superadmin-only, renders safe text and provides protected markdown download',async()=>{
 const {dom,calls}=setup(true);try{await tick();const d=dom.window.document;assert.equal(d.querySelector('[data-panel="help"]'),null);
 submit(dom,'correct-password');await tick();assert.ok(d.querySelector('[data-panel="help"]'));
 dom.window.location.hash='help';await tick();await tick();assert.match(d.querySelector('#pipeline-content').textContent,/L1 操作介面/);
 assert.equal(d.querySelector('#pipeline-content script'),null);assert.ok(d.querySelector('#pipeline-content table'));
 assert.equal(d.querySelector('[download]').getAttribute('href'),'/api/admin/help/architecture.md');
 d.querySelector('#pipeline-logout').click();await tick();assert.equal(d.querySelector('[data-panel="help"]'),null);
 }finally{dom.window.NtcuNotify?.dispose();dom.window.close();}
 const regular=setup();try{await tick();submit(regular.dom,'correct-password');await tick();regular.dom.window.location.hash='help';await tick();await tick();
 assert.equal(regular.dom.window.document.querySelector('[data-panel="help"]'),null);
 assert.equal(regular.calls.filter(x=>x[0]==='/api/admin/help/architecture').length,0);
 assert.match(regular.dom.window.document.querySelector('#pipeline-content').textContent,/僅超級管理者/);
 }finally{regular.dom.window.close();}
});
