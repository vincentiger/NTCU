'use strict';
const $=s=>document.querySelector(s);
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const state={csrf:'',permissions:[],view:'overview',courses:[],schedules:[],members:[],learning:[],questions:[],announcements:[],faqs:[],surveys:[],attempts:[],audit:[],overview:null};
function toast(m){const t=$('#toast');t.textContent=m;t.classList.add('show');clearTimeout(toast.timer);toast.timer=setTimeout(()=>t.classList.remove('show'),4000)}
async function api(path,body){const post=body!==undefined;const r=await fetch('/api/admin/'+path,{credentials:'same-origin',method:post?'POST':'GET',headers:post?{'Content-Type':'application/json','X-CSRF-TOKEN':state.csrf}:{},body:post?JSON.stringify(body):undefined});const d=await r.json().catch(()=>({error:'無法讀取伺服器回應'}));if(!r.ok)throw Error(d.error||d.title||`HTTP ${r.status}`);return d}
const h=(title,desc='',actions='')=>`<div class="page-head"><div><div class="eyebrow">NTCU · MANAGEMENT CONSOLE</div><h1>${title}</h1><p>${desc}</p></div>${actions}</div>`;
const table=(heads,rows)=>`<div class="table-wrap"><table class="table"><thead><tr>${heads.map(x=>`<th scope="col">${x}</th>`).join('')}</tr></thead><tbody>${rows.length?rows.join(''):`<tr><td colspan="${heads.length}" class="empty">尚無資料</td></tr>`}</tbody></table></div>`;
const f=(label,name,value='',opts='')=>`<label>${label}<input name="${name}" value="${esc(value)}" ${opts}></label>`;
const date=s=>s?new Date(s).toLocaleDateString('zh-TW'):'';
const seconds=s=>{s=Math.max(0,Math.round(s||0));return `${Math.floor(s/3600)} 時 ${Math.floor(s%3600/60)} 分 ${s%60} 秒`};
const formVals=form=>Object.fromEntries(new FormData(form).entries());
const stat=(label,value,note)=>`<div class="card stat"><small>${label}</small><strong>${value}</strong><em>${note}</em></div>`;
function can(permission){return state.permissions.includes(permission)}
const viewPermission={overview:'overview.read',courses:'courses.read',schedules:'schedules.read',members:'members.read',roles:'roles.manage',questions:'questions.read',learning:'learning.read',certificates:'certificates.read',content:'content.read',reports:'reports.read',settings:'settings.read'};
async function init(){
 try{
  const response=await fetch('/api/admin/auth/session',{credentials:'same-origin'});
  const session=await response.json();
  if(!session.user){location.replace('/admin/login.html');return;}
  state.csrf=session.csrf;
  state.permissions=session.permissions||[];
  $('#who').textContent=session.user.name+'（管理員）';
  document.querySelectorAll('[data-view]').forEach(b=>{if(!can(viewPermission[b.dataset.view]))b.classList.add('hidden')});
  const first=Object.keys(viewPermission).find(v=>can(viewPermission[v]));
  if(first)await view(first);else $('#page').textContent='尚未分配管理權限。';
 }catch(err){$('#page').textContent='後台載入失敗：'+err.message;}
}
async function view(name){if(!can(viewPermission[name])){toast('沒有此功能的檢視權限');return;}state.view=name;document.querySelectorAll('[data-view]').forEach(b=>b.classList.toggle('active',b.dataset.view===name));$('#page').innerHTML='<div class="loading">讀取資料中…</div>';try{
if(name==='overview'){state.overview=await api('overview');renderOverview()}
if(name==='courses'){state.courses=await api('courses');renderCourses()}
if(name==='schedules'){[state.courses,state.schedules]=await Promise.all([api('courses'),api('schedules')]);renderSchedules()}
if(name==='members'){state.members=await api('members');renderMembers()}
if(name==='questions'){[state.questions,state.courses,state.attempts]=await Promise.all([api('questions'),api('courses'),api('attempts')]);renderQuestions()}
if(name==='learning'){state.learning=await api('learning');renderLearning()}
if(name==='certificates'){state.learning=await api('learning');renderCertificates()}
if(name==='content'){[state.announcements,state.faqs]=await Promise.all([api('announcements'),api('faqs')]);renderContent()}
if(name==='reports'){[state.overview,state.surveys,state.attempts]=await Promise.all([api('overview'),api('surveys'),api('attempts')]);renderReports()}
if(name==='settings'){state.audit=await api('audit');renderSettings()}
if(name==='roles'){await renderRoles()}
}catch(e){$('#page').innerHTML=h('讀取失敗')+`<div class="card note warn">${esc(e.message)}</div>`}}
function renderOverview(){let x=state.overview;$('#page').innerHTML=h('管理總覽','課程、學員與學習成果統計','<span class="tag">依資料庫即時計算</span>')+`<div class="stats">${stat('課程總數',x.courses,`${x.published} 門已發布`)}${stat('註冊學員',x.members,'電子郵件驗證管理')}${stat('累計有效觀看',seconds(x.watchedSeconds),'觀看區間去重計算')}${stat('完成研習筆數',x.completed,`測驗紀錄 ${x.exams} 次`)}</div><div class="two-col"><section class="card"><h2>待辦工作</h2>${[['課程與教材','檢查課程上架、影片與觀看門檻','courses'],['研習行事曆','設定開課及截止日期','schedules'],['題庫與測驗','檢查題目、正解及成績','questions']].map(x=>`<div class="mini-card"><strong>${x[0]}</strong><span class="muted">${x[1]}</span><p><button class="btn outline" data-view="${x[2]}">前往管理 →</button></p></div>`).join('')}</section><section class="card"><h2>後台模組</h2><p class="muted">依服務建議書設置管理總覽、課程教材、學員權限、題庫測驗、學習歷程、研習證明、公告問答、統計報表與系統稽核。</p><p class="note warn">正式版尚需補齊角色分級 RBAC、教材影音上傳／轉檔、正式證明核發與完整稽核機制。</p><div class="pill-row"><span class="tag">資料即時讀取</span><span class="tag">管理員權限驗證</span><span class="tag">CSV 匯出</span></div></section></div>`}
function renderCourses(){$('#page').innerHTML=h('課程與教材管理','課程資訊、影片路徑、觀看秒數與發布狀態','<button class="btn primary" data-edit="course" data-id="0">＋ 新增課程</button>')+`<section class="card">${table(['ID','課程名稱','類別','影片','觀看門檻','及格分數','狀態','操作'],state.courses.map(c=>`<tr><td>${c.id}</td><td><b>${esc(c.name)}</b></td><td>${esc(c.category)}</td><td>${c.videoUrl?'已設定':'未設定'}</td><td>${seconds(c.requiredSeconds)}</td><td>${c.passingScore}</td><td><span class="tag ${c.published?'':'warn'}">${c.published?'已發布':'草稿'}</span></td><td><button class="btn outline" data-edit="course" data-id="${c.id}">編輯</button></td></tr>`))}</section><div id="editor"></div><p class="note warn">此版本使用既有課程資料表。影片上傳、HLS 轉檔與檔案權限控管仍待正式建置；不可直接把個人資料或敏感影片放在公開 wwwroot。</p>`}
function editCourse(id){const c=state.courses.find(x=>x.id===id)||{id:0,name:'',category:'',description:'',durationSeconds:3600,requiredSeconds:3600,passingScore:60,videoUrl:'',published:false};$('#editor').innerHTML=`<section class="card" style="margin-top:18px"><h2>${id?'編輯課程':'新增課程'}</h2><form id="courseForm" class="fields"><input type="hidden" name="id" value="${c.id}">${f('課程名稱','name',c.name,'required maxlength="150"')}${f('分類','category',c.category||'','maxlength="80"')}<label class="full">課程說明<textarea name="description" maxlength="3000">${esc(c.description)}</textarea></label>${f('影片長度（秒）','durationSeconds',c.durationSeconds,'type="number" min="1" required')}${f('有效觀看門檻（秒）','requiredSeconds',c.requiredSeconds,'type="number" min="1" required')}${f('測驗及格門檻（0–100）','passingScore',c.passingScore,'type="number" min="0" max="100" required')}${f('教材網址（限 /media/ 或 /hls/）','videoUrl',c.videoUrl||'','placeholder="/media/sample_training.mp4"')}<label>發布狀態<select name="published"><option value="false" ${!c.published?'selected':''}>草稿（不公開）</option><option value="true" ${c.published?'selected':''}>發布</option></select></label><div class="form-actions"><button type="button" class="btn outline" data-action="close-editor">取消</button><button class="btn green">儲存課程</button></div></form></section>`;$('#editor').scrollIntoView({behavior:'smooth',block:'nearest'})}
function renderSchedules(){const map=Object.fromEntries(state.schedules.map(x=>[x.courseId,x]));$('#page').innerHTML=h('課程行事曆管理','設定前台「行事曆＋課程清單」使用的開放選修期間')+`<div class="two-col"><section class="card"><h2>課程排程設定</h2><p class="muted">勾選每一門課程的起迄日期，儲存後會同步更新前台行事曆。</p><form id="schedulesForm">${state.courses.map(c=>`<div class="mini-card" data-course="${c.id}"><strong>${esc(c.name)}</strong><div class="fields">${f('開放日期',`open_${c.id}`,map[c.id]?.openDate||'','type="date"')}${f('截止日期',`close_${c.id}`,map[c.id]?.closeDate||'','type="date"')}</div></div>`).join('')}<div class="form-actions"><button class="btn green">儲存全部排程</button></div></form><p class="note warn">未設定排程的課程，前台不得擅自顯示為正式開課。日期僅作公開選課篩選；後端選課截止阻擋須於正式上線前補足。</p></section><section class="card"><h2>課程排程預覽</h2><label>檢視月份 <input type="month" id="calMonth" value="${new Date().toISOString().slice(0,7)}"></label><div id="calPreview"></div><p class="muted">綠色標記代表當日有課程開放；實際資料以左側設定為準。</p></section></div>`;renderCalendar()}
function renderCalendar(){const v=$('#calMonth')?.value;if(!v)return;let [y,m]=v.split('-').map(Number),start=new Date(y,m-1,1).getDay(),count=new Date(y,m,0).getDate(),sched=state.schedules;$('#calPreview').innerHTML=`<div class="calendar-grid" style="margin-top:17px">${['日','一','二','三','四','五','六'].map(x=>`<div class="muted" style="text-align:center">${x}</div>`).join('')}${Array.from({length:start},()=>'<span></span>').join('')}${Array.from({length:count},(_,i)=>{let day=`${v}-${String(i+1).padStart(2,'0')}`,n=sched.filter(x=>x.openDate<=day&&x.closeDate>=day).length;return `<div class="day ${n?'open':''}"><strong>${i+1}</strong>${n?`<small>${n} 門開放</small>`:''}</div>`}).join('')}</div>`}
function renderMembers(){ $('#page').innerHTML=h('學員與權限管理','僅顯示必需的帳號資料；身分證字號不在管理列表揭露')+`<section class="card">${table(['編號','姓名','電子郵件','縣市','服務單位','教師類別','驗證狀態','註冊日期'],state.members.map(m=>`<tr><td>${m.id}</td><td>${esc(m.name)}</td><td>${esc(m.email)}</td><td>${esc(m.county)}</td><td>${esc(m.organization)}</td><td>${esc(m.teacherCategory)}</td><td>${m.emailVerified?'已驗證':'未驗證'}</td><td>${date(m.registeredUtc)}</td></tr>`))}</section><p class="note warn">此版本採單一指定管理員授權。多角色 RBAC、教師帳號停用／核准與敏感個資權限控管尚待建置。</p>`}
function renderQuestions(){$('#page').innerHTML=h('題庫與測驗管理','維護各課程單選題、選項與正確答案','<button class="btn primary" data-edit="question" data-id="0">＋ 新增題目</button>')+`<section class="card">${table(['ID','課程','順序','題目','選項','操作'],state.questions.map(q=>`<tr><td>${q.id}</td><td>${esc(state.courses.find(c=>c.id===q.courseId)?.name||'課程 '+q.courseId)}</td><td>${q.order}</td><td>${esc(q.prompt)}</td><td>${esc((JSON.parse(q.optionsJson)||[]).join(' / '))}</td><td><button class="btn outline" data-edit="question" data-id="${q.id}">編輯</button></td></tr>`))}</section><div id="editor"></div><section class="card" style="margin-top:20px"><h2>近期測驗成績</h2>${table(['學員','課程','成績','提交時間'],state.attempts.slice(0,15).map(x=>`<tr><td>${esc(x.member)}</td><td>${esc(x.course)}</td><td>${x.score}</td><td>${date(x.submittedUtc)}</td></tr>`))}</section>`}
function editQuestion(id){const q=state.questions.find(x=>x.id===id)||{id:0,courseId:state.courses[0]?.id||0,order:state.questions.length+1,prompt:'',optionsJson:'["選項 A","選項 B"]',correctIndex:0};const opts=JSON.parse(q.optionsJson||'[]');$('#editor').innerHTML=`<section class="card" style="margin-top:18px"><h2>${id?'編輯題目':'新增題目'}</h2><form id="questionForm" class="fields"><input type="hidden" name="id" value="${q.id}"><label>所屬課程<select name="courseId">${state.courses.map(c=>`<option value="${c.id}" ${c.id===q.courseId?'selected':''}>${esc(c.name)}</option>`).join('')}</select></label>${f('題目排序','order',q.order,'type="number" min="1" required')}<label class="full">題目內容<textarea name="prompt" required>${esc(q.prompt)}</textarea></label><label class="full">選項（每行一項，2～6 項）<textarea name="options" required>${esc(opts.join('\n'))}</textarea></label>${f('正確答案序號（第 1 項填 1）','correctIndex',q.correctIndex+1,'type="number" min="1" max="6" required')}<div class="form-actions"><button type="button" class="btn outline" data-action="close-editor">取消</button><button class="btn green">儲存題目</button></div></form></section>`;$('#editor').scrollIntoView({behavior:'smooth',block:'nearest'})}
function renderLearning(){ $('#page').innerHTML=h('學習歷程與有效觀看','觀看秒數、測驗最高分與完成條件',`<a class="btn green" href="/api/admin/reports/learning.csv">匯出 CSV</a>`)+`<section class="card">${table(['學員','課程','累計有效秒數','觀看門檻','最高成績','及格門檻','狀態'],state.learning.map(x=>`<tr><td>${esc(x.member)}</td><td>${esc(x.course)}</td><td>${seconds(x.watchedSeconds)}</td><td>${seconds(x.requiredSeconds)}</td><td>${x.bestScore<0?'未測驗':x.bestScore}</td><td>${x.passingScore}</td><td><span class="tag ${x.completed?'':'warn'}">${x.completed?'已完成':'未完成'}</span></td></tr>`))}</section><p class="note">觀看時數沿用既有後端區間去重結果。後台不提供無稽核的人工加時，避免破壞學習證據。</p>`}
function renderCertificates(){let passed=state.learning.filter(x=>x.completed);$('#page').innerHTML=h('研習證明管理','依有效觀看時數與測驗分數查詢符合條件的學員')+`<div class="stats">${stat('符合完課條件',passed.length,'可進入核發檢核')}${stat('未達完課條件',state.learning.length-passed.length,'待完成學習／測驗')}</div><section class="card"><h2>符合資格名冊（尚未正式核發）</h2>${table(['學員','課程','有效觀看','測驗成績','狀態'],passed.map(x=>`<tr><td>${esc(x.member)}</td><td>${esc(x.course)}</td><td>${seconds(x.watchedSeconds)}</td><td>${x.bestScore}</td><td><span class="tag">符合條件</span></td></tr>`))}</section><p class="note warn">前台既有證明是展示用 HTML 列印頁。正式核發需增加證明編號、模板、審核、簽章、撤銷與核發清冊，不能將此名冊當作已核發紀錄。</p>`}
function renderContent(){ $('#page').innerHTML=h('公告、問答集與下載','維護公開公告與常見問答','<div class="pill-row"><button class="btn primary" data-edit="announcement" data-id="0">＋ 新增公告</button><button class="btn green" data-edit="faq" data-id="0">＋ 新增問答</button></div>')+`<div class="two-col"><section class="card"><h2>公告管理</h2>${state.announcements.map(x=>`<div class="mini-card"><strong>${esc(x.title)}</strong><small class="muted">${date(x.publishedUtc)}</small><p>${esc(x.body).slice(0,110)}</p><button class="btn outline" data-edit="announcement" data-id="${x.id}">編輯</button></div>`).join('')||'<p>尚無公告</p>'}</section><section class="card"><h2>常見問答</h2>${state.faqs.map(x=>`<div class="mini-card"><strong>${esc(x.question)}</strong><p>${esc(x.answer).slice(0,130)}</p><button class="btn outline" data-edit="faq" data-id="${x.id}">編輯</button></div>`).join('')||'<p>尚無問答</p>'}</section></div><div id="editor"></div><p class="note warn">ODF 教材及下載檔管理尚未實作；目前前台下載區仍為展示說明檔。</p>`}
function editContent(kind,id){let faq=kind==='faq',arr=faq?state.faqs:state.announcements,x=arr.find(y=>y.id===id)||(faq?{id:0,question:'',answer:''}:{id:0,title:'',body:''});$('#editor').innerHTML=`<section class="card" style="margin-top:18px"><h2>${id?'編輯':'新增'}${faq?'問答':'公告'}</h2><form id="contentForm" data-kind="${kind}" class="fields"><input type="hidden" name="id" value="${x.id}">${f(faq?'常見問題':'公告標題',faq?'question':'title',faq?x.question:x.title,'required')}<label class="full">${faq?'回答':'公告內文'}<textarea name="${faq?'answer':'body'}" required>${esc(faq?x.answer:x.body)}</textarea></label><div class="form-actions"><button type="button" class="btn outline" data-action="close-editor">取消</button><button class="btn green">儲存</button></div></form></section>`;$('#editor').scrollIntoView({behavior:'smooth',block:'nearest'})}
function renderReports(){let x=state.overview;$('#page').innerHTML=h('統計報表與資料匯出','學員完課、測驗紀錄及滿意度問卷',`<a class="btn green" href="/api/admin/reports/learning.csv">下載學習成果 CSV</a>`)+`<div class="stats">${stat('累計選修筆數',x.enrollments,'各門課程選修總次數')}${stat('完課筆數',x.completed,'觀看及測驗均達標')}${stat('測驗提交',x.exams,'保留歷次成績')}${stat('問卷回收',state.surveys.length,'最多顯示最近 500 筆')}</div><div class="two-col"><section class="card"><h2>測驗紀錄</h2>${table(['學員','課程','成績','日期'],state.attempts.slice(0,30).map(a=>`<tr><td>${esc(a.member)}</td><td>${esc(a.course)}</td><td>${a.score}</td><td>${date(a.submittedUtc)}</td></tr>`))}</section><section class="card"><h2>滿意度問卷</h2>${table(['課程','評分','意見','日期'],state.surveys.slice(0,30).map(a=>`<tr><td>${esc(a.course)}</td><td>${a.rating} / 5</td><td>${esc(a.comment)}</td><td>${date(a.submittedUtc)}</td></tr>`))}</section></div><p class="note warn">正式機關報表、MOOCs 欄位規格及 ODF 格式需依驗收規範確認後再提供。</p>`}
function renderSettings(){$('#page').innerHTML=h('系統設定與操作稽核','目前管理帳號與基本操作事件')+`<div class="two-col"><section class="card"><h2>安全與部署</h2><p><b>登入方式：</b>與前台共用會員登入。</p><p><b>管理資格：</b>已驗證且電子郵件符合 NTCU_ADMIN_EMAIL。</p><p><b>CSRF：</b>寫入 API 需要請求驗證權杖。</p><p><b>資料庫：</b>沿用現有設定；正式版應使用 SQL Server 2022。</p><p class="note warn">請在正式環境配置專屬身分／角色管理，不應以單一 Email 白名單作為最終 RBAC。稽核目前為開發用途 JSONL，尚非不可竄改稽核系統。</p></section><section class="card"><h2>近期操作紀錄</h2>${table(['時間','管理員 ID','操作','目標'],state.audit.map(x=>`<tr><td>${date(x.time)}</td><td>${esc(x.memberId)}</td><td>${esc(x.action)}</td><td>${esc(x.target)}</td></tr>`))}</section></div>`}
document.addEventListener('click',e=>{const b=e.target.closest('button');if(!b)return;if(b.dataset.view){view(b.dataset.view);return}if(b.dataset.edit){let id=Number(b.dataset.id);if(b.dataset.edit==='course')editCourse(id);else if(b.dataset.edit==='question')editQuestion(id);else editContent(b.dataset.edit,id)}if(b.dataset.action==='close-editor')$('#editor')?.replaceChildren()});
document.addEventListener('change',e=>{if(e.target.id==='calMonth')renderCalendar()});
document.addEventListener('submit',async e=>{let f=e.target;if(!['courseForm','schedulesForm','questionForm','contentForm'].includes(f.id))return;e.preventDefault();try{let data=formVals(f),resp;
if(f.id==='courseForm'){resp=await api('courses',{id:Number(data.id),name:data.name,category:data.category,description:data.description,durationSeconds:Number(data.durationSeconds),requiredSeconds:Number(data.requiredSeconds),passingScore:Number(data.passingScore),videoUrl:data.videoUrl,published:data.published==='true'})}
if(f.id==='schedulesForm'){let rows=[];for(let c of state.courses){let open=data[`open_${c.id}`],close=data[`close_${c.id}`];if(open||close){if(!open||!close)throw Error(`「${c.name}」請同時填寫開始與截止日期。`);rows.push({courseId:c.id,openDate:open,closeDate:close})}}resp=await api('schedules',rows)}
if(f.id==='questionForm'){let opts=data.options.split('\n').map(x=>x.trim()).filter(Boolean);resp=await api('questions',{id:Number(data.id),courseId:Number(data.courseId),order:Number(data.order),prompt:data.prompt,options:opts,correctIndex:Number(data.correctIndex)-1})}
if(f.id==='contentForm'){resp=await api(f.dataset.kind==='faq'?'faqs':'announcements',{...data,id:Number(data.id)})}
toast(resp?.message||'資料已儲存');view(state.view)
}catch(err){toast(err.message)}});
init();


