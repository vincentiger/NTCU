// 學員管理：學員清單（授權狀態、搜尋、篩選、CSV）、學習紀錄、停權／復權；以及「角色與稽核」的學員註冊審核卡片。
(function(){'use strict';
const fmtDate=x=>{if(!x)return '—';const d=new Date(String(x).endsWith('Z')?x:x+'Z');return isNaN(d)?'—':d.toLocaleDateString('zh-TW');};
const fmtTime=s=>{s=Math.max(0,Number(s)||0);const h=Math.floor(s/3600),m=Math.round(s%3600/60);return h?`${h} 小時 ${m} 分`:`${m} 分`;};
const csvCell=v=>{v=String(v??'');if(/^[=+\-@]/.test(v))v="'"+v;return /[",\n\r']/.test(v)?'"'+v.replace(/"/g,'""')+'"':v;};
const STATUS={Approved:['已授權','success'],Pending:['待核可','warning'],Rejected:['未通過','secondary'],Suspended:['已停權','danger']};
const SUSPEND_REASONS=[['violation','違反平台使用規範'],['identity','註冊資料不實或冒用身分'],['security','帳號安全疑慮（疑似遭盜用或共用）'],['other','其他']];
const statusBadge=(s,esc)=>{const [t,c]=STATUS[s]||[s||'—','secondary'];return `<span class="badge bg-outline-${c}">${esc(t)}</span>`;};

function mount(content,{api,esc,message,dialog,closeDialog,can}){
 const canLearning=can('learning.read'),canManage=can('members.manage');
 let rows=[],timer=0,seq=0,page=1,size=20;
 content.innerHTML=`<div class="card cm-list-card"><div class="card-body pb-0">
  <div class="d-flex flex-wrap gap-2 align-items-end mb-3">
   <label class="form-label mb-0 flex-grow-1" style="min-width:220px">搜尋<input class="form-control" id="students-q" type="search" maxlength="100" placeholder="姓名、Email、服務單位或縣市"></label>
   <label class="form-label mb-0">授權狀態<select class="form-select" id="students-status"><option value="">全部</option><option value="Approved">已授權</option><option value="Pending">待核可</option><option value="Suspended">已停權</option><option value="Rejected">未通過</option></select></label>
   <label class="form-label mb-0">帳號類型<select class="form-select" id="students-kind"><option value="learner">學員</option><option value="all">全部</option><option value="admin">後台帳號</option></select></label>
   <label class="form-label mb-0">信箱驗證<select class="form-select" id="students-verified"><option value="">全部</option><option value="1">已驗證</option><option value="0">未驗證</option></select></label>
   <button type="button" class="btn btn-outline-primary ms-auto" id="students-csv">匯出 CSV</button>
  </div>
  <div id="students-summary" class="text-muted mb-2" role="status">載入中…</div>
  </div>
  <div class="table-responsive cm-exam-scroll" id="students-list"></div>
  <nav class="cm-pager" id="students-pager" aria-label="學員清單分頁"></nav></div>`;
 const $=s=>content.querySelector(s);

 async function load(){
  const my=++seq,q=$('#students-q').value.trim();
  try{const data=await api('/api/admin/members'+(q?'?q='+encodeURIComponent(q):''));if(my!==seq||!content.isConnected)return;rows=data;render();}
  catch(e){if(my!==seq||!content.isConnected)return;rows=[];$('#students-summary').textContent='';$('#students-list').innerHTML=`<div class="alert alert-warning m-3">${esc(e.message)}</div>`;$('#students-pager').innerHTML='';}
 }
 function filtered(){
  const kind=$('#students-kind').value,ver=$('#students-verified').value,st=$('#students-status').value;
  return rows.filter(r=>(kind==='all'||(kind==='admin')===!!r.adminAccount)&&(ver===''||String(+!!r.emailVerified)===ver)&&(st===''||r.learnerStatus===st));
 }
 function render(){
  const list=filtered(),pending=rows.filter(r=>!r.adminAccount&&r.learnerStatus==='Pending').length;
  $('#students-summary').innerHTML=esc(`共 ${list.length} 位`+(rows.length>=500?'（僅顯示最近註冊的 500 位，請用搜尋縮小範圍）':''))+
   (pending?`　<a href="#roles">${pending} 位待核可，前往「角色與稽核」審核</a>`:'');
  const pages=Math.max(1,Math.ceil(list.length/size));if(page>pages)page=pages;const start=(page-1)*size,shown=list.slice(start,start+size);
  const nums=[...new Set([1,page-1,page,page+1,pages])].filter(n=>n>=1&&n<=pages).sort((a,b)=>a-b);let last=0;
  $('#students-pager').innerHTML=`<span class="cm-pager-info">第 ${list.length?start+1:0}–${start+shown.length} 筆，共 ${list.length.toLocaleString()} 筆</span><label class="cm-pager-size">每頁<select id="students-size" class="form-select">${[10,20,50,100].map(n=>`<option value="${n}" ${n===size?'selected':''}>${n}</option>`).join('')}</select>筆</label><div class="cm-pager-pages"><button type="button" class="btn btn-outline-primary" data-page="${page-1}" ${page<=1?'disabled':''}>上一頁</button>${nums.map(n=>{const gap=n-last>1?'<span class="cm-pager-gap">…</span>':'';last=n;return gap+`<button type="button" class="btn ${n===page?'btn-primary':'btn-outline-primary'}" data-page="${n}" ${n===page?'aria-current="page"':''}>${n}</button>`;}).join('')}<button type="button" class="btn btn-outline-primary" data-page="${page+1}" ${page>=pages?'disabled':''}>下一頁</button></div>`;
  if(!list.length){$('#students-list').innerHTML='<p class="text-muted text-center py-4 mb-0">沒有符合條件的學員。</p>';fit();return;}
  $('#students-list').innerHTML=`<table class="table align-middle mb-0"><thead><tr><th>姓名</th><th>授權狀態</th><th>Email</th><th>縣市／服務單位</th><th class="text-center">選課</th><th class="text-center">已完成</th><th>註冊日期</th><th class="text-end">操作</th></tr></thead><tbody>${shown.map(r=>`<tr>
   <td>${esc(r.name)}${r.adminAccount?' <span class="badge bg-outline-secondary">後台帳號</span>':''}</td>
   <td>${r.adminAccount?'—':statusBadge(r.learnerStatus,esc)}${!r.adminAccount&&r.learnerStatusReason&&r.learnerStatus!=='Approved'?`<div><small class="text-muted">${esc(r.learnerStatusReason)}</small></div>`:''}</td>
   <td>${esc(r.email)}${r.emailVerified?'':' <span class="badge bg-outline-warning">未驗證</span>'}</td>
   <td>${esc(r.county)}${r.county&&r.organization?'／':''}${esc(r.organization)}</td>
   <td class="text-center">${r.enrolled}</td><td class="text-center">${r.completed}</td>
   <td>${fmtDate(r.registeredUtc)}</td>
   <td class="text-end text-nowrap"><button type="button" class="btn btn-sm btn-outline-primary" data-student="${r.id}">學習紀錄</button>${canManage&&!r.adminAccount&&r.learnerStatus==='Approved'?` <button type="button" class="btn btn-sm btn-outline-danger" data-suspend="${r.id}">停權</button>`:''}${canManage&&!r.adminAccount&&r.learnerStatus==='Suspended'?` <button type="button" class="btn btn-sm btn-outline-success" data-restore="${r.id}">復權</button>`:''}</td></tr>`).join('')}</tbody></table>`;
  fit();
 }
 async function detail(id){
  const r=rows.find(x=>x.id===id);if(!r)return;
  const el=dialog(`<h2>${esc(r.name)}</h2><dl class="row mb-3">
   <dt class="col-sm-3">授權狀態</dt><dd class="col-sm-9">${r.adminAccount?'後台帳號':statusBadge(r.learnerStatus,esc)}${r.learnerStatusReason?`　<span class="text-muted">${esc(r.learnerStatusReason)}</span>`:''}${r.learnerStatusUtc?`　<small class="text-muted">${fmtDate(r.learnerStatusUtc)}</small>`:''}</dd>
   <dt class="col-sm-3">Email</dt><dd class="col-sm-9">${esc(r.email)}　${r.emailVerified?'已驗證':'未驗證'}</dd>
   <dt class="col-sm-3">縣市／服務單位</dt><dd class="col-sm-9">${esc(r.county)||'—'}／${esc(r.organization)||'—'}</dd>
   <dt class="col-sm-3">教師類別</dt><dd class="col-sm-9">${esc(r.teacherCategory)||'—'}</dd>
   <dt class="col-sm-3">註冊日期</dt><dd class="col-sm-9">${fmtDate(r.registeredUtc)}</dd></dl>
   <h3 class="small-title">選課與學習進度</h3><div id="student-learning" role="status">${canLearning?'載入中…':'<p class="text-muted">您的角色沒有「學習歷程：檢視」權限，無法查看選課紀錄。</p>'}</div>`);
  if(!canLearning)return;
  const box=el.querySelector('#student-learning');
  try{
   const list=await api('/api/admin/learning?memberId='+id);if(!box.isConnected)return;
   if(!list.length){box.innerHTML='<p class="text-muted mb-0">尚未選修任何課程。</p>';return;}
   box.innerHTML=`<div class="table-responsive"><table class="table align-middle"><thead><tr><th>課程</th><th>選課日期</th><th>觀看進度</th><th>測驗成績</th><th>狀態</th></tr></thead><tbody>${list.map(e=>{
    const pct=e.requiredSeconds>0?Math.min(100,Math.round(e.watchedSeconds*100/e.requiredSeconds)):100;
    const score=e.bestScore<0?'未應試':`${e.bestScore} 分（及格 ${e.passingScore}）`;
    const status=e.completed?'<span class="badge bg-outline-success">已完成</span>':(e.watchedSeconds>0||e.bestScore>=0)?'<span class="badge bg-outline-primary">學習中</span>':'<span class="badge bg-outline-secondary">未開始</span>';
    return `<tr><td>${esc(e.code?e.code+'｜':'')}${esc(e.course)}</td><td>${fmtDate(e.enrolledUtc)}</td>
     <td><div class="progress" style="height:6px;min-width:90px" role="progressbar" aria-valuenow="${pct}" aria-valuemin="0" aria-valuemax="100" aria-label="觀看進度"><div class="progress-bar" style="width:${pct}%"></div></div><small class="text-muted">${pct}%・${fmtTime(e.watchedSeconds)}／${fmtTime(e.requiredSeconds)}</small></td>
     <td>${score}</td><td>${status}${e.passedUtc?`<div><small class="text-muted">通過 ${fmtDate(e.passedUtc)}</small></div>`:''}</td></tr>`;}).join('')}</tbody></table></div>`;
  }catch(e){if(box.isConnected)box.innerHTML=`<div class="alert alert-warning mb-0">${esc(e.message)}</div>`;}
 }
 function changeStatus(id,suspend){
  const r=rows.find(x=>x.id===id);if(!r)return;
  const el=dialog(suspend?`<h2>停權：${esc(r.name)}</h2><p class="text-muted">停權後該學員目前的登入立即失效，也無法再登入；學習紀錄會保留，之後可以復權。</p>
   <form id="status-form"><fieldset class="mb-3"><legend class="form-label">停權原因</legend>${SUSPEND_REASONS.map(([k,t],i)=>`<div class="form-check"><input class="form-check-input" type="radio" name="reason" id="sr-${k}" value="${k}"${i===0?' checked':''}><label class="form-check-label" for="sr-${k}">${esc(t)}${k==='other'?'（請在下方填寫）':''}</label></div>`).join('')}</fieldset>
   <label class="form-label d-block">說明<span id="status-note-hint">（選填）</span><textarea class="form-control" name="note" rows="3" maxlength="400"></textarea></label>
   <p role="alert" class="text-danger" id="status-error"></p>
   <div class="d-flex justify-content-end gap-2"><button type="button" class="btn btn-outline-secondary" data-cancel>取消</button><button type="submit" class="btn btn-danger">確認停權</button></div></form>`
  :`<h2>復權：${esc(r.name)}</h2><p>目前停權原因：${esc(r.learnerStatusReason||'—')}</p><p class="text-muted">復權後學員可以重新登入。</p>
   <form id="status-form"><label class="form-label d-block">說明（選填）<textarea class="form-control" name="note" rows="3" maxlength="400"></textarea></label>
   <p role="alert" class="text-danger" id="status-error"></p>
   <div class="d-flex justify-content-end gap-2"><button type="button" class="btn btn-outline-secondary" data-cancel>取消</button><button type="submit" class="btn btn-primary">確認復權</button></div></form>`);
  const form=el.querySelector('#status-form');
  el.querySelector('[data-cancel]').onclick=closeDialog;
  form.addEventListener('change',()=>{const hint=el.querySelector('#status-note-hint');if(hint)hint.textContent=form.elements.reason?.value==='other'?'（必填）':'（選填）';});
  form.onsubmit=async e=>{
   e.preventDefault();const err=el.querySelector('#status-error');err.textContent='';
   const reasonCode=suspend?form.elements.reason.value:null,note=form.elements.note.value.trim();
   if(suspend&&reasonCode==='other'&&!note){err.textContent='選擇「其他」時請填寫停權原因。';form.elements.note.focus();return;}
   const btn=form.querySelector('[type=submit]');btn.disabled=true;
   try{const res=await api('/api/admin/learner-status',{memberId:id,suspend,reasonCode,note});closeDialog();message(res.message);if(content.isConnected)await load();}
   catch(x){err.textContent=x.message;}finally{btn.disabled=false;}
  };
 }
 function exportCsv(){
  const list=filtered();if(!list.length){message('沒有可匯出的資料。',true);return;}
  const head=['姓名','授權狀態','狀態原因','Email','信箱驗證','縣市','服務單位','教師類別','選課數','完成數','註冊日期','帳號類型'];
  const body=list.map(r=>[r.name,r.adminAccount?'':(STATUS[r.learnerStatus]?.[0]||r.learnerStatus),r.adminAccount?'':r.learnerStatusReason,r.email,r.emailVerified?'已驗證':'未驗證',r.county,r.organization,r.teacherCategory,r.enrolled,r.completed,fmtDate(r.registeredUtc),r.adminAccount?'後台帳號':'學員'].map(csvCell).join(','));
  const blob=new Blob(['﻿'+[head.join(','),...body].join('\r\n')],{type:'text/csv;charset=utf-8'});
  const a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download=`學員清單_${new Date().toISOString().slice(0,10)}.csv`;document.body.append(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(a.href),1000);
 }
 $('#students-q').addEventListener('input',()=>{clearTimeout(timer);timer=setTimeout(()=>{page=1;load();},300);});
 for(const id of ['#students-kind','#students-verified','#students-status'])$(id).onchange=()=>{page=1;render();};
 function fit(){const box=$('#students-list'),pager=$('#students-pager');if(!box||!pager)return;const top=box.getBoundingClientRect().top+window.scrollY;box.style.maxHeight=Math.max(260,window.innerHeight-top-pager.offsetHeight-24)+'px';}
 $('#students-pager').onclick=e=>{const b=e.target.closest('[data-page]');if(!b||b.disabled)return;page=Number(b.dataset.page);render();$('#students-list').scrollTop=0;};
 $('#students-pager').onchange=e=>{if(e.target.id!=='students-size')return;size=Number(e.target.value);page=1;render();};
 const onResize=()=>{if(!content.isConnected){window.removeEventListener('resize',onResize);return;}fit();};
 window.addEventListener('resize',onResize);
 $('#students-csv').onclick=exportCsv;
 $('#students-list').addEventListener('click',e=>{
  const b=e.target.closest('[data-student],[data-suspend],[data-restore]');if(!b)return;
  if(b.dataset.student)detail(Number(b.dataset.student));
  else changeStatus(Number(b.dataset.suspend||b.dataset.restore),!!b.dataset.suspend);
 });
 return load();
}

// 「角色與稽核」頁的學員註冊審核。
async function reviewCard(box,{api,esc,message,date}){
 let items;
 try{items=await api('/api/admin/learner-registrations');}catch(e){box.innerHTML=`<div class="alert alert-warning">${esc(e.message)}</div>`;return;}
 if(!box.isConnected)return;
 const pending=items.filter(x=>x.status==='Pending').length;
 box.innerHTML=`<div class="card mb-4"><div class="card-body"><h2 class="small-title">學員註冊審核 <span class="badge bg-primary">${pending} 筆待核可</span></h2>
  <p class="text-muted">學員須完成 Email 驗證並經核可後才能登入；退回時請填寫原因。未通過的申請之後仍可改為核可。</p>
  <div class="table-responsive"><table class="table align-middle"><thead><tr><th>學員</th><th>縣市／服務單位</th><th>申請時間／狀態</th><th>審核</th></tr></thead><tbody>${items.map(m=>`<tr data-learner="${m.id}">
   <td><strong>${esc(m.name)}</strong><div>${esc(m.email)}</div><div>${m.emailVerified?'<span class="badge bg-outline-success">Email 已驗證</span>':'<span class="badge bg-outline-warning">Email 未驗證</span>'}</div></td>
   <td>${esc(m.county)||'—'}／${esc(m.organization)||'—'}<div class="text-muted">${esc(m.teacherCategory)}</div></td>
   <td>${esc(date(m.registeredUtc))}<div class="mt-2">${statusBadge(m.status,esc)}</div>${m.status==='Rejected'&&m.reason?`<div class="text-muted">${esc(m.reason)}</div>`:''}</td>
   <td>${m.status==='Pending'?`<label class="form-label d-block">審核備註（退回必填）<input class="form-control" data-learner-reason maxlength="500"></label>`:''}
    <div class="d-flex justify-content-end gap-2">${m.status==='Pending'?`<button type="button" class="btn btn-outline-danger" data-learner-reject="${m.id}">退回</button>`:''}<button type="button" class="btn btn-primary" data-learner-approve="${m.id}">${m.status==='Pending'?'核可':'改為核可'}</button></div></td></tr>`).join('')||'<tr><td colspan="4">目前沒有待審核的學員註冊。</td></tr>'}</tbody></table></div></div></div>`;
 box.querySelectorAll('[data-learner-approve],[data-learner-reject]').forEach(button=>button.onclick=async()=>{
  const row=button.closest('tr'),approve=!!button.dataset.learnerApprove,id=Number(button.dataset.learnerApprove||button.dataset.learnerReject);
  const reason=(row.querySelector('[data-learner-reason]')?.value||'').trim();
  if(!approve&&!reason){message('退回申請時請填寫原因。',true);row.querySelector('[data-learner-reason]')?.focus();return;}
  row.querySelectorAll('button').forEach(b=>b.disabled=true);
  try{const res=await api('/api/admin/learner-review',{memberId:id,approve,reason});message(res.message);if(box.isConnected)await reviewCard(box,{api,esc,message,date});}
  catch(e){message(e.message,true);row.querySelectorAll('button').forEach(b=>b.disabled=false);}
 });
}
window.NtcuStudents={mount,reviewCard};
})();
