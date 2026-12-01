(function(){'use strict';
const root=document.getElementById('ntcu-admin-main');
const titles={dashboard:'管理總覽',courses:'課程管理',videos:'影音教材',roles:'角色與稽核',audit:'循跡紀錄查詢',students:'學員基本資料',enrollments:'學員選課維護管理',hours:'學員線上修課時數管理',attempts:'學員線上考試歷程維護','certificate-mail':'發送研習證明MAIL給學員',exams:'線上測驗',surveys:'滿意度問卷',certificates:'學員完成課程認證管理',reports:'統計報表',help:'說明',other:'其他管理',classifications:'分類管理',teachers:'教師管理',organizations:'單位管理',tags:'標籤管理'};
function showOtherMenu(group,open){const menu=group?.querySelector('.ntcu-group-menu'),toggle=group?.querySelector('.ntcu-group-toggle');if(!menu||!toggle)return;open=Boolean(open&&session?.user);menu.hidden=!open;toggle.setAttribute('aria-expanded',String(open));}
// Acorn recreates navigation markup; delegate events to survive replacement.
document.addEventListener('mouseover',e=>{const group=e.target.closest('.ntcu-other-group');if(group&&!group.contains(e.relatedTarget))showOtherMenu(group,true);});
document.addEventListener('mouseout',e=>{const group=e.target.closest('.ntcu-other-group');if(group&&!group.contains(e.relatedTarget))showOtherMenu(group,false);});
document.addEventListener('focusin',e=>{const group=e.target.closest('.ntcu-other-group');if(group&&(window.matchMedia('(hover: hover)').matches||e.target.matches(':focus-visible')))showOtherMenu(group,true);});
document.addEventListener('focusout',e=>{const group=e.target.closest('.ntcu-other-group');if(group&&!group.contains(e.relatedTarget))showOtherMenu(group,false);});
document.addEventListener('keydown',e=>{const group=e.target.closest('.ntcu-other-group');if(group&&e.key==='Escape'){group.querySelector('.ntcu-group-toggle').focus();showOtherMenu(group,false);}});
document.addEventListener('keydown',e=>{const toggle=e.target.closest?.('.ntcu-group-toggle');if(toggle&&e.key===' '){e.preventDefault();toggle.click();}});
document.addEventListener('click',e=>{const toggle=e.target.closest('.ntcu-group-toggle');if(toggle)e.preventDefault();if(toggle&&!window.matchMedia('(hover: hover)').matches){const group=toggle.closest('.ntcu-other-group');showOtherMenu(group,group.querySelector('.ntcu-group-menu').hidden);}});
const states={Queued:'等待影片處理',Processing:'影片處理中',RetryPending:'等待重試',Failed:'轉碼失敗',Ready:'可播放'};
let catalog, stopPinnedLayout=()=>{};
function pinPageLayout(){
 const header=root.querySelector('.page-title-container');if(!header)return;
 const update=()=>{const rect=root.getBoundingClientRect(),style=getComputedStyle(root);const left=parseFloat(style.paddingLeft)||0,right=parseFloat(style.paddingRight)||0;
  root.style.setProperty('--pipeline-frame-left',(rect.left+left)+'px');
  root.style.setProperty('--pipeline-frame-width',Math.max(0,rect.width-left-right)+'px');
  const hr=header.getBoundingClientRect();root.style.setProperty('--pipeline-header-height',hr.height+'px');
  root.style.setProperty('--pipeline-content-top',Math.max(0,hr.bottom-(rect.top+window.scrollY))+'px');
 };
 root.classList.add('pipeline-pinned-layout');update();
 const observer=window.ResizeObserver?new ResizeObserver(update):null;observer?.observe(root);observer?.observe(header);window.addEventListener('resize',update);
 stopPinnedLayout=()=>{observer?.disconnect();window.removeEventListener('resize',update);root.classList.remove('pipeline-pinned-layout');for(const key of ['--pipeline-frame-left','--pipeline-frame-width','--pipeline-header-height','--pipeline-content-top'])root.style.removeProperty(key);};
}
let session, materials=[], courses=[], active='', player, refreshTimer, loading=false;
const esc=x=>String(x??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const date=x=>x?new Date(x.endsWith('Z')?x:x+'Z').toLocaleString('zh-TW'):'—';
async function api(path,body){const response=await fetch(path,{method:body===undefined?'GET':'POST',credentials:'same-origin',headers:body===undefined?{}:{'Content-Type':'application/json','X-CSRF-TOKEN':session.csrf},body:body===undefined?undefined:JSON.stringify(body)});if(response.status===401 && !path.endsWith('/login')){await showLogin('登入已逾時，請重新登入。');throw Error('請重新登入。');}const data=await response.json().catch(()=>({}));if(!response.ok)throw Error(data.error||`操作失敗 (${response.status})`);return data;}
function message(text,error=false){window.NtcuNotify.message(text,error);}
function closeDialog(){if(player){player.destroy();player=null;}const video=document.getElementById('pipeline-video');if(video){video.pause();video.removeAttribute('src');video.load();}document.getElementById('pipeline-dialog')?.close();}
function dialog(content){closeDialog();let el=document.getElementById('pipeline-dialog');if(!el){el=document.createElement('dialog');el.id='pipeline-dialog';el.className='pipeline-dialog';document.body.append(el);el.addEventListener('cancel',closeDialog);}el.innerHTML=`<button type="button" class="btn btn-outline-primary mb-3" data-close-dialog>關閉</button>${content}`;el.querySelector('[data-close-dialog]').onclick=closeDialog;el.showModal();return el;}
function mayWrite(){return session.permissions.includes('courses.write');}
async function refresh(){if(loading||document.hidden||!session?.user)return;loading=true;try{const [fetched,videos]=await Promise.all([api('/api/pipeline/courses'),api('/api/pipeline/videos')]);if(!session?.user)return;courses=fetched;materials=videos;if(active==='dashboard')renderDashboard();}catch(e){message(e.message,true);}finally{loading=false;}}
function renderDashboard(){const el=document.getElementById('pipeline-dashboard');if(!el)return;const stats=[['已建立課程',courses.length],['等待／影片處理中',materials.filter(c=>['Queued','Processing','RetryPending'].includes(c.media?.state)).length],['可播放影片',materials.filter(c=>c.media?.state==='Ready').length],['轉碼失敗',materials.filter(c=>c.media?.state==='Failed').length]];el.innerHTML=`<div class="row g-3 mb-4">${stats.map(([name,count])=>`<div class="col-6 col-xl-3"><div class="card h-100"><div class="card-body"><div class="text-muted mb-2">${name}</div><div class="display-4">${count}</div></div></div></div>`).join('')}</div><div class="card"><div class="card-body"><h2 class="small-title">開始管理課程</h2><p>建立課程、上傳影片，轉碼完成後即可授權預覽。每個操作都會留下紀錄。</p><div class="pipeline-actions"><a class="btn btn-primary" href="#courses">課程管理</a><a class="btn btn-outline-primary" href="#videos">查看影音教材</a></div></div></div>`;}
async function navigate(){if(session?.user&&catalog?.canLeave&&!catalog.canLeave()){history.replaceState(null,'','#'+active);return;}stopPinnedLayout();catalog?.dispose();if(!session?.user){await showLogin();return;}root.classList.remove('pipeline-auth');closeDialog();clearInterval(refreshTimer);active=location.hash.slice(1)||'dashboard';if(!titles[active])active='dashboard';document.querySelectorAll('#menu a[data-panel]').forEach(a=>a.classList.toggle('active',a.dataset.panel===active));document.querySelectorAll('#menu .ntcu-other-group').forEach(g=>g.querySelector('.ntcu-group-toggle')?.classList.toggle('active',Boolean(g.querySelector(`a[data-panel="${active}"]`))));const bare=active==='exams'||active==='courses';root.innerHTML=`<div class="page-title-container${bare?' pipeline-title-empty':''}"><div class="d-flex justify-content-between align-items-start gap-3"><div>${(active==='exams'||active==='courses')?'':`<h1 class="display-4">${titles[active]}</h1><p class="text-muted">原住民族教育師資研習平台</p>`}</div></div></div><div id="pipeline-content"></div>`;const content=document.getElementById('pipeline-content');pinPageLayout();
 document.getElementById('pipeline-logout').onclick=async()=>{try{await api('/api/admin/auth/logout',{});await showLogin('已登出。');}catch(e){message(e.message,true);}};
 if(active==='dashboard'){content.innerHTML='<div id="pipeline-dashboard"></div>';await refresh();refreshTimer=setInterval(refresh,3000);}
 else if(active==='courses'||active==='videos'||active==='exams'){catalog=(active==='videos'?window.NtcuCatalog:window.NtcuCourseManagement)({api,dialog,closeDialog,esc,message,mayWrite,csrf:()=>session.csrf,play,mode:active});await catalog.mount(active,content);}
 else if(active==='other'||active==='classifications')await renderOtherManagement(content);
 else if(active==='teachers'||active==='organizations'||active==='tags')await window.NtcuDirectory.management(content,active,{api,esc,mayWrite});
 else if(active==='roles')await renderRoles(content);
 else if(active==='help')await renderHelp(content);
 else if(active==='surveys')await window.NtcuSurveys.mount(content,{api,esc,message,mayWrite});
 else if(active==='students')await window.NtcuStudents.mount(content,{api,esc,message,dialog,closeDialog,can:p=>session.permissions.includes(p)});
 else if(active==='certificates'||active==='certificate-mail')await window.NtcuCertificates.mount(content,{api,esc,message,dialog,closeDialog,can:p=>session.permissions.includes(p),mode:active==='certificate-mail'?'mail':''});
 else if(active==='enrollments'||active==='hours'||active==='attempts')await window.NtcuLearnerRecords.mount(content,{api,esc,message,dialog,closeDialog,can:p=>session.permissions.includes(p),mode:active});
 else if(active==='audit')await window.NtcuAudit.mount(content,{api,esc,message,dialog,closeDialog,can:p=>session.permissions.includes(p)});
 else content.innerHTML='<div class="card"><div class="card-body"><h2 class="small-title">此模組尚未串接正式資料</h2><p class="text-muted">本批已提供課程建立、影片上傳、轉碼、授權預覽及操作紀錄。此入口保留原有位置，後續逐步串接。</p></div></div>';
}
async function renderOtherManagement(content){
 content.innerHTML='<div class="card"><div class="card-body"><h2 class="small-title">分類管理</h2><p class="text-muted">管理課程分類與次分類，與建立課程的下拉選單共用。00 為無分類，X 為無次分類。</p><div class="cm-actions"><button class="btn btn-primary" id="classification-add">＋ 新增分類</button></div><div id="classification-list" class="mt-3">載入中…</div></div></div>';
 const rows=await api('/api/pipeline/classifications');if(!content.isConnected)return;
 const list=content.querySelector('#classification-list');
 list.innerHTML='<div class="table-responsive"><table class="table align-middle"><thead><tr><th>分類代碼</th><th>分類名稱</th><th>次分類</th><th class="text-end">操作</th></tr></thead><tbody><tr><td>00</td><td>無</td><td>X｜無次分類</td><td class="text-end text-muted">系統預設</td></tr>'+rows.filter(x=>!x.parentCode).map(c=>`<tr><td>${esc(c.code)}</td><td>${esc(c.name)}</td><td><div>X｜無次分類</div>${rows.filter(x=>x.parentCode===c.code).map(x=>`<div class="d-flex justify-content-between align-items-center gap-3 mt-2"><span>${esc(x.code)}｜${esc(x.name)}</span><button class="btn btn-outline-primary" data-class-edit="${esc(x.key)}" ${mayWrite()?'':'disabled'}>編輯</button></div>`).join('')}</td><td><div class="cm-actions"><button class="btn btn-outline-primary" data-class-edit="${esc(c.key)}" ${mayWrite()?'':'disabled'}>編輯分類</button><button class="btn btn-outline-primary" data-sub-add="${esc(c.code)}" ${mayWrite()?'':'disabled'}>＋ 次分類</button></div></td></tr>`).join('')+'</tbody></table></div>';
 function edit(item,parent=''){
  if(!mayWrite())return;
  const el=dialog(`<h2>${item?'編輯': '新增'}${parent?'次分類':'分類'}</h2><form id="classification-form"><label class="form-label">名稱<input class="form-control" name="name" required maxlength="100" value="${esc(item?.name||'')}"></label><p class="text-muted">${item?'代碼 '+esc(item.code)+' 保持不變；已建課程保留原分類名稱紀錄。':'儲存時自動分配代碼。'}</p><p role="alert" id="classification-error"></p><div class="cm-actions"><button class="btn btn-primary" type="submit">儲存</button></div></form>`);
  const form=el.querySelector('form');form.onsubmit=async e=>{e.preventDefault();const button=form.querySelector('button');button.disabled=true;try{await api('/api/pipeline/classifications',{key:item?.key||'',parentCode:parent,name:form.elements.name.value});closeDialog();if(content.isConnected)await renderOtherManagement(content);}catch(err){el.querySelector('#classification-error').textContent=err.message;}finally{button.disabled=false;}};
 }
 const add=content.querySelector('#classification-add');add.disabled=!mayWrite();add.onclick=()=>edit(null);
 content.querySelectorAll('[data-class-edit]').forEach(b=>b.onclick=()=>{const item=rows.find(x=>x.key===b.dataset.classEdit);edit(item,item.parentCode);});
 content.querySelectorAll('[data-sub-add]').forEach(b=>b.onclick=()=>edit(null,b.dataset.subAdd));
}
async function play(id,path){try{const grant=await api(path||`/api/pipeline/courses/${id}/playback`,{});const el=dialog('<h2>影片預覽</h2><video id="pipeline-video" controls playsinline class="w-100" style="max-height:65vh;background:#000"></video><p class="text-muted mt-3">播放授權有效 15 分鐘；過期後請關閉並重新開啟預覽。</p><p id="playback-status" role="status"></p>');const video=el.querySelector('video');if(grant.external&&!grant.url.includes('.m3u8')){video.src=grant.url;}else if(window.Hls?.isSupported()){player=new Hls();player.loadSource(grant.url);player.attachMedia(video);player.on(Hls.Events.ERROR,(_,data)=>{if(data.fatal)el.querySelector('#playback-status').textContent='播放中斷或授權過期，請重新開啟預覽。';});}else if(video.canPlayType('application/vnd.apple.mpegurl'))video.src=grant.url;else el.querySelector('#playback-status').textContent='此瀏覽器無法播放 HLS，請使用新版 Chrome、Edge 或 Safari。';}catch(e){message(e.message,true);}}
function lockNavigation(locked){
 document.querySelectorAll('#menu .ntcu-other-group').forEach(g=>{const toggle=g.querySelector('.ntcu-group-toggle'),list=g.querySelector('.ntcu-group-menu');if(!toggle)return;toggle.disabled=locked;if(locked){toggle.setAttribute('aria-expanded','false');toggle.classList.remove('active');if(list)list.hidden=true;}});
 const menu=document.getElementById('menu');
 if(locked || !session?.isSuperAdmin)document.querySelectorAll('[data-help-entry]').forEach(el=>el.remove());
 else if(menu && !menu.querySelector('[data-help-entry]')){
  const entry=document.createElement('li');entry.dataset.helpEntry='true';
  entry.innerHTML='<a data-panel="help" href="#help"><span class="icon" aria-hidden="true">ⓘ</span><span class="label">說明</span></a>';menu.append(entry);
 }

 document.documentElement.classList.toggle('pipeline-locked',locked);
 document.querySelectorAll('#menu a, #nav .user-container a, #nav .menu-icons a, #nav a[aria-label="返回管理總覽"]').forEach(a=>{
  if(locked){if(!a.hasAttribute('data-auth-tabindex'))a.dataset.authTabindex=a.getAttribute('tabindex')??'none';a.setAttribute('aria-disabled','true');a.setAttribute('tabindex','-1');a.classList.remove('active');}
  else {a.removeAttribute('aria-disabled');const previous=a.dataset.authTabindex;if(previous==='none')a.removeAttribute('tabindex');else if(previous!==undefined)a.setAttribute('tabindex',previous);delete a.dataset.authTabindex;}
 });
 document.querySelectorAll('.user-container .name').forEach(el=>{const name=locked?'尚未登入':session.user.name;if(el.textContent!==name)el.textContent=name;});
 document.querySelectorAll('.user-container a.user').forEach(el=>{el.title=locked?'尚未登入':session.user.name;el.setAttribute('aria-label',locked?'尚未登入':session.user.name+'，管理員選單');});
}
document.addEventListener('click',e=>{if(!session?.user && e.target.closest('#menu a, #nav .user-container a, #nav .menu-icons a, #nav a[aria-label="返回管理總覽"]')){e.preventDefault();e.stopImmediatePropagation();}},true);
async function showLogin(notice=''){stopPinnedLayout();catalog?.dispose();
 clearInterval(refreshTimer);closeDialog();courses=[];session={user:null,permissions:[],csrf:''};lockNavigation(true);renderAuth('login',notice);
 try{const response=await fetch('/api/admin/auth/session',{credentials:'same-origin'});if(!response.ok)throw Error();session=await response.json();
  if(session.user){lockNavigation(false);await navigate();return;}
  document.getElementById('pipeline-login-submit')?.removeAttribute('disabled');
 }catch{const error=document.getElementById('pipeline-login-error');if(error)error.textContent='連線失敗，請重新整理頁面再試。';}
}
function renderHelpMarkdown(markdown){
 const inline=text=>esc(text).replace(/`([^`]+)`/g,'<code>$1</code>');
 const lines=markdown.replace(/\r/g,'').split('\n');let html='';
 for(let i=0;i<lines.length;i++){
  const line=lines[i].trim();if(!line)continue;
  const diagram=line.match(/^!\[([^\]]*)\]\(\/api\/admin\/help\/threads\.png\)$/);
  if(diagram){html+=`<figure><a href="/api/admin/help/threads.png" target="_blank" rel="noopener"><img src="/api/admin/help/threads.png" alt="${esc(diagram[1])}" style="display:block;width:100%;height:auto" loading="lazy"></a><figcaption class="text-muted small mt-2">${esc(diagram[1])}（點選查看原尺寸）</figcaption></figure>`;continue;}
  const heading=line.match(/^(#{1,3}) (.+)$/);
  if(heading){const level=Math.min(heading[1].length+1,4);html+=`<h${level}>${inline(heading[2])}</h${level}>`;continue;}
  if(line.startsWith('|') && /^\|[\s:|\-]+\|$/.test((lines[i+1]||'').trim())){
   const cells=row=>row.trim().slice(1,-1).split('|').map(x=>x.trim());
   html+='<div class="table-responsive"><table class="table"><thead><tr>'+cells(line).map(c=>`<th>${inline(c)}</th>`).join('')+'</tr></thead><tbody>';i+=2;
   for(;i<lines.length && lines[i].trim().startsWith('|');i++)html+='<tr>'+cells(lines[i]).map(c=>`<td>${inline(c)}</td>`).join('')+'</tr>';
   html+='</tbody></table></div>';i--;continue;
  }
  if(/^(- |\d+\. )/.test(line)){
   const ordered=/^\d/.test(line),tag=ordered?'ol':'ul',pattern=ordered?/^\d+\. /:/^- /;html+=`<${tag}>`;
   for(;i<lines.length && pattern.test(lines[i].trim());i++)html+=`<li>${inline(lines[i].trim().replace(pattern,''))}</li>`;
   html+=`</${tag}>`;i--;continue;
  }
  html+=`<p>${inline(line)}</p>`;
 }
 return html;
}
async function renderHelp(content){
 if(!session.isSuperAdmin){content.innerHTML='<div class="alert alert-warning">僅超級管理者可以閱讀系統說明。</div>';return;}
 content.innerHTML='<p role="status">正在載入六層架構說明…</p>';
 try{const data=await api('/api/admin/help/architecture');if(!content.isConnected || !session?.isSuperAdmin)return;
  content.innerHTML='<div class="d-flex justify-content-end mb-3"><a class="btn btn-outline-primary" href="/api/admin/help/architecture.md" download="NTCU-LMS-six-layers.md">下載 Markdown（.md）</a></div><article class="card pipeline-help"><div class="card-body">'+renderHelpMarkdown(data.markdown)+'</div></article>';
 }catch(e){if(content.isConnected)content.innerHTML=`<div class="alert alert-danger">${esc(e.message)}</div>`;}
}

function renderAuth(mode='login',notice=''){
 const recovery=mode==='recovery',register=mode==='register',prefix=register?'register':recovery?'recovery':'login';
 root.classList.add('pipeline-auth');
 root.innerHTML=`<section class="pipeline-auth-panel" aria-labelledby="pipeline-auth-title"><h1 id="pipeline-auth-title">${register?'申請後台帳號':recovery?'忘記密碼':'請先登入'}${(mode==='login'||recovery)?' <button type="button" id="pipeline-login-info" class="pipeline-login-info" aria-label="登入安全說明" aria-haspopup="dialog">𖦹</button>':''}</h1><p class="text-muted">${register?'註冊後由超級管理者審核，核准後才能使用後台。':recovery?'輸入管理員 Email，申請密碼重設通知。':'登入後即可使用左側管理功能。'}</p><form id="pipeline-${prefix}-form">${register?'<label for="pipeline-register-name">帳號名稱</label><input id="pipeline-register-name" name="accountName" class="form-control" autocomplete="username" maxlength="80" required>':''}<label for="pipeline-${prefix}-email">${mode==='login'?'帳號或 Email':'Email'}</label><input id="pipeline-${prefix}-email" name="email" class="form-control" type="${mode==='login'?'text':'email'}" autocomplete="username" required maxlength="254">${recovery?'':`<label for="pipeline-${prefix}-password">密碼${register?'（12位，包含大小寫英文及數字）':''}</label><input id="pipeline-${prefix}-password" name="password" class="form-control" type="password" autocomplete="${register?'new-password':'current-password'}" ${register?'minlength="10" maxlength="128" placeholder="12位密碼，包含大小寫英文及數字"':''} required>`}${register?'<label for="pipeline-register-confirm">確認密碼</label><input id="pipeline-register-confirm" name="confirm" class="form-control" type="password" autocomplete="new-password" required>':''}<p id="pipeline-login-error" role="alert">${esc(notice)}</p><div class="pipeline-auth-actions">${mode==='login'?'<label class="pipeline-remember" for="pipeline-remember"><input id="pipeline-remember" name="rememberMe" type="checkbox">記住我</label>':''}<button class="btn btn-primary" id="pipeline-login-submit" type="submit" ${session?.csrf?'':'disabled'}>${register?'送出註冊申請':recovery?'送出重設申請':'登入'}</button></div></form><div class="pipeline-auth-links">${mode==='login'?'<button class="btn btn-link" type="button" id="pipeline-register">註冊帳號</button><button class="btn btn-link" type="button" id="pipeline-forgot">忘記密碼</button>':'<button class="btn btn-link" type="button" id="pipeline-back-login">返回登入</button>'}</div></section>`;
 const infoButton=document.getElementById('pipeline-login-info');
 if(infoButton){
  const dialog=document.createElement('dialog');
  dialog.className='pipeline-login-info-dialog';
  dialog.setAttribute('aria-labelledby','pipeline-login-info-title');
  dialog.innerHTML='<h2 id="pipeline-login-info-title">登入安全說明</h2><p>登入使用 <strong>EF Core 參數化查詢</strong>，不直接拼接 SQL；已加入 SQL 注入字串測試，確認無法繞過登入。</p><hr><p><strong>EF Core</strong>（全稱 Entity Framework Core）的中文通常譯為<strong>物件關聯對應器</strong>或<strong>物件關聯對應（ORM）框架</strong>（微軟官方文件多直接保留英文 <strong>EF Core</strong> 或稱 <strong>物件關聯對應器 (O/RM)</strong>）。它是微軟推出的輕量、跨平台且開源的 .NET 資料庫存取框架，讓開發者能用 C# 物件操作資料庫，減少手寫 SQL。</p><form method="dialog"><button class="btn btn-primary" autofocus>關閉</button></form>';
  if(recovery){
   infoButton.setAttribute('aria-label','發信機制說明');
   dialog.innerHTML='<h2 id="pipeline-login-info-title">發信機制說明</h2><p>忘記密碼由網站後端透過 <strong>Resend API</strong>，以 HTTPS 提交重設通知，再由 Resend 寄送至符合重設資格的帳號 Email。租用主機不需自行架設郵件伺服器。</p><hr><p>信件包含 <strong>30 分鐘內有效</strong>的密碼重設連結，不會寄出原密碼。API 金鑰只保存在伺服器端，不會提供給瀏覽器。</p><p>正式寄信須先設定 Resend API 金鑰、已驗證網域的寄件地址及網站公開網址。服務未設定或寄送失敗時會顯示提示；Resend 接受寄送不代表信件已送達收件匣。</p><form method="dialog"><button class="btn btn-primary" autofocus>關閉</button></form>';
  }
  root.appendChild(dialog);
  infoButton.addEventListener('click',()=>dialog.showModal());
  dialog.addEventListener('click',event=>{if(event.target===dialog){const r=dialog.getBoundingClientRect();if(event.clientX<r.left||event.clientX>r.right||event.clientY<r.top||event.clientY>r.bottom)dialog.close();}});
 }
 document.getElementById('pipeline-register')?.addEventListener('click',()=>renderAuth('register'));
 document.getElementById('pipeline-forgot')?.addEventListener('click',()=>renderAuth('recovery'));
 document.getElementById('pipeline-back-login')?.addEventListener('click',()=>renderAuth());
 document.getElementById(`pipeline-${prefix}-form`).onsubmit=async e=>{
  e.preventDefault();const form=e.target,button=document.getElementById('pipeline-login-submit'),error=document.getElementById('pipeline-login-error');button.disabled=true;error.textContent='';
  try{
   if(register){
    if(form.elements.password.value!==form.elements.confirm.value)throw Error('兩次輸入的密碼必須一致。');
    const data=await api('/api/admin/auth/register',{accountName:form.elements.accountName.value,email:form.elements.email.value,password:form.elements.password.value});
    renderAuth('login',data.message);document.getElementById('pipeline-login-email').value=form.elements.email.value;return;
   }
   if(recovery){const data=await api('/api/admin/auth/forgot',{email:form.elements.email.value});error.textContent=data.message;return;}
   await api('/api/admin/auth/login',{email:form.elements.email.value,password:form.elements.password.value,rememberMe:form.elements.rememberMe.checked});
   session=await api('/api/admin/auth/session');if(!session.user)throw Error('此帳號尚未獲得後台授權。');
   lockNavigation(false);await navigate();
  }catch(err){error.textContent=err.message;}finally{button.disabled=false;}
 };
}
async function renderRoles(content){
 content.innerHTML='<div id="pipeline-learner-registrations"></div><div id="pipeline-registrations"></div><div id="pipeline-audit"></div>';
 const canManageLearners=session.permissions.includes('members.manage');
 if(canManageLearners)await window.NtcuStudents.reviewCard(content.querySelector('#pipeline-learner-registrations'),{api,esc,message,date});
 if(!content.isConnected)return;
 if(session.canReviewRegistrations){
  try{
   const data=await api('/api/admin/registrations');if(!content.isConnected)return;
   const statusNames={Pending:'待核准',Approved:'已核准',Rejected:'已退回'};
   const pending=data.items.filter(x=>x.status==='Pending').length;
   content.querySelector('#pipeline-registrations').innerHTML=`<div class="card mb-4"><div class="card-body"><h2 class="small-title">帳號註冊審核 <span class="badge bg-primary">${pending} 筆待核准</span></h2><p class="text-muted">核准時指定工作角色；退回時請填寫原因。</p><div class="table-responsive"><table class="table align-middle"><thead><tr><th>帳號名稱</th><th>申請時間／狀態</th><th>角色與審核</th></tr></thead><tbody>${data.items.map(m=>`<tr data-registration="${m.id}"><td><strong>${esc(m.accountName||m.name)}</strong><div>${esc(m.email)}</div></td><td>${esc(date(m.registeredUtc))}<div class="mt-2">${esc(statusNames[m.status]||m.status)}</div></td><td>${m.status==='Pending'?`<label class="form-label">核准角色<select class="form-select" data-review-role>${data.roles.map(r=>`<option value="${esc(r.id)}">${esc(r.name)}</option>`).join('')}</select></label><label class="form-label d-block">審核備註（退回必填）<input class="form-control" data-review-reason maxlength="500"></label><div class="d-flex gap-2"><button type="button" class="btn btn-primary" data-approve-registration="${m.id}">核准</button><button type="button" class="btn btn-outline-danger" data-reject-registration="${m.id}">退回</button></div>`:`${esc(data.roles.find(r=>r.id===m.role)?.name||'—')}<div class="text-muted">${esc(m.reason||'')}<br>${esc(date(m.reviewedUtc))}</div>`}</td></tr>`).join('')||'<tr><td colspan="3">目前沒有註冊申請。</td></tr>'}</tbody></table></div></div></div>`;
   content.querySelectorAll('[data-approve-registration], [data-reject-registration]').forEach(button=>button.onclick=async()=>{
    const row=button.closest('tr'),approve=!!button.dataset.approveRegistration,id=button.dataset.approveRegistration||button.dataset.rejectRegistration;
    const reason=row.querySelector('[data-review-reason]').value.trim();if(!approve&&!reason){message('退回申請時請填寫原因。',true);return;}
    row.querySelectorAll('button').forEach(b=>b.disabled=true);
    try{const result=await api(`/api/admin/registrations/${id}/review`,{approve,role:row.querySelector('[data-review-role]').value,reason});if(!content.isConnected)return;await renderRoles(content);message(result.message);}
    catch(e){message(e.message,true);}finally{row.querySelectorAll('button').forEach(b=>b.disabled=false);}
   });
  }catch(e){message(e.message,true);}
 }
 if(!session?.user || !content.isConnected)return;
 if(!session.permissions.includes('settings.read')){if(!session.canReviewRegistrations&&!canManageLearners)content.innerHTML='<div class="alert alert-warning">此帳號沒有角色與稽核的檢視權限。</div>';return;}
 try{
  const records=await api('/api/pipeline/audit');if(!content.isConnected)return;
  content.querySelector('#pipeline-audit').innerHTML=`<div class="card"><div class="card-body"><h2 class="small-title">最近 200 筆操作紀錄</h2><div class="table-responsive"><table class="table"><thead><tr><th>時間</th><th>操作</th><th>操作者</th><th>對象／結果</th><th>說明</th></tr></thead><tbody>${records.map(a=>`<tr><td>${esc(date(a.createdUtc))}</td><td>${esc(a.action)}</td><td>${a.actorId?'管理員 #'+a.actorId:'系統／公開申請'}</td><td>${esc(a.target)}<br>${esc(a.result)}</td><td>${esc(a.reason)}<details><summary>異動內容</summary><pre class="pipeline-pre">${esc(a.before)} → ${esc(a.after)}</pre><span class="small">來源：${esc(a.sourceIp||'Worker')}<br>追蹤：${esc(a.correlationId)}</span></details></td></tr>`).join('')||'<tr><td colspan="5">尚無紀錄。</td></tr>'}</tbody></table></div></div></div>`;
 }catch(e){message(e.message,true);}
}

lockNavigation(true);
// Acorn rebuilds navigation at responsive breakpoints; synchronize cloned links too.
const navigation=document.getElementById('nav');
if(navigation)new MutationObserver(()=>lockNavigation(!session?.user)).observe(navigation,{childList:true,subtree:true});
window.addEventListener('hashchange',()=>{if(session?.user)navigate();});
showLogin();
})();

