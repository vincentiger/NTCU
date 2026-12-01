// 循跡紀錄查詢：依日期區間、操作類型、操作者、課程與關鍵字查詢後台操作紀錄，可分頁與匯出 CSV（匯出本身也會留下紀錄）。
(function(){'use strict';
const toDate=x=>{if(!x)return null;const d=new Date(String(x).endsWith('Z')?x:x+'Z');return isNaN(d)?null:d;};
const fmtTime=x=>{const d=toDate(x);return d?d.toLocaleString('zh-TW',{timeZone:'Asia/Taipei',hour12:false}):'—';};
const today=(days=0)=>new Date(Date.now()+days*864e5).toLocaleDateString('sv-SE',{timeZone:'Asia/Taipei'});
const GROUPS={auth:'登入登出',admin:'管理員',registration:'註冊審核',course:'課程',media:'影音',video:'影片',catalog:'教材檔案',directory:'分類目錄',learner:'學員',learning:'學習',enrollment:'選課',exam:'考試歷程',certificate:'證明',audit:'循跡紀錄'};
const RESULT={success:['成功','success'],failed:['失敗','danger'],failure:['失敗','danger'],denied:['拒絕','danger']};

function mount(content,{api,esc,dialog}){
 let rows=[],total=0,page=1,size=20,seq=0,timer=0;
 content.innerHTML=`<div class="card cm-list-card"><div class="card-body pb-0">
  <div class="d-flex flex-wrap gap-2 align-items-end mb-3">
   <label class="form-label mb-0">起日<input class="form-control" id="au-from" type="date"></label>
   <label class="form-label mb-0">迄日<input class="form-control" id="au-to" type="date"></label>
   <label class="form-label mb-0">操作類型<select class="form-select" id="au-action"><option value="">全部</option></select></label>
   <label class="form-label mb-0">操作者<select class="form-select" id="au-actor"><option value="">全部</option></select></label>
   <label class="form-label mb-0">課程<select class="form-select" id="au-course" style="max-width:240px"><option value="">全部課程</option></select></label>
   <label class="form-label mb-0 flex-grow-1" style="min-width:200px">關鍵字<input class="form-control" id="au-q" type="search" maxlength="100" placeholder="對象、原因、異動內容、IP 或姓名"></label>
   <div class="ms-auto d-flex gap-2"><button type="button" class="btn btn-outline-primary" id="au-reset">清除條件</button><a class="btn btn-outline-primary" id="au-csv" href="/api/admin/audit-logs.csv">匯出 CSV</a></div>
  </div>
  <p class="text-muted mb-2">記錄後台登入、課程與影音維護、學員管理、證明核發與各項匯出等操作。匯出 CSV 時會依目前條件輸出（上限 20,000 筆），匯出動作本身也會留下紀錄。</p>
  <div id="au-summary" class="text-muted mb-2" role="status">載入中…</div>
 </div>
 <div class="table-responsive cm-exam-scroll" id="au-scroll"><table class="table align-middle mb-0"><thead><tr><th>時間</th><th>操作</th><th>操作者</th><th>課程／對象</th><th>原因</th><th>結果</th><th class="text-end">明細</th></tr></thead><tbody id="au-rows"></tbody></table></div>
 <nav class="cm-pager" id="au-pager" aria-label="循跡紀錄分頁"></nav></div>`;
 const $=s=>content.querySelector(s);
 $('#au-from').value=today(-30);$('#au-to').value=today();

 const params=()=>{const p=new URLSearchParams();for(const[k,id]of[['from','#au-from'],['to','#au-to'],['action','#au-action'],['actorId','#au-actor'],['courseId','#au-course'],['q','#au-q']]){const v=$(id).value.trim();if(v)p.set(k,v);}return p;};
 async function options(){
  try{
   const o=await api('/api/admin/audit-log-options');if(!content.isConnected)return;
   const groups={};for(const a of o.actions){const g=a.code.split('.')[0];(groups[g]??=[]).push(a);}
   $('#au-action').innerHTML='<option value="">全部</option>'+Object.keys(groups).sort().map(g=>{const name=GROUPS[g]||g;const list=groups[g];
    return `<optgroup label="${esc(name)}">${list.length>1&&GROUPS[g]?`<option value="${esc(g)}.*">${esc(name)}（全部）</option>`:''}${list.map(a=>`<option value="${esc(a.code)}">${esc(a.label)}（${a.count}）</option>`).join('')}</optgroup>`;}).join('');
   $('#au-actor').innerHTML='<option value="">全部</option>'+o.actors.map(a=>`<option value="${a.id}">${esc(a.name||a.email)}</option>`).join('');
   $('#au-course').innerHTML='<option value="">全部課程</option>'+o.courses.map(c=>`<option value="${c.id}">${esc((c.code?c.code+' ':'')+c.name)}</option>`).join('');
  }catch{/* 篩選選項載入失敗時仍可用日期與關鍵字查詢 */}
 }
 async function load(){
  const my=++seq,p=params();$('#au-csv').href='/api/admin/audit-logs.csv'+(p.size?'?'+p:'');
  p.set('page',page);p.set('size',size);
  $('#au-summary').textContent='查詢中…';
  try{
   const d=await api('/api/admin/audit-logs?'+p);if(my!==seq||!content.isConnected)return;
   rows=d.rows;total=d.total;page=d.page;render();
  }catch(e){if(my!==seq||!content.isConnected)return;rows=[];total=0;$('#au-summary').textContent='';$('#au-rows').innerHTML=`<tr><td colspan="7"><div class="alert alert-warning mb-0">${esc(e.message)}</div></td></tr>`;$('#au-pager').innerHTML='';}
 }
 const actor=r=>r.actorName?`${esc(r.actorName)}${r.actorEmail?`<div><small class="text-muted">${esc(r.actorEmail)}</small></div>`:''}`:r.actorId?`<span class="text-muted">帳號 #${r.actorId}</span>`:'<span class="text-muted">系統</span>';
 const result=r=>{const[t,c]=RESULT[(r.result||'').toLowerCase()]||[r.result||'—','secondary'];return `<span class="badge bg-outline-${c}">${esc(t)}</span>`;};
 function render(){
  const pages=Math.max(1,Math.ceil(total/size)),start=(page-1)*size;
  $('#au-summary').textContent=`共 ${total.toLocaleString()} 筆`;
  $('#au-rows').innerHTML=rows.length?rows.map((r,i)=>`<tr>
   <td class="text-nowrap">${esc(fmtTime(r.createdUtc))}</td>
   <td>${esc(r.actionLabel)}${r.actionLabel!==r.action?`<div><small class="text-muted">${esc(r.action)}</small></div>`:''}</td>
   <td style="min-width:160px">${actor(r)}</td>
   <td style="max-width:320px">${r.courseName?`${esc(r.courseName)}`:''}${r.target?`<div class="text-truncate"><small class="text-muted" title="${esc(r.target)}">${esc(r.target)}</small></div>`:''}${!r.courseName&&!r.target?'—':''}</td>
   <td style="max-width:220px"><div class="text-truncate" title="${esc(r.reason)}">${r.reason?esc(r.reason):'—'}</div></td>
   <td>${result(r)}</td>
   <td class="text-end"><button type="button" class="btn btn-sm btn-outline-primary" data-detail="${i}">明細</button></td></tr>`).join('')
   :'<tr><td colspan="7" class="text-center text-muted py-4">查無符合條件的紀錄</td></tr>';
  const nums=[...new Set([1,page-1,page,page+1,pages])].filter(n=>n>=1&&n<=pages).sort((a,b)=>a-b);let last=0;
  $('#au-pager').innerHTML=`<span class="cm-pager-info">第 ${total?start+1:0}–${start+rows.length} 筆，共 ${total.toLocaleString()} 筆</span><label class="cm-pager-size">每頁<select id="au-size" class="form-select">${[10,20,50,100].map(n=>`<option value="${n}" ${n===size?'selected':''}>${n}</option>`).join('')}</select>筆</label><div class="cm-pager-pages"><button type="button" class="btn btn-outline-primary" data-page="${page-1}" ${page<=1?'disabled':''}>上一頁</button>${nums.map(n=>{const gap=n-last>1?'<span class="cm-pager-gap">…</span>':'';last=n;return gap+`<button type="button" class="btn ${n===page?'btn-primary':'btn-outline-primary'}" data-page="${n}" ${n===page?'aria-current="page"':''}>${n}</button>`;}).join('')}<button type="button" class="btn btn-outline-primary" data-page="${page+1}" ${page>=pages?'disabled':''}>下一頁</button></div>`;
  fit();
 }
 function fit(){const box=$('#au-scroll'),pager=$('#au-pager');if(!box||!pager)return;const top=box.getBoundingClientRect().top+window.scrollY;box.style.maxHeight=Math.max(260,window.innerHeight-top-pager.offsetHeight-32)+'px';}
 const pretty=s=>{if(!s)return '—';try{return JSON.stringify(JSON.parse(s),null,2);}catch{return s;}};
 function detail(r){
  const item=(k,v)=>`<dt class="col-sm-3">${k}</dt><dd class="col-sm-9">${v}</dd>`;
  dialog(`<h2>循跡紀錄明細</h2><dl class="row mb-3">
   ${item('時間',esc(fmtTime(r.createdUtc)))}${item('操作',`${esc(r.actionLabel)} <small class="text-muted">${esc(r.action)}</small>`)}${item('操作者',actor(r))}
   ${item('課程',r.courseName?esc(r.courseName):'—')}${item('對象',r.target?esc(r.target):'—')}${item('原因',r.reason?esc(r.reason):'—')}${item('結果',result(r))}
   ${item('來源 IP',r.sourceIp?esc(r.sourceIp):'—')}${item('追蹤碼',r.correlationId?`<code>${esc(r.correlationId)}</code>`:'—')}</dl>
   <h3 class="h6">異動前</h3><pre class="bg-light p-2 small" style="white-space:pre-wrap;max-height:240px;overflow:auto">${esc(pretty(r.before))}</pre>
   <h3 class="h6">異動後</h3><pre class="bg-light p-2 small" style="white-space:pre-wrap;max-height:240px;overflow:auto">${esc(pretty(r.after))}</pre>`);
 }
 const reload=()=>{page=1;load();};
 for(const id of['#au-from','#au-to','#au-action','#au-actor','#au-course'])$(id).onchange=reload;
 $('#au-q').oninput=()=>{clearTimeout(timer);timer=setTimeout(reload,300);};
 $('#au-reset').onclick=()=>{$('#au-from').value=today(-30);$('#au-to').value=today();for(const id of['#au-action','#au-actor','#au-course','#au-q'])$(id).value='';reload();};
 $('#au-pager').onclick=e=>{const b=e.target.closest('[data-page]');if(!b||b.disabled)return;page=Number(b.dataset.page);load();$('#au-scroll').scrollTop=0;};
 $('#au-pager').onchange=e=>{if(e.target.id!=='au-size')return;size=Number(e.target.value);reload();};
 $('#au-rows').onclick=e=>{const b=e.target.closest('[data-detail]');if(b)detail(rows[Number(b.dataset.detail)]);};
 const onResize=()=>{if(!content.isConnected){window.removeEventListener('resize',onResize);return;}fit();};
 window.addEventListener('resize',onResize);
 options();
 return load();
}
window.NtcuAudit={mount};
})();
