// 學習成果與證明：查詢、人工核發、修改、撤銷、重寄、寄送紀錄與 CSV 匯出（皆寫入循跡紀錄）。
(function(){'use strict';
const toDate=x=>{if(!x)return null;const d=new Date(String(x).endsWith('Z')?x:x+'Z');return isNaN(d)?null:d;};
const fmtDate=x=>{const d=toDate(x);return d?d.toLocaleDateString('zh-TW',{timeZone:'Asia/Taipei'}):'—';};
const fmtTime=x=>{const d=toDate(x);return d?d.toLocaleString('zh-TW',{timeZone:'Asia/Taipei',hour12:false}):'—';};
const isoDate=x=>{const d=toDate(x)||new Date();return d.toLocaleDateString('sv-SE',{timeZone:'Asia/Taipei'});};
const hrs=v=>{const n=Number(v)||0;return (Math.round(n*100)/100)+' 小時';};
const MAIL={pending:['待寄送','warning'],sent:['已寄送','success'],failed:['寄送失敗','danger'],skipped:['未寄送','secondary'],cancelled:['已取消','secondary']};
const SKIP_NOTE='Email 未驗證或為無效網域，系統不寄送。';

function mount(content,{api,esc,message,dialog,closeDialog,can,mode}){
 const canWrite=can('certificates.write'),mailMode=mode==='mail';
 let data={rows:[],courses:[],emailConfigured:true,limited:false},page=1,size=20,timer=0,seq=0;
 content.innerHTML=`<div class="card cm-list-card"><div class="card-body pb-0">
  <div class="d-flex flex-wrap gap-2 align-items-end mb-3">
   <label class="form-label mb-0 flex-grow-1" style="min-width:220px">搜尋<input class="form-control" id="cert-q" type="search" maxlength="100" placeholder="姓名、Email、服務單位、課程編號或名稱"></label>
   <label class="form-label mb-0">課程<select class="form-select" id="cert-course"><option value="">全部課程</option></select></label>
   ${mailMode?'<input type="hidden" id="cert-status" value="issued"><label class="form-label mb-0">寄送狀態<select class="form-select" id="cert-mail"><option value="">全部</option><option value="none">尚未排程</option><option value="pending">待寄送</option><option value="sent">已寄送</option><option value="failed">寄送失敗</option><option value="skipped">未寄送</option></select></label>'
    :'<label class="form-label mb-0">認證狀態<select class="form-select" id="cert-status"><option value="">全部</option><option value="issued">已核發</option><option value="revoked">已撤銷</option></select></label>'}
   <div class="ms-auto d-flex gap-2"><a class="btn btn-outline-primary" id="cert-csv" href="/api/admin/certificates.csv">匯出 CSV</a>${canWrite&&!mailMode?'<button type="button" class="btn btn-primary" id="cert-grant">＋ 人工核發</button>':''}</div>
  </div>
  <div id="cert-note"></div>
  ${mailMode?'<p class="text-muted mb-2">僅列出已核發的研習證明。可依寄送狀態篩選，對「尚未排程」「寄送失敗」或學員表示未收到者點「寄送」立即寄出研習證明通知信；寄送動作會記錄於循跡紀錄。</p>':''}
  <p class="text-muted mb-2"${mailMode?' hidden':''}>學員通過課程後，系統於隔日上午 8 時（台灣時間）以 Email 寄送研習證明通知；學員亦可於「我的課程」下載證明。所有核發、修改、撤銷、重寄與匯出動作皆記錄於循跡紀錄。</p>
  <div id="cert-summary" class="text-muted mb-2" role="status">載入中…</div>
 </div>
 <div class="table-responsive cm-exam-scroll" id="cert-scroll"><table class="table align-middle mb-0"><thead><tr><th>證明編號</th><th>課程</th><th>學員</th><th>通過日期</th><th class="text-end">核定時數</th><th>認證狀態</th><th>證明寄送</th><th class="text-end">操作</th></tr></thead><tbody id="cert-rows"></tbody></table></div>
 <nav class="cm-pager" id="cert-pager" aria-label="證明清單分頁"></nav></div>`;
 const $=s=>content.querySelector(s);

 const params=()=>{const p=new URLSearchParams(),q=$('#cert-q').value.trim(),c=$('#cert-course').value,s=$('#cert-status').value;if(q)p.set('q',q);if(c)p.set('courseId',c);if(s)p.set('status',s);return p.toString();};
 async function load(){
  const my=++seq,qs=params();$('#cert-csv').href='/api/admin/certificates.csv'+(qs?'?'+qs:'');
  try{const d=await api('/api/admin/certificates'+(qs?'?'+qs:''));if(my!==seq||!content.isConnected)return;data=d;fillCourses();page=1;render();}
  catch(e){if(my!==seq||!content.isConnected)return;data.rows=[];$('#cert-summary').textContent='';$('#cert-rows').innerHTML=`<tr><td colspan="8"><div class="alert alert-warning mb-0">${esc(e.message)}</div></td></tr>`;$('#cert-pager').innerHTML='';}
 }
 function fillCourses(){
  const sel=$('#cert-course'),cur=sel.value;
  sel.innerHTML='<option value="">全部課程</option>'+data.courses.map(c=>`<option value="${c.id}">${esc((c.code?c.code+' ':'')+c.name)}</option>`).join('');
  if([...sel.options].some(o=>o.value===cur))sel.value=cur;
 }
 const mailCell=m=>{
  if(!m)return '<span class="text-muted">尚未排程</span>';
  const [t,c]=MAIL[m.status]||[m.status,'secondary'];
  const when=m.status==='sent'?fmtTime(m.sentUtc):m.status==='pending'?'預定 '+fmtTime(m.dueUtc):'';
  return `<span class="badge bg-outline-${c}">${esc(t)}</span>${m.kind==='manual'?' <small class="text-muted">重寄</small>':''}${when?`<div><small class="text-muted">${esc(when)}</small></div>`:''}${m.status==='skipped'?`<div><small class="text-muted">${SKIP_NOTE}</small></div>`:m.error&&m.status!=='sent'?`<div><small class="text-muted">${esc(m.error)}</small></div>`:''}`;
 };
 function render(){
  const mailFilter=mailMode?$('#cert-mail').value:'';
  const all=mailFilter?data.rows.filter(r=>mailFilter==='none'?!r.mail:r.mail?.status===mailFilter):data.rows,pages=Math.max(1,Math.ceil(all.length/size));page=Math.min(Math.max(1,page),pages);
  const start=(page-1)*size,rows=all.slice(start,start+size);
  $('#cert-note').innerHTML=data.emailConfigured?'':'<div class="alert alert-warning">郵件服務（Resend）尚未設定：證明通知會保留在「待寄送」，設定完成後才會寄出。</div>';
  const issued=all.filter(r=>r.status==='issued').length;
  $('#cert-summary').textContent=(mailMode?`共 ${all.length} 筆`:`共 ${all.length} 筆（已核發 ${issued}、已撤銷 ${all.length-issued}）`)+(data.limited?'，僅顯示最新 2000 筆，請用搜尋或課程縮小範圍':'');
  $('#cert-rows').innerHTML=rows.length?rows.map(r=>`<tr>
   <td class="text-nowrap">${r.number?esc(r.number):'—'}</td>
   <td>${esc(r.code)}<div><small class="text-muted">${esc(r.course)}</small></div></td>
   <td>${esc(r.name)}<div><small class="text-muted">${esc(r.email)}${r.organization?'／'+esc(r.organization):''}</small></div></td>
   <td class="text-nowrap">${fmtDate(r.passedUtc)}</td>
   <td class="text-end text-nowrap">${r.status==='issued'?hrs(r.awardedHours):'—'}</td>
   <td>${r.status==='issued'?'<span class="badge bg-outline-success">已核發</span>':`<span class="badge bg-outline-danger">已撤銷</span><div><small class="text-muted">${esc(fmtDate(r.revokedUtc))}　${esc(r.revokeReason||'')}</small></div>`}</td>
   <td>${r.status==='issued'?mailCell(r.mail):'—'}</td>
   <td class="text-end text-nowrap"><button type="button" class="btn btn-sm btn-outline-primary" data-log="${r.enrollmentId}">寄送紀錄</button>${mailMode&&canWrite&&r.status==='issued'?` <button type="button" class="btn btn-sm btn-primary" data-resend="${r.enrollmentId}">${r.mail?.status==='sent'?'重寄':'寄送'}</button>`:''}${!mailMode&&canWrite&&r.status==='issued'?` <button type="button" class="btn btn-sm btn-outline-primary" data-edit="${r.enrollmentId}">修改</button> <button type="button" class="btn btn-sm btn-outline-primary" data-resend="${r.enrollmentId}">重寄</button> <button type="button" class="btn btn-sm btn-outline-danger" data-revoke="${r.enrollmentId}">撤銷</button>`:''}${!mailMode&&canWrite&&r.status==='revoked'?` <button type="button" class="btn btn-sm btn-outline-success" data-regrant="${r.enrollmentId}">重新核發</button>`:''}</td></tr>`).join(''):'<tr><td colspan="8" class="text-muted">沒有符合條件的證明。</td></tr>';
  const nums=[...new Set([1,page-1,page,page+1,pages])].filter(n=>n>=1&&n<=pages).sort((a,b)=>a-b);let last=0;
  $('#cert-pager').innerHTML=`<span class="cm-pager-info">第 ${all.length?start+1:0}–${start+rows.length} 筆，共 ${all.length} 筆</span><label class="cm-pager-size">每頁<select id="cert-size" class="form-select">${[10,20,50,100].map(n=>`<option value="${n}" ${n===size?'selected':''}>${n}</option>`).join('')}</select>筆</label><div class="cm-pager-pages"><button type="button" class="btn btn-outline-primary" data-page="${page-1}" ${page<=1?'disabled':''}>上一頁</button>${nums.map(n=>{const gap=n-last>1?'<span class="cm-pager-gap">…</span>':'';last=n;return gap+`<button type="button" class="btn ${n===page?'btn-primary':'btn-outline-primary'}" data-page="${n}" ${n===page?'aria-current="page"':''}>${n}</button>`;}).join('')}<button type="button" class="btn btn-outline-primary" data-page="${page+1}" ${page>=pages?'disabled':''}>下一頁</button></div>`;
  fit();
 }
 function fit(){const box=$('#cert-scroll'),pager=$('#cert-pager');if(!box||!pager)return;const top=box.getBoundingClientRect().top+window.scrollY;box.style.maxHeight=Math.max(260,window.innerHeight-top-pager.offsetHeight-32)+'px';}
 const find=id=>data.rows.find(r=>r.enrollmentId===id);
 const reasonField=(label,ph)=>`<label class="form-label w-100">${label}<span class="text-danger">*</span><textarea class="form-control" data-reason rows="3" maxlength="500" placeholder="${ph}" required></textarea></label>`;
 const actions=(text,cls='btn-primary')=>`<div class="d-flex justify-content-end gap-2 mt-3"><button type="button" class="btn btn-outline-primary" data-cancel>取消</button><button type="button" class="btn ${cls}" data-ok>${text}</button></div>`;
 function form(html,run){
  const el=dialog(html);el.querySelector('[data-cancel]').onclick=closeDialog;
  const ok=el.querySelector('[data-ok]');
  ok.onclick=async()=>{
   const reason=el.querySelector('[data-reason]');if(reason&&!reason.value.trim()){message('請填寫原因。',true);reason.focus();return;}
   ok.disabled=true;try{const res=await run(el,reason?.value.trim()??'');closeDialog();message(res?.message||'已完成。');if(content.isConnected)await load();}
   catch(e){message(e.message,true);}finally{ok.disabled=false;}
  };
  return el;
 }
 const head=r=>`<dl class="row mb-3"><dt class="col-sm-3">學員</dt><dd class="col-sm-9">${esc(r.name)}　<small class="text-muted">${esc(r.email)}</small></dd><dt class="col-sm-3">課程</dt><dd class="col-sm-9">${esc(r.code)} ${esc(r.course)}</dd>${r.number?`<dt class="col-sm-3">證明編號</dt><dd class="col-sm-9">${esc(r.number)}</dd>`:''}</dl>`;
 const dateHours=(date,hours)=>`<div class="row g-2"><label class="form-label col-sm-6">通過日期<input type="date" class="form-control" data-date value="${date}" max="${isoDate()}"></label><label class="form-label col-sm-6">核定時數<input type="number" class="form-control" data-hours value="${hours}" min="0" max="999" step="0.5"></label></div>`;
 const readDateHours=el=>({passedDate:el.querySelector('[data-date]').value||null,hours:el.querySelector('[data-hours]').value===''?null:Number(el.querySelector('[data-hours]').value)});

 function edit(r){
  form(`<h2>修改研習證明</h2>${head(r)}${dateHours(isoDate(r.passedUtc),Number(r.awardedHours)||0)}${reasonField('修改原因','例如：時數更正、通過日期補正')}${actions('儲存')}`,
   (el,reason)=>api('/api/admin/certificate-update',{enrollmentId:r.enrollmentId,revision:r.revision,...readDateHours(el),reason}));
 }
 function revoke(r){
  form(`<h2>撤銷研習證明</h2>${head(r)}<div class="alert alert-warning">撤銷後學員將無法下載此證明，核定時數歸零，待寄送的通知信也會取消。撤銷後即使學員再次達成條件也不會自動恢復，需由管理者重新核發。</div>${reasonField('撤銷原因','例如：資格不符、重複核發')}${actions('確認撤銷','btn-danger')}`,
   (el,reason)=>api('/api/admin/certificate-revoke',{enrollmentId:r.enrollmentId,revision:r.revision,reason}));
 }
 function resend(r){
  if(!data.emailConfigured){message('郵件服務（Resend）尚未設定，無法寄送。',true);return;}
  form(`<h2>重寄研習證明通知</h2>${head(r)}<p>將立即寄送一封研習證明通知信至 <strong>${esc(r.email)}</strong>。</p><label class="form-label w-100">備註<input class="form-control" data-note maxlength="500" placeholder="選填，例如：學員表示未收到"></label>${actions('寄送')}`,
   el=>api('/api/admin/certificate-resend',{enrollmentId:r.enrollmentId,revision:r.revision,reason:el.querySelector('[data-note]').value.trim()}));
 }
 function regrant(r){
  form(`<h2>重新核發研習證明</h2>${head(r)}<p class="text-muted">原撤銷原因：${esc(r.revokeReason||'—')}</p>${dateHours(isoDate(),Number(r.courseHours)||0)}${reasonField('核發原因','例如：資格補正後重新核發')}${actions('核發')}`,
   (el,reason)=>api('/api/admin/certificate-grant',{enrollmentId:r.enrollmentId,revision:r.revision,...readDateHours(el),reason}));
 }
 async function grant(){
  let courses;try{courses=await api('/api/admin/certificate-courses');}catch(e){message(e.message,true);return;}
  let candidates=[];
  const el=form(`<h2>人工核發研習證明</h2><p class="text-muted">適用於紙本補登、實體研習或系統外完成的學員。清單僅列出已選修但尚未取得證明的學員。</p>
   <label class="form-label w-100">課程<select class="form-select" data-course><option value="">請選擇課程</option>${courses.map(c=>`<option value="${c.id}">${esc((c.code?c.code+' ':'')+c.name)}</option>`).join('')}</select></label>
   <label class="form-label w-100">學員<select class="form-select" data-member disabled><option value="">請先選擇課程</option></select></label>
   <div data-progress class="text-muted small mb-2"></div>
   ${dateHours(isoDate(),'')}${reasonField('核發原因','例如：實體研習簽到完成、紙本補登')}${actions('核發')}`,
   (el,reason)=>{const c=candidates.find(x=>String(x.id)===el.querySelector('[data-member]').value);if(!c)throw new Error('請選擇學員。');
    return api('/api/admin/certificate-grant',{enrollmentId:c.id,revision:c.revision,...readDateHours(el),reason});});
  const member=el.querySelector('[data-member]'),progress=el.querySelector('[data-progress]');
  el.querySelector('[data-course]').onchange=async e=>{
   const id=e.target.value,course=courses.find(c=>String(c.id)===id);candidates=[];progress.textContent='';
   member.disabled=true;member.innerHTML=`<option value="">${id?'載入中…':'請先選擇課程'}</option>`;if(!id)return;
   el.querySelector('[data-hours]').value=course?Number(course.hours)||0:'';
   try{candidates=await api('/api/admin/certificate-candidates?courseId='+id);}catch(err){message(err.message,true);return;}
   if(e.target.value!==id)return;
   member.innerHTML=candidates.length?'<option value="">請選擇學員</option>'+candidates.map(c=>`<option value="${c.id}">${esc(c.name)}（${esc(c.email)}）${c.revoked?'－曾撤銷':''}</option>`).join(''):'<option value="">此課程沒有可核發的學員</option>';
   member.disabled=!candidates.length;
  };
  member.onchange=()=>{const c=candidates.find(x=>String(x.id)===member.value);if(!c){progress.textContent='';return;}
   const pct=c.required?Math.min(100,Math.round(c.watched*100/c.required)):100;
   progress.textContent=`觀看進度 ${pct}%　最佳成績 ${c.bestScore>=0?c.bestScore+' 分':'未應試'}　${c.organization||''}`;};
 }
 async function log(r){
  const el=dialog(`<h2>寄送紀錄</h2>${head(r)}<div data-body class="text-muted">載入中…</div>`);
  try{
   const list=await api('/api/admin/certificate-deliveries?enrollmentId='+r.enrollmentId);if(!el.isConnected)return;
   el.querySelector('[data-body]').outerHTML=list.length?`<div class="table-responsive"><table class="table align-middle"><thead><tr><th>類型</th><th>狀態</th><th>收件人</th><th>預定時間</th><th>寄出時間</th><th class="text-center">嘗試</th><th>說明</th></tr></thead><tbody>${list.map(d=>{const [t,c]=MAIL[d.status]||[d.status,'secondary'];return `<tr><td>${d.kind==='manual'?'人工重寄':'自動寄送'}</td><td><span class="badge bg-outline-${c}">${esc(t)}</span></td><td>${esc(d.emailTo)}</td><td class="text-nowrap">${fmtTime(d.dueUtc)}</td><td class="text-nowrap">${fmtTime(d.sentUtc)}</td><td class="text-center">${d.attempts}</td><td><small>${esc(d.status==='skipped'?SKIP_NOTE:d.error||'')}</small></td></tr>`;}).join('')}</tbody></table></div>`:'<p class="text-muted">尚無寄送紀錄。通過日期超過 3 天的歷史資料不會自動補寄，如需通知請使用「重寄」。</p>';
  }catch(e){el.querySelector('[data-body]').innerHTML=`<div class="alert alert-warning mb-0">${esc(e.message)}</div>`;}
 }

 $('#cert-q').oninput=()=>{clearTimeout(timer);timer=setTimeout(load,300);};
 $('#cert-course').onchange=load;$('#cert-status').onchange=load;$('#cert-mail')?.addEventListener('change',()=>{page=1;render();});
 $('#cert-grant')?.addEventListener('click',grant);
 $('#cert-pager').onclick=e=>{const b=e.target.closest('[data-page]');if(!b||b.disabled)return;page=Number(b.dataset.page);render();$('#cert-scroll').scrollTop=0;};
 $('#cert-pager').onchange=e=>{if(e.target.id!=='cert-size')return;size=Number(e.target.value);page=1;render();};
 $('#cert-rows').onclick=e=>{
  const b=e.target.closest('button');if(!b)return;
  const id=Number(b.dataset.log||b.dataset.edit||b.dataset.resend||b.dataset.revoke||b.dataset.regrant),r=find(id);if(!r)return;
  if(b.dataset.log)log(r);else if(b.dataset.edit)edit(r);else if(b.dataset.resend)resend(r);else if(b.dataset.revoke)revoke(r);else if(b.dataset.regrant)regrant(r);
 };
 const onResize=()=>{if(!content.isConnected){window.removeEventListener('resize',onResize);return;}fit();};
 window.addEventListener('resize',onResize);
 return load();
}
window.NtcuCertificates={mount};
})();
