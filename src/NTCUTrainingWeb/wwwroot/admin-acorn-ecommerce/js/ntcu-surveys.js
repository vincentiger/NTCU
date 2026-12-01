// 後台：課程滿意度問卷（共用題目／各課專用題目設計、各課啟用開關、填答統計、CSV 匯出）
(function(){
 'use strict';
 const scaleLabels=['非常不同意','不同意','普通','同意','非常同意'];
 const typeNames={scale:'五點量表',single:'單選'};
 const scopeNames={shared:'共用',course:'專用',legacy:'舊版'};
 function fmtDate(v){if(!v)return '—';const d=new Date(/Z$|[+-]\d\d:\d\d$/.test(v)?v:v+'Z');return Number.isNaN(d.getTime())?'—':new Intl.DateTimeFormat('zh-TW',{dateStyle:'medium',timeStyle:'short',timeZone:'Asia/Taipei'}).format(d);}
 function avg(v){return v==null?'—':Number(v).toFixed(2);}

 async function mount(content,{api,esc,message,mayWrite}){
  let rows=[],shared=null,keyword='';

  // ── 總覽 ──
  async function overview(){
   content.innerHTML=`<div class="ntcu-survey"><div class="card mb-4"><div class="card-body" id="survey-shared">載入中…</div></div><div class="card"><div class="card-body"><div class="d-flex flex-wrap justify-content-between align-items-start gap-3"><div><h2 class="small-title">各課程問卷</h2><p class="text-muted mb-0">學員看到的問卷＝共用題目＋該課程專用題目＋整體滿意度＋建議。停用後學員不會在問卷頁看到此課程；若通過條件要求填寫問卷，需先調整通過條件。</p></div><label class="ntcu-survey-search"><span class="visually-hidden">搜尋課程</span><input type="search" class="form-control" id="survey-search" placeholder="搜尋課程編號或名稱" value="${esc(keyword)}"></label></div><div id="survey-overview" class="mt-3">載入中…</div></div></div></div>`;
   content.querySelector('#survey-search').addEventListener('input',e=>{keyword=e.target.value.trim();draw();});
   try{[rows,shared]=await Promise.all([api('/api/admin/survey-overview'),api('/api/admin/survey-form')]);}
   catch(e){content.querySelector('#survey-overview').innerHTML=`<p class="text-danger">${esc(e.message)}</p>`;content.querySelector('#survey-shared').innerHTML='';return;}
   if(!content.isConnected)return;
   drawShared();draw();
  }
  function drawShared(){
   const el=content.querySelector('#survey-shared');if(!el)return;
   el.innerHTML=`<div class="d-flex flex-wrap justify-content-between align-items-start gap-3"><div><h2 class="small-title mb-1">共用題目</h2><p class="text-muted mb-0">所有課程的問卷都會先顯示這些題目。第 ${shared.version} 版・${shared.questions.length} 題・更新於 ${fmtDate(shared.updatedUtc)}</p></div><button type="button" class="btn btn-primary ms-auto" data-survey-edit="shared">${mayWrite()?'編輯共用題目':'檢視共用題目'}</button></div>
    <ol class="ntcu-survey-qlist mt-3">${shared.questions.map(q=>`<li><span class="badge bg-outline-secondary me-2">${typeNames[q.type]||q.type}</span>${esc(q.title)}</li>`).join('')}<li class="text-muted"><span class="badge bg-outline-secondary me-2">固定</span>${esc(shared.overall)}</li><li class="text-muted"><span class="badge bg-outline-secondary me-2">固定</span>${esc(shared.comment)}</li></ol>`;
   el.querySelector('[data-survey-edit]').addEventListener('click',()=>editor(null));
  }
  function draw(){
   const el=content.querySelector('#survey-overview');if(!el)return;
   const k=keyword.toLowerCase();
   const shown=rows.filter(r=>!k||String(r.code||'').toLowerCase().includes(k)||String(r.name||'').toLowerCase().includes(k));
   const total=rows.reduce((s,r)=>s+r.responses,0),enabled=rows.filter(r=>r.enabled).length;
   el.innerHTML=`<div class="row g-3 mb-3">${[['課程數',rows.length],['問卷啟用中',enabled],['累計填答',total]].map(([n,v])=>`<div class="col-6 col-md-4"><div class="ntcu-survey-stat"><div class="text-muted">${n}</div><div class="ntcu-survey-stat-value">${v}</div></div></div>`).join('')}</div>`+
    (shown.length?`<div class="table-responsive"><table class="table align-middle"><thead><tr><th>課程編號</th><th>課程名稱</th><th>課程狀態</th><th>問卷</th><th class="text-end">專用題</th><th class="text-end">填答數</th><th class="text-end">整體平均</th><th>最後填答</th><th class="text-end">操作</th></tr></thead><tbody>${shown.map(r=>`<tr><td>${esc(r.code||'—')}</td><td>${esc(r.name)}${r.requireSurvey?' <span class="badge bg-outline-primary" title="通過條件要求填寫問卷">必填</span>':''}</td><td>${r.archived?'已封存':r.published?'已上架':'未上架'}</td><td><div class="form-check form-switch mb-0"><input class="form-check-input" type="checkbox" role="switch" id="survey-switch-${r.id}" data-survey-toggle="${r.id}" ${r.enabled?'checked':''} ${mayWrite()?'':'disabled'}><label class="form-check-label" for="survey-switch-${r.id}">${r.enabled?'啟用':'停用'}</label></div></td><td class="text-end">${r.courseQuestions||'—'}</td><td class="text-end">${r.responses}</td><td class="text-end">${avg(r.average)}</td><td>${fmtDate(r.lastSubmittedUtc)}</td><td class="text-end text-nowrap"><button type="button" class="btn btn-outline-primary btn-sm" data-survey-course-edit="${r.id}">專用題目</button> <button type="button" class="btn btn-outline-primary btn-sm" data-survey-detail="${r.id}">查看結果</button></td></tr>`).join('')}</tbody></table></div>`:'<p class="text-muted">沒有符合條件的課程。</p>');
   el.querySelectorAll('[data-survey-toggle]').forEach(input=>input.addEventListener('change',async()=>{
    const id=Number(input.dataset.surveyToggle),enabled=input.checked;input.disabled=true;
    try{const res=await api('/api/admin/survey-enabled',{courseId:id,enabled});message(res.message);const r=rows.find(x=>x.id===id);if(r)r.enabled=enabled;}
    catch(e){input.checked=!enabled;message(e.message,true);}
    finally{input.disabled=!mayWrite();draw();}
   }));
   el.querySelectorAll('[data-survey-course-edit]').forEach(b=>b.addEventListener('click',()=>editor(Number(b.dataset.surveyCourseEdit))));
   el.querySelectorAll('[data-survey-detail]').forEach(b=>b.addEventListener('click',()=>detail(Number(b.dataset.surveyDetail))));
  }

  // ── 題目設計 ──
  async function editor(courseId){
   content.innerHTML='<div class="card"><div class="card-body">載入中…</div></div>';
   let form;try{form=await api('/api/admin/survey-form'+(courseId?'?courseId='+courseId:''));}catch(e){message(e.message,true);await overview();return;}
   if(!content.isConnected)return;
   const writable=mayWrite();
   let questions=form.questions.map(q=>({key:q.key,type:q.type,title:q.title,options:[...(q.options||[])]}));
   const original=JSON.stringify(questions);
   const dirty=()=>JSON.stringify(questions)!==original;
   const title=courseId?`${esc(form.course.name)}｜專用題目`:'共用題目';
   const scope=courseId?`只出現在此課程，接在共用題目（${form.shared.length} 題）之後。`:'所有課程的問卷都會先顯示這些題目。';
   content.innerHTML=`<div class="card ntcu-survey"><div class="card-body">
    <div class="d-flex flex-wrap justify-content-between align-items-start gap-3"><div><h2 class="small-title mb-1">${title}</h2><p class="text-muted mb-0">${courseId?`課程編號：${esc(form.course.code||'—')}　｜　`:''}目前第 ${form.version} 版${form.updatedUtc?`・更新於 ${fmtDate(form.updatedUtc)}`:''}</p></div><button type="button" class="btn btn-outline-primary ms-auto" data-survey-back>返回課程列表</button></div>
    <div class="alert alert-light border mt-3 mb-0 small">${scope}儲存後會發布新版本，已送出的問卷保留填答當時的題目，統計時題目相同者會合併計算。「整體滿意度」與「建議」為固定題，自動接在最後。</div>
    ${courseId?`<details class="mt-3"><summary>查看共用題目（${form.shared.length} 題）</summary><ol class="ntcu-survey-qlist mt-2">${form.shared.map(q=>`<li><span class="badge bg-outline-secondary me-2">${typeNames[q.type]||q.type}</span>${esc(q.title)}</li>`).join('')}</ol></details>`:''}
    <div id="survey-editor-list" class="mt-3"></div>
    ${writable?`<div class="d-flex flex-wrap gap-2 mt-2"><button type="button" class="btn btn-outline-primary" data-survey-add="scale">＋ 新增量表題</button><button type="button" class="btn btn-outline-primary" data-survey-add="single">＋ 新增單選題</button></div>`:''}
    <ol class="ntcu-survey-qlist ntcu-survey-fixed mt-4" start="${(courseId?form.shared.length:0)+1}"><li class="text-muted"><span class="badge bg-outline-secondary me-2">固定</span>${esc(form.overall)}</li><li class="text-muted"><span class="badge bg-outline-secondary me-2">固定</span>${esc(form.comment)}</li></ol>
    <div class="d-flex justify-content-end gap-2 mt-4"><button type="button" class="btn btn-outline-primary" data-survey-back>${writable?'取消':'返回'}</button>${writable?'<button type="button" class="btn btn-primary" data-survey-save>儲存並發布</button>':''}</div>
   </div></div>`;
   const list=content.querySelector('#survey-editor-list');
   const offset=courseId?form.shared.length:0;
   function drawList(){
    list.innerHTML=questions.length?questions.map((q,i)=>`<div class="ntcu-survey-edit" data-index="${i}">
     <div class="ntcu-survey-edit-head"><strong>第 ${offset+i+1} 題</strong>
      <select class="form-select form-select-sm" data-field="type" aria-label="第 ${offset+i+1} 題題型" ${writable?'':'disabled'}>${Object.entries(typeNames).map(([v,n])=>`<option value="${v}" ${q.type===v?'selected':''}>${n}</option>`).join('')}</select>
      ${writable?`<span class="ms-auto d-flex gap-1"><button type="button" class="btn btn-sm btn-outline-secondary" data-move="-1" ${i===0?'disabled':''} aria-label="上移">↑</button><button type="button" class="btn btn-sm btn-outline-secondary" data-move="1" ${i===questions.length-1?'disabled':''} aria-label="下移">↓</button><button type="button" class="btn btn-sm btn-outline-danger" data-remove>刪除</button></span>`:''}</div>
     <label class="form-label small mt-2 mb-1">題目</label><textarea class="form-control" rows="2" maxlength="200" data-field="title" ${writable?'':'readonly'}>${esc(q.title)}</textarea>
     ${q.type==='single'?`<label class="form-label small mt-2 mb-1">選項（每行一個，2～10 個）</label><textarea class="form-control" rows="${Math.max(3,q.options.length)}" data-field="options" ${writable?'':'readonly'}>${esc(q.options.join('\n'))}</textarea>`:`<div class="ntcu-survey-scale-hint small text-muted mt-2">${scaleLabels.map((l,n)=>`${n+1} ${l}`).join('　')}</div>`}
    </div>`).join(''):`<p class="text-muted">${courseId?'此課程尚無專用題目，學員只會看到共用題目。':'目前沒有共用題目。'}</p>`;
   }
   drawList();
   list.addEventListener('input',e=>{
    const box=e.target.closest('[data-index]');if(!box)return;const q=questions[Number(box.dataset.index)];
    if(e.target.dataset.field==='title')q.title=e.target.value;
    if(e.target.dataset.field==='options')q.options=e.target.value.split('\n');
   });
   list.addEventListener('change',e=>{
    if(e.target.dataset.field!=='type')return;const q=questions[Number(e.target.closest('[data-index]').dataset.index)];
    q.type=e.target.value;if(q.type==='single'&&q.options.filter(x=>x.trim()).length<2)q.options=['是','否'];if(q.type==='scale')q.options=[];drawList();
   });
   list.addEventListener('click',e=>{
    const box=e.target.closest('[data-index]');if(!box)return;const i=Number(box.dataset.index);
    const move=e.target.closest('[data-move]');
    if(move){const j=i+Number(move.dataset.move);if(j<0||j>=questions.length)return;[questions[i],questions[j]]=[questions[j],questions[i]];drawList();list.querySelector(`[data-index="${j}"] [data-move="${move.dataset.move}"]`)?.focus();return;}
    if(e.target.closest('[data-remove]')){questions.splice(i,1);drawList();}
   });
   content.querySelectorAll('[data-survey-add]').forEach(b=>b.addEventListener('click',()=>{
    if(questions.length>=30){message('題目最多 30 題。',true);return;}
    questions.push({key:'',type:b.dataset.surveyAdd,title:'',options:b.dataset.surveyAdd==='single'?['',''] :[]});drawList();
    list.querySelector(`[data-index="${questions.length-1}"] [data-field="title"]`)?.focus();
   }));
   content.querySelectorAll('[data-survey-back]').forEach(b=>b.addEventListener('click',()=>{if(writable&&dirty()&&!confirm('題目尚未儲存，確定要離開嗎？'))return;overview();}));
   content.querySelector('[data-survey-save]')?.addEventListener('click',async e=>{
    const btn=e.currentTarget;btn.disabled=true;btn.textContent='發布中…';
    try{
     const res=await api('/api/admin/survey-form',{courseId,version:form.version,questions:questions.map(q=>({key:q.key,type:q.type,title:q.title,options:q.type==='single'?q.options.map(x=>x.trim()).filter(Boolean):[]}))});
     message(res.message);await overview();
    }catch(err){message(err.message,true);if(btn.isConnected){btn.disabled=false;btn.textContent='儲存並發布';}}
   });
  }

  // ── 結果 ──
  function bar(dist,count){
   if(!count)return '<div class="text-muted small">尚無資料</div>';
   return `<div class="ntcu-survey-dist" role="img" aria-label="${dist.map((n,i)=>`${i+1} 分 ${n} 人`).join('，')}">${dist.map((n,i)=>n?`<span class="s${i+1}" style="flex:${n}" title="${i+1} 分｜${scaleLabels[i]}：${n} 人">${Math.round(n/count*100)}%</span>`:'').join('')}</div>`;
  }
  function choices(q){
   const max=Math.max(1,q.count);
   return q.options.map((o,i)=>`<div class="ntcu-survey-choice"><span>${esc(o)}</span><div class="ntcu-survey-track"><i style="width:${Math.round(q.distribution[i]/max*100)}%"></i></div><span class="text-end">${q.distribution[i]} 人</span></div>`).join('');
  }
  // 圖表模式：bar 長條（預設）／pie 圓餅／column 直條。只存在本瀏覽器。
  let chartMode='bar';try{chartMode=localStorage.getItem('ntcu-survey-chart')||'bar';}catch{}
  if(!['bar','pie','column'].includes(chartMode))chartMode='bar';
  const scaleColors=['#c8553d','#e39b5b','#a9b1a7','#5fb985','#1e8a52'];
  // 單選選項用固定順序的類別色（已驗證色盲可辨）；第 9 個以後用灰階，並一律附文字標籤。
  const optionColors=['#2a78d6','#eb6834','#1baf7a','#eda100','#e87ba4','#008300','#6250d6','#e34948','#8a8f8b','#b9bdb9'];
  function pct(n,total){return total?Math.round(n/total*100):0;}
  function pie(values,labels,colors,total){
   if(!total)return '<div class="text-muted small">尚無資料</div>';
   const r=70,c=80;let a=-Math.PI/2;
   const slices=values.map((v,i)=>{
    if(!v)return '';
    const tip=`${esc(labels[i])}：${v} 人（${pct(v,total)}%）`;
    if(v===total)return `<circle cx="${c}" cy="${c}" r="${r}" fill="${colors[i]}" stroke="#fff" stroke-width="2"><title>${tip}</title></circle>`;
    const b=a+v/total*Math.PI*2,large=b-a>Math.PI?1:0;
    const d=`M${c},${c} L${(c+r*Math.cos(a)).toFixed(2)},${(c+r*Math.sin(a)).toFixed(2)} A${r},${r} 0 ${large} 1 ${(c+r*Math.cos(b)).toFixed(2)},${(c+r*Math.sin(b)).toFixed(2)} Z`;
    a=b;return `<path d="${d}" fill="${colors[i]}" stroke="#fff" stroke-width="2"><title>${tip}</title></path>`;
   }).join('');
   return `<div class="ntcu-survey-pie"><svg viewBox="0 0 160 160" width="160" height="160" role="img" aria-label="${values.map((v,i)=>`${esc(labels[i])} ${v} 人`).join('，')}">${slices}</svg><ul class="ntcu-survey-pie-legend">${values.map((v,i)=>`<li><i style="background:${colors[i]}"></i><span>${esc(labels[i])}</span><b>${v} 人</b><span class="text-muted">${pct(v,total)}%</span></li>`).join('')}</ul></div>`;
  }
  function columns(values,labels,colors,total){
   if(!total)return '<div class="text-muted small">尚無資料</div>';
   const max=Math.max(1,...values);
   return `<div class="ntcu-survey-cols" role="img" aria-label="${values.map((v,i)=>`${esc(labels[i])} ${v} 人`).join('，')}">${values.map((v,i)=>`<div class="ntcu-survey-col" title="${esc(labels[i])}：${v} 人（${pct(v,total)}%）"><span class="ntcu-survey-col-val">${v}</span><div class="ntcu-survey-col-track"><i style="height:${v/max*100}%;background:${colors[i]}"></i></div><span class="ntcu-survey-col-label">${esc(labels[i])}</span></div>`).join('')}</div>`;
  }
  function distChart(q){
   const scale=q.type==='scale';
   const labels=scale?scaleLabels.map((l,i)=>`${i+1} ${l}`):q.options;
   const colors=scale?scaleColors:q.options.map((_,i)=>optionColors[Math.min(i,optionColors.length-1)]);
   if(chartMode==='pie'&&q.type!=='multi')return pie(q.distribution,labels,colors,q.count);
   if(chartMode==='column')return columns(q.distribution,labels,colors,q.count);
   return scale?bar(q.distribution,q.count):(q.count?choices(q):'<div class="text-muted small">尚無資料</div>');
  }
  function scaleRow(q){
   return `<div class="ntcu-survey-scale-row${chartMode==='bar'?'':' is-chart'}"><div class="ntcu-survey-avg"><strong>${avg(q.average)}</strong><span class="text-muted small">平均</span></div>${distChart(q)}</div>`;
  }
  function trendChart(trend){
   if(!trend||!trend.length)return '';
   const W=720,H=220,L=36,R=16,T=16,B=36,iw=W-L-R,ih=H-T-B;
   const x=i=>L+(trend.length===1?iw/2:i/(trend.length-1)*iw),y=v=>T+(5-v)/4*ih;
   const grid=[1,2,3,4,5].map(v=>`<line x1="${L}" x2="${W-R}" y1="${y(v)}" y2="${y(v)}" stroke="#e3ebe5" stroke-width="1"/><text x="${L-8}" y="${y(v)+4}" text-anchor="end" class="ntcu-survey-axis">${v}</text>`).join('');
   const step=Math.max(1,Math.ceil(trend.length/8));
   const xs=trend.map((t,i)=>i%step===0||i===trend.length-1?`<text x="${x(i)}" y="${H-12}" text-anchor="middle" class="ntcu-survey-axis">${t.date.slice(5).replace('-','/')}</text>`:'').join('');
   const path=trend.map((t,i)=>`${i?'L':'M'}${x(i).toFixed(1)},${y(t.average).toFixed(1)}`).join(' ');
   const dots=trend.map((t,i)=>`<g class="ntcu-survey-dot"><circle cx="${x(i)}" cy="${y(t.average)}" r="12" fill="transparent"/><circle cx="${x(i)}" cy="${y(t.average)}" r="4.5" fill="#1ea05f" stroke="#fff" stroke-width="2"/><title>${t.date}：平均 ${avg(t.average)} 分（${t.count} 份）</title></g>`).join('');
   return `<section class="mt-4"><h2 class="small-title mb-1">整體滿意度趨勢</h2><p class="text-muted small mb-2">每日填答的整體滿意度平均（1～5 分），滑鼠移到圓點可看當日份數。</p><div class="ntcu-survey-trend"><svg viewBox="0 0 ${W} ${H}" role="img" aria-label="整體滿意度每日平均：${trend.map(t=>`${t.date} ${avg(t.average)} 分`).join('，')}">${grid}${xs}<path d="${path}" fill="none" stroke="#1ea05f" stroke-width="2" stroke-linejoin="round" stroke-linecap="round"/>${dots}</svg></div></section>`;
  }
  function questionBlock(q,n){
   const tag=`<span class="badge ${q.scope==='course'?'bg-outline-primary':'bg-outline-secondary'} me-2">${scopeNames[q.scope]||q.scope}</span>${q.current?'':'<span class="badge bg-outline-warning me-2" title="目前版本已不含此題">舊版題目</span>'}`;
   const head=`<h3 class="ntcu-survey-q">${n}. ${tag}${esc(q.title)}${q.type==='multi'?'<span class="text-muted small">（複選）</span>':''}<span class="text-muted small ms-2">${q.count} 人作答</span></h3>`;
   if(q.type==='scale')return `<div class="ntcu-survey-scale">${head}${scaleRow(q)}</div>`;
   if(q.type==='text')return `<div>${head}<ul class="small">${(q.texts||[]).map(t=>`<li>${esc(t)}</li>`).join('')}</ul></div>`;
   return `<div>${head}${distChart(q)}</div>`;
  }
  async function detail(id,cached){
   let d=cached;
   if(!d){
    content.innerHTML='<div class="card"><div class="card-body">載入中…</div></div>';
    try{d=await api('/api/admin/survey-results?courseId='+id);}catch(e){message(e.message,true);await overview();return;}
   }
   if(!content.isConnected)return;
   content.innerHTML=`<div class="card ntcu-survey"><div class="card-body"><div class="d-flex flex-wrap justify-content-between align-items-start gap-3"><div><h2 class="small-title mb-1">${esc(d.course.name)}</h2><p class="text-muted mb-0">課程編號：${esc(d.course.code||'—')}　｜　填答 ${d.total} 份</p></div><div class="d-flex gap-2 ms-auto"><button type="button" class="btn btn-outline-primary" data-survey-back>返回課程列表</button>${d.total?`<a class="btn btn-primary" href="/api/admin/survey-results.csv?courseId=${id}" download>匯出 CSV</a>`:''}</div></div>
    ${d.unstructured>0?`<p class="text-muted small mt-2 mb-0">有 ${d.unstructured} 份早期填答沒有逐題資料，僅計入整體滿意度。</p>`:''}
    ${d.total?`${trendChart(d.trend)}<section class="mt-4"><div class="d-flex flex-wrap justify-content-between align-items-center gap-2"><div class="ntcu-survey-legend mb-0">${chartMode==='bar'?scaleLabels.map((l,i)=>`<span><i class="s${i+1}"></i>${i+1} ${l}</span>`).join(''):''}</div><div class="btn-group btn-group-sm ms-auto" role="group" aria-label="各題圖表類型">${[['bar','長條'],['pie','圓餅'],['column','直條']].map(([m,l])=>`<button type="button" class="btn ${chartMode===m?'btn-primary':'btn-outline-primary'}" data-survey-chart="${m}" aria-pressed="${chartMode===m}">${l}</button>`).join('')}</div></div>
     ${d.questions.map((q,i)=>questionBlock(q,i+1)).join('')}
     <div class="ntcu-survey-scale"><h3 class="ntcu-survey-q">${d.questions.length+1}. <span class="badge bg-outline-secondary me-2">固定</span>${esc(d.overall.title)}<span class="text-muted small ms-2">${d.overall.count} 人作答</span></h3>${scaleRow({type:'scale',average:d.overall.average,distribution:d.overall.distribution,count:d.overall.count})}</div></section>
    <section class="mt-4"><h2 class="small-title">逐筆填答</h2><div class="table-responsive"><table class="table align-middle ntcu-survey-table"><thead><tr><th>送出時間</th><th>學員</th><th>服務單位</th><th class="text-center">整體</th><th>作答內容</th><th>建議</th></tr></thead><tbody>${d.responses.map(r=>`<tr><td class="text-nowrap">${fmtDate(r.submittedUtc)}</td><td>${esc(r.member)}</td><td>${esc(r.organization||'—')}</td><td class="text-center">${r.rating}</td><td>${r.answers.length?`<details><summary>${r.answers.length} 題</summary><dl class="ntcu-survey-answers">${r.answers.map(a=>`<dt>${esc(a.title)}</dt><dd>${esc(a.text||'—')}</dd>`).join('')}</dl></details>`:'—'}</td><td class="ntcu-survey-comment">${esc(r.comment||'—')}</td></tr>`).join('')}</tbody></table></div></section>`:'<p class="text-muted mt-4">此課程尚無填答。</p>'}
   </div></div>`;
   content.querySelector('[data-survey-back]').addEventListener('click',overview);
   content.querySelectorAll('[data-survey-chart]').forEach(b=>b.addEventListener('click',()=>{
    chartMode=b.dataset.surveyChart;try{localStorage.setItem('ntcu-survey-chart',chartMode);}catch{}
    const y=window.scrollY;detail(id,d).then(()=>window.scrollTo(0,y));
   }));
  }
  await overview();
 }
 window.NtcuSurveys={mount};
})();