// 可收合的管理選單；保留原本的 data-view 頁面切換機制
(function setupSidebarToggle(){
  const button = document.getElementById('sidebarToggle');
  if (!button) return;
  const key = 'ntcu-admin-sidebar-collapsed';
  function apply(collapsed) {
    document.body.classList.toggle('sidebar-collapsed', collapsed);
    button.setAttribute('aria-expanded', String(!collapsed));
    const label = collapsed ? '展開左側功能選單' : '收合左側功能選單';
    button.setAttribute('aria-label', label);
    button.title = label;
  }
  let collapsed = false;
  try { collapsed = localStorage.getItem(key) === '1'; } catch (_) {}
  apply(collapsed);
  button.addEventListener('click', () => {
    collapsed = !document.body.classList.contains('sidebar-collapsed');
    apply(collapsed);
    try { localStorage.setItem(key, collapsed ? '1' : '0'); } catch (_) {}
  });
})();

// Role settings: changes are persisted and validated by each server-side API.
async function renderRoles(){
 const [catalog,assigned,members]=await Promise.all([api('roles'),api('assignments'),api('members')]);
 const permissionEntries=Object.entries(catalog.permissions);
 $('#page').innerHTML=h('角色與權限管理','不同身分可擁有不同功能及讀寫權限；所有 API 都會再次驗證。')+`
 <section class="card"><h2>帳號指派角色</h2><p class="muted">管理員帳號必須先註冊並驗證電子郵件，才可以授權。</p>
 ${members.map(m=>`<form class="role-user mini-card" data-member="${m.id}"><b>${esc(m.name)} · ${esc(m.email)}</b><div class="pill-row">${catalog.roles.map(r=>`<label><input type="checkbox" name="role" value="${esc(r.id)}" ${(assigned[m.id]||[]).includes(r.id)?'checked':''}> ${esc(r.name)}</label>`).join('')}</div><button class="btn green" type="submit">儲存指派</button></form>`).join('')}</section>
 <section class="card" style="margin-top:16px"><h2>角色權限設定</h2>${catalog.roles.map(r=>`<form class="role-config mini-card" data-role="${esc(r.id)}"><h3>${esc(r.name)}</h3><div class="permission-grid">${permissionEntries.map(([key,label])=>`<label><input type="checkbox" value="${esc(key)}" name="permission" ${(r.permissions||[]).includes(key)?'checked':''} ${r.id==='system_admin'?'disabled':''}> ${esc(label)}</label>`).join('')}</div>${r.id==='system_admin'?'<p class="muted">系統管理員擁有完整權限，不可修改。</p>':'<button class="btn green" type="submit">儲存角色權限</button>'}</form>`).join('')}</section>`;
}
document.addEventListener('submit',async e=>{
 const form=e.target;if(!form.matches('.role-user,.role-config'))return;e.preventDefault();
 try{
  const data=form.matches('.role-user')?
   await api('assignments',{memberId:Number(form.dataset.member),roles:[...form.querySelectorAll('input[name="role"]:checked')].map(x=>x.value)}):
   await api('roles',{role:form.dataset.role,permissions:[...form.querySelectorAll('input[name="permission"]:checked')].map(x=>x.value)});
  toast(data.message||'權限已儲存');
 }catch(error){toast(error.message)}
});
document.getElementById('adminLogout')?.addEventListener('click',async()=>{
 await apiAuthLogout();location.replace('/admin/login.html');
});
async function apiAuthLogout(){return fetch('/api/admin/auth/logout',{method:'POST',credentials:'same-origin',headers:{'X-CSRF-TOKEN':state.csrf}})}
// UI restriction is supplementary. Server endpoint checks are the authority.
const writePermission={courseForm:'courses.write',schedulesForm:'schedules.write',questionForm:'questions.write',contentForm:'content.write'};
new MutationObserver(()=>{
 const page=document.getElementById('page');if(!page)return;
 page.querySelectorAll('[data-edit]').forEach(button=>{
   const p=button.dataset.edit==='course'?'courses.write':button.dataset.edit==='question'?'questions.write':'content.write';
   if(!can(p)&&!button.classList.contains('hidden'))button.classList.add('hidden');
 });
 Object.entries(writePermission).forEach(([id,permission])=>{
   const form=page.querySelector('#'+id);if(form&&!can(permission)&&!form.classList.contains('hidden'))form.classList.add('hidden');
 });
 page.querySelectorAll('[data-action]').forEach(button=>{
   if(button.dataset.action?.includes('edit')&&!can('content.write')&&!button.classList.contains('hidden'))button.classList.add('hidden');
 });
}).observe(document.getElementById('page'),{subtree:true,childList:true});
