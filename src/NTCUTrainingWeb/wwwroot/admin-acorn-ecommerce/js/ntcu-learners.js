// 學員管理第二層：學員選課維護、線上修課時數、線上考試歷程（查詢、分頁、CSV；異動皆需原因並寫入循跡紀錄）。
(function(){'use strict';
const toDate=x=>{if(!x)return null;const d=new Date(String(x).endsWith('Z')?x:x+'Z');return isNaN(d)?null:d;};
const fmtDate=x=>{const d=toDate(x);return d?d.toLocaleDateString('zh-TW',{timeZone:'Asia/Taipei'}):'—';};
const fmtTime=x=>{const d=toDate(x);return d?d.toLocaleString('zh-TW',{timeZone:'Asia/Taipei',hour12:false}):'—';};
const today=(days=0)=>new Date(Date.now()+days*864e5).toLocaleDateString('sv-SE',{timeZone:'Asia/Taipei'});
const mins=s=>Math.round((Number(s)||0)/60*10)/10;
const STATUS={passed:['已通過','success'],progress:['研習中','primary'],revoked:['證明已撤銷','danger']};
const MODES={
 enrollments:{api:'/api/admin/enrollments',csv:'/api/admin/enrollments.csv',label:'選課清單',cols:['學員','課程','選課日期','觀看進度','最佳成績','狀態','操作'],
  note:'可替已核可的學員加選課程；已有觀看、測驗、問卷或完課紀錄的選課不可刪除，以保留學習歷程。'},
 hours:{api:'/api/admin/enrollments',csv:'/api/admin/enrollments.csv',csvView:'hours',label:'修課時數',cols:['學員','課程','系統觀看','人工調整','認列／應修','核定時數','狀態','操作'],
  note:'認列分鐘＝系統觀看＋人工調整。適用於實體研習補登或系統異常補正；調整後若已達觀看與測驗條件，系統會自動判定通過並排程寄送證明。已通過的選課不可調整。'},
 attempts:{api:'/api/admin/exam-attempts',csv:'/api/admin/exam-attempts.csv',label:'作答紀錄',cols:['交卷時間','學員','課程','分數','操作'],
  note:'刪除作答會重新計算該學員的最佳成績；已通過課程的作答不可刪除，需先撤銷證明。'}
};

function mount(content,{api,esc,message,dialog,closeDialog,can,mode='enrollments'}){
 const cfg=MODES[mode]||MODES.enrollments,canWrite=can('learning.write'),attempts=mode==='attempts';
 let rows=[],total=0,page=1,size=20,seq=0,timer=0,courses=[];
 content.innerHTML=`<div class="card cm-list-card"><div class="card-body pb-0">
  <div class="d-flex flex-wrap gap-2 align-items-end mb-3">
   <label class="form-label mb-0 flex-grow-1" style="min-width:220px">搜尋<input class="form-control" id="lr-q" type="search" maxlength="100" placeholder="姓名、Email、服務單位、課程編號或名稱"></label>
   <label class="form-label mb-0">課程<select class="form-select" id="lr-course" style="max-width:260px"><option value="">全部課程</option></select></label>
   ${attempts?`<label class="form-label mb-0">起日<input class="form-control" id="lr-from" type="date"></label><label class="form-label mb-0">迄日<input class="form-control" id="lr-to" type="date"></label>`
    :`<label class="form-label mb-0">狀態<select class="form-select" id="lr-status"><option value="">全部</option><option value="progress">研習中</option><option value="passed">已通過</option><option value="revoked">證明已撤銷</option></select></label>`}
   <div class="ms-auto d-flex gap-2"><button type="button" class="btn btn-outline-primary" id="lr-reset">清除條件</button><a class="btn btn-outline-primary" id="lr-csv" href="${cfg.csv}">匯出 CSV</a>${canWrite&&mode==='enrollments'?'<button type="button" class="btn btn-primary" id="lr-add">＋ 加選課程</button>':''}</div>
  </div>
  <p class="text-muted mb-2">${cfg.note}${canWrite?'':' 目前帳號僅有查詢權限。'}</p>
  <div id="lr-summary" class="text-muted mb-2" role="status">載入中…</div>
 </div>
 <div class="table-responsive cm-exam-scroll" id="lr-scroll"><table class="table align-middle mb-0"><thead><tr>${cfg.cols.map(c=>`<th${['最佳成績','分數','系統觀看','人工調整','認列／應修','核定時數'].includes(c)?' class="text-end"':c==='操作'?' class="text-end"':''}>${c}</th>`).join('')}</tr></thead><tbody id="lr-rows"></tbody></table></div>
 <nav class="cm-pager" id="lr-pager" aria-label="${cfg.label}分頁"></nav></div>`;
 const $=s=>content.querySelector(s);

 const params=()=>{const p=new URLSearchParams();for(const[k,id]of[['q','#lr-q'],['courseId','#lr-course'],['status','#lr-status'],['from','#lr-from'],['to','#lr-to']]){const el=$(id);const v=el?.value.trim();if(v)p.set(k,v);}return p;};
 async function options(){
  try{const o=await api('/api/admin/learner-record-options');if(!content.isConnected)return;courses=o.courses;
   $('#lr-course').innerHTML='<option value="">全部課程</option>'+courses.map(c=>`<option value="${c.id}">${esc((c.code?c.code+' ':'')+c.name)}${c.archived?'（已封存）':''}</option>`).join('');}
  catch{/* 課程選單載入失敗時仍可用關鍵字查詢 */}
 }
 async function load(){
  const my=++seq,p=params(),csv=new URLSearchParams(p);if(cfg.csvView)csv.set('view',cfg.csvView);
  $('#lr-csv').href=cfg.csv+(csv.size?'?'+csv:'');
  p.set('page',page);p.set('size',size);$('#lr-summary').textContent='查詢中…';
  try{const d=await api(cfg.api+'?'+p);if(my!==seq||!content.isConnected)return;rows=d.rows;total=d.total;page=d.page;render();}
  catch(e){if(my!==seq||!content.isConnected)return;rows=[];total=0;$('#lr-summary').textContent='';$('#lr-rows').innerHTML=`<tr><td colspan="${cfg.cols.length}"><div class="alert alert-warning mb-0">${esc(e.message)}</div></td></tr>`;$('#lr-pager').innerHTML='';}
 }
 const who=r=>`${esc(r.name)}<div><small class="text-muted">${esc(r.email)}${r.organization?'／'+esc(r.organization):''}</small></div>`;
 const course=r=>`${esc(r.code||'')}<div><small class="text-muted">${esc(r.course)}</small></div>`;
 const badge=r=>{const[t,c]=STATUS[r.status]||[r.status,'secondary'];return `<span class="badge bg-outline-${c}">${t}</span>${r.passedUtc?`<div><small class="text-muted">${fmtDate(r.passedUtc)}</small></div>`:''}`;};
 const score=r=>r.bestScore>=0?`${r.bestScore} 分`:'<span class="text-muted">未應試</span>';
 const pct=r=>r.requiredSeconds?Math.min(100,Math.round(r.effectiveSeconds*100/r.requiredSeconds)):100;
 const btn=(attr,id,text,cls='outline-primary')=>`<button type="button" class="btn btn-sm btn-${cls}" data-${attr}="${id}">${text}</button>`;
 function cells(r,i){
  if(mode==='enrollments')return `<td>${who(r)}</td><td>${course(r)}</td><td class="text-nowrap">${fmtDate(r.enrolledUtc)}</td>
   <td style="min-width:140px"><div class="progress" style="height:6px" aria-hidden="true"><div class="progress-bar" style="width:${pct(r)}%"></div></div><small class="text-muted">${pct(r)}%（${mins(r.effectiveSeconds)}／${mins(r.requiredSeconds)} 分）</small></td>
   <td class="text-end text-nowrap">${score(r)}</td><td>${badge(r)}</td><td class="text-end text-nowrap">${canWrite&&r.status==='progress'&&!r.watchedSeconds&&!r.adjustedSeconds&&r.bestScore<0?btn('remove',i,'刪除','outline-danger'):''}</td>`;
  if(mode==='hours')return `<td>${who(r)}</td><td>${course(r)}</td><td class="text-end text-nowrap">${mins(r.watchedSeconds)} 分</td>
   <td class="text-end text-nowrap">${r.adjustedSeconds?`${r.adjustedSeconds>0?'+':''}${mins(r.adjustedSeconds)} 分`:'—'}</td>
   <td class="text-end text-nowrap">${mins(r.effectiveSeconds)}／${mins(r.requiredSeconds)} 分</td><td class="text-end text-nowrap">${r.status==='passed'?(Number(r.awardedHours)||0)+' 小時':'—'}</td>
   <td>${badge(r)}</td><td class="text-end text-nowrap">${canWrite&&r.status==='progress'?btn('hours',i,'調整時數'):''}</td>`;
  return `<td class="text-nowrap">${fmtTime(r.submittedUtc)}</td><td>${who(r)}</td><td>${course(r)}</td>
   <td class="text-end text-nowrap">${r.score} 分 <span class="badge bg-outline-${r.score>=r.passingScore?'success':'secondary'}">${r.score>=r.passingScore?'及格':'未及格'}</span><div><small class="text-muted">及格 ${r.passingScore} 分</small></div></td>
   <td class="text-end text-nowrap">${canWrite?btn('delete',i,'刪除','outline-danger'):''}</td>`;
 }
 function render(){
  const pages=Math.max(1,Math.ceil(total/size)),start=(page-1)*size;
  $('#lr-summary').textContent=`共 ${total.toLocaleString()} 筆`;
  $('#lr-rows').innerHTML=rows.length?rows.map((r,i)=>`<tr>${cells(r,i)}</tr>`).join(''):`<tr><td colspan="${cfg.cols.length}" class="text-center text-muted py-4">查無符合條件的${cfg.label}</td></tr>`;
  const nums=[...new Set([1,page-1,page,page+1,pages])].filter(n=>n>=1&&n<=pages).sort((a,b)=>a-b);let last=0;
  $('#lr-pager').innerHTML=`<span class="cm-pager-info">第 ${total?start+1:0}–${start+rows.length} 筆，共 ${total.toLocaleString()} 筆</span><label class="cm-pager-size">每頁<select id="lr-size" class="form-select">${[10,20,50,100].map(n=>`<option value="${n}" ${n===size?'selected':''}>${n}</option>`).join('')}</select>筆</label><div class="cm-pager-pages"><button type="button" class="btn btn-outline-primary" data-page="${page-1}" ${page<=1?'disabled':''}>上一頁</button>${nums.map(n=>{const gap=n-last>1?'<span class="cm-pager-gap">…</span>':'';last=n;return gap+`<button type="button" class="btn ${n===page?'btn-primary':'btn-outline-primary'}" data-page="${n}" ${n===page?'aria-current="page"':''}>${n}</button>`;}).join('')}<button type="button" class="btn btn-outline-primary" data-page="${page+1}" ${page>=pages?'disabled':''}>下一頁</button></div>`;
  fit();
 }
 function fit(){const box=$('#lr-scroll'),pager=$('#lr-pager');if(!box||!pager)return;const top=box.getBoundingClientRect().top+window.scrollY;box.style.maxHeight=Math.max(260,window.innerHeight-top-pager.offsetHeight-32)+'px';}

 const reasonField=(label,ph)=>`<label class="form-label w-100">${label}<span class="text-danger">*</span><textarea class="form-control" data-reason rows="3" maxlength="500" placeholder="${ph}" required></textarea></label>`;
 const actions=(text,cls='btn-primary')=>`<div class="d-flex justify-content-end gap-2 mt-3"><button type="button" class="btn btn-outline-primary" data-cancel>取消</button><button type="button" class="btn ${cls}" data-ok>${text}</button></div>`;
 const head=r=>`<dl class="row mb-3"><dt class="col-sm-3">學員</dt><dd class="col-sm-9">${esc(r.name)}　<small class="text-muted">${esc(r.email)}</small></dd><dt class="col-sm-3">課程</dt><dd class="col-sm-9">${esc(r.code||'')} ${esc(r.course)}</dd></dl>`;
 function form(html,run){
  const el=dialog(html);el.querySelector('[data-cancel]').onclick=closeDialog;const ok=el.querySelector('[data-ok]');
  ok.onclick=async()=>{
   const reason=el.querySelector('[data-reason]');if(!reason.value.trim()){message('請填寫原因。',true);reason.focus();return;}
   ok.disabled=true;try{const res=await run(el,reason.value.trim());closeDialog();message(res?.message||'已完成。');if(content.isConnected)await load();}
   catch(e){message(e.message,true);}finally{ok.disabled=false;}
  };
  return el;
 }
 function add(){
  form(`<h2>加選課程</h2><p class="text-muted">替已核可的學員加選課程，例如紙本報名或實體研習補登。學員登入後即可在「我的課程」看到此課程。</p>
   <label class="form-label w-100">學員 Email 或帳號<span class="text-danger">*</span><input class="form-control" data-account maxlength="256" autocomplete="off"></label>
   <label class="form-label w-100">課程<span class="text-danger">*</span><select class="form-select" data-course><option value="">請選擇課程</option>${courses.filter(c=>!c.archived).map(c=>`<option value="${c.id}">${esc((c.code?c.code+' ':'')+c.name)}</option>`).join('')}</select></label>
   ${reasonField('加選原因','例如：紙本報名補登')}${actions('加選')}`,
   el=>{const account=el.querySelector('[data-account]').value.trim(),courseId=Number(el.querySelector('[data-course]').value);
    if(!account)throw new Error('請輸入學員 Email 或帳號。');if(!courseId)throw new Error('請選擇課程。');
    return api('/api/admin/enrollment-add',{account,courseId,reason:el.querySelector('[data-reason]').value.trim()});});
 }
 function remove(r){
  form(`<h2>刪除選課</h2>${head(r)}<div class="alert alert-warning">刪除後學員的「我的課程」將不再顯示此課程。已有觀看、測驗、問卷或完課紀錄的選課無法刪除。</div>${reasonField('刪除原因','例如：誤加選、學員申請取消')}${actions('確認刪除','btn-danger')}`,
   (el,reason)=>api('/api/admin/enrollment-remove',{enrollmentId:r.id,revision:r.revision,reason}));
 }
 function hours(r){
  form(`<h2>調整修課時數</h2>${head(r)}<dl class="row mb-2"><dt class="col-sm-3">系統觀看</dt><dd class="col-sm-9">${mins(r.watchedSeconds)} 分</dd><dt class="col-sm-3">目前認列</dt><dd class="col-sm-9">${mins(r.effectiveSeconds)} 分（應修 ${mins(r.requiredSeconds)} 分）</dd><dt class="col-sm-3">最佳成績</dt><dd class="col-sm-9">${score(r)}（及格 ${r.passingScore} 分）</dd></dl>
   <label class="form-label w-100">認列分鐘<span class="text-danger">*</span><input type="number" class="form-control" data-minutes min="0" max="600000" step="0.5" value="${mins(r.effectiveSeconds)}"></label>
   <p class="text-muted small">系統觀看紀錄保留不變，差額記為人工調整。若認列時數與測驗成績皆已達標，會立即判定通過。</p>
   ${reasonField('調整原因','例如：實體研習 2 小時補登')}${actions('儲存')}`,
   (el,reason)=>{const v=el.querySelector('[data-minutes]').value;if(v==='')throw new Error('請輸入認列分鐘。');
    return api('/api/admin/enrollment-hours',{enrollmentId:r.id,revision:r.revision,minutes:Number(v),reason});});
 }
 function del(r){
  form(`<h2>刪除作答紀錄</h2>${head(r)}<dl class="row mb-3"><dt class="col-sm-3">交卷時間</dt><dd class="col-sm-9">${fmtTime(r.submittedUtc)}</dd><dt class="col-sm-3">分數</dt><dd class="col-sm-9">${r.score} 分</dd></dl><div class="alert alert-warning">刪除後無法復原，學員的最佳成績會依其餘作答重新計算。</div>${reasonField('刪除原因','例如：重複交卷、系統異常')}${actions('確認刪除','btn-danger')}`,
   (el,reason)=>api('/api/admin/exam-attempt-delete',{id:r.id,reason}));
 }

 const reload=()=>{page=1;load();};
 const reset=()=>{$('#lr-q').value='';$('#lr-course').value='';if($('#lr-status'))$('#lr-status').value='';if(attempts){$('#lr-from').value=today(-90);$('#lr-to').value=today();}reload();};
 if(attempts){$('#lr-from').value=today(-90);$('#lr-to').value=today();}
 $('#lr-q').oninput=()=>{clearTimeout(timer);timer=setTimeout(reload,300);};
 for(const id of['#lr-course','#lr-status','#lr-from','#lr-to']){const el=$(id);if(el)el.onchange=reload;}
 $('#lr-reset').onclick=reset;
 $('#lr-add')?.addEventListener('click',add);
 $('#lr-pager').onclick=e=>{const b=e.target.closest('[data-page]');if(!b||b.disabled)return;page=Number(b.dataset.page);load();$('#lr-scroll').scrollTop=0;};
 $('#lr-pager').onchange=e=>{if(e.target.id!=='lr-size')return;size=Number(e.target.value);reload();};
 $('#lr-rows').onclick=e=>{const b=e.target.closest('button');if(!b)return;const r=rows[Number(b.dataset.remove??b.dataset.hours??b.dataset.delete)];if(!r)return;
  if(b.dataset.remove!==undefined)remove(r);else if(b.dataset.hours!==undefined)hours(r);else if(b.dataset.delete!==undefined)del(r);};
 const onResize=()=>{if(!content.isConnected){window.removeEventListener('resize',onResize);return;}fit();};
 window.addEventListener('resize',onResize);
 options();
 return load();
}
window.NtcuLearnerRecords={mount};
})();
