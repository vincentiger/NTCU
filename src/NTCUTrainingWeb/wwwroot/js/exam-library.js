/* NTCU Exam Library v1 - opt-in selector for watched courses; existing exam API remains unchanged. */
(() => {
  'use strict';
  if (typeof examPage !== 'function' || typeof demoExamPage !== 'function' || typeof initExam !== 'function' || typeof nav !== 'function') {
    console.warn('[NTCU exam library] Missing app.js hooks; installation not applied at runtime.');
    return;
  }
  const originalExamPage = examPage;
  const originalDemoExamPage = demoExamPage;
  const originalInitExam = initExam;
  const htmlSafe = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const watched = () => (Array.isArray(state.my) ? state.my : []).filter(c => Number(c.watchedSeconds) > 0 && c.hasVideo !== false);
  const scoreText = c => Number(c.bestScore) >= 0 ? `最高成績 ${Number(c.bestScore)} 分` : '尚未測驗';
  function libraryMarkup() {
    const records = watched();
    return head('線上測驗','請先查詢已觀看的影片，再選擇要參加測驗的課程。') + `
      <section class="ntcu-exam-library" aria-label="已觀看影片及測驗查詢">
        <div class="ntcu-exam-filters">
          <div class="ntcu-exam-field"><label for="ntcuExamSearch">搜尋影片名稱或類別</label><input id="ntcuExamSearch" type="search" placeholder="輸入影片名稱或課程關鍵字" autocomplete="off"></div>
          <div class="ntcu-exam-field"><label for="ntcuExamStatus">測驗狀態</label><select id="ntcuExamStatus"><option value="all">全部</option><option value="pending">尚未測驗</option><option value="done">已測驗</option></select></div>
          <button class="btn light" type="button" data-exam-reset>清除查詢</button>
        </div>
        <p id="ntcuExamCount" class="ntcu-exam-count" role="status" aria-live="polite">已觀看影片：${records.length} 門</p>
        <div class="ntcu-exam-results" id="ntcuExamResults">${records.map(c => `
          <article class="ntcu-exam-item" data-exam-item data-search="${htmlSafe(`${c.name||''} ${c.category||''}`.toLocaleLowerCase())}" data-status="${Number(c.bestScore)>=0?'done':'pending'}">
            <div class="ntcu-exam-item-copy"><h2>${htmlSafe(c.name)}</h2><p>${htmlSafe(c.category || '課程研習')}　｜　已觀看 ${fmtTime(Number(c.watchedSeconds)||0)}　｜　${scoreText(c)}</p></div>
            <button class="btn primary" type="button" data-exam-choose="${Number(c.id)}" aria-label="參加 ${htmlSafe(c.name)} 的線上測驗">${Number(c.bestScore)>=0?'重新測驗':'開始測驗'}</button>
          </article>`).join('') || '<p class="ntcu-exam-empty">目前沒有已觀看的影片。請先到「我的課程」觀看影片，再回來選擇測驗。</p>'}</div>
        <p id="ntcuExamNone" class="ntcu-exam-empty" hidden>沒有符合查詢條件的已觀看影片。</p>
        <div class="ntcu-exam-footer"><button class="btn outline" type="button" data-page="mine">返回我的課程</button></div>
      </section>`;
  }
  function chosenHeading(c) {
    return `<section class="ntcu-exam-selected" aria-label="目前測驗的課程">
      <div><small>目前選擇的課程影片</small><strong>${htmlSafe(c.name)}</strong><span>已觀看 ${fmtTime(Number(c.watchedSeconds)||0)}　｜　${scoreText(c)}</span></div>
      <button class="btn outline" type="button" data-exam-back>選擇其他影片</button>
    </section>`;
  }
  function examWithCourse(original, params) {
    const id = Number(params?.id);
    const c = (state.my || []).find(x => Number(x.id) === id);
    if (!c || !Number.isInteger(id) || id<=0) return libraryMarkup();
    // Preserve the original exam engine, including form submission, validation and results.
    const source = original({id});
    const section = chosenHeading(c);
    const panel = source.indexOf('<div class="panel">');
    return panel === -1 ? source + section : source.slice(0,panel) + section + source.slice(panel);
  }
  examPage = params => examWithCourse(originalExamPage, params);
  demoExamPage = params => examWithCourse(originalDemoExamPage, params);
  initExam = async function(id) {
    const c = (state.my||[]).find(x=>Number(x.id)===Number(id));
    if (!c || !Number.isInteger(Number(id)) || Number(id)<=0) return;
    return originalInitExam(id);
  };
  // No additional routes or access rights: use the site's existing exam state and question API.
  document.addEventListener('click', event => {
    const choose=event.target.closest('[data-exam-choose]');
    if (choose) {event.preventDefault();event.stopImmediatePropagation();nav('exam',{id:Number(choose.dataset.examChoose)});return;}
    const back=event.target.closest('[data-exam-back]');
    if (back) {event.preventDefault();event.stopImmediatePropagation();nav('exam');return;}
    const reset=event.target.closest('[data-exam-reset]');
    if (reset) {event.preventDefault();const a=document.getElementById('ntcuExamSearch');const b=document.getElementById('ntcuExamStatus');if(a)a.value='';if(b)b.value='all';filterLibrary();a?.focus();return;}
    const examButton=event.target.closest('#coursePlayerDialog [data-action="go-exam"]');
    if(examButton && (!Number(examButton.dataset.id) || !(state.my||[]).some(c=>Number(c.id)===Number(examButton.dataset.id)))) {
      const id=Number(state.activeCourse);
      if((state.my||[]).some(c=>Number(c.id)===id)){event.preventDefault();event.stopImmediatePropagation();nav('exam',{id});}
    }
  }, true);
  function filterLibrary(){
    const input=document.getElementById('ntcuExamSearch');
    const status=document.getElementById('ntcuExamStatus');
    if(!input || !status)return;
    const term=input.value.trim().toLocaleLowerCase();let total=0, visible=0;
    for(const row of document.querySelectorAll('[data-exam-item]')){
      total++;
      const hit=(!term || (row.dataset.search||'').includes(term)) && (status.value==='all'||row.dataset.status===status.value);
      row.hidden=!hit;
      if(hit)visible++;
    }
    const count=document.getElementById('ntcuExamCount');if(count)count.textContent=`查詢結果 ${visible} 門（已觀看 ${total} 門）`;
    const none=document.getElementById('ntcuExamNone');if(none)none.hidden=visible>0||total===0;
  }
  document.addEventListener('input',event=>{if(event.target.id==='ntcuExamSearch')filterLibrary()});
  document.addEventListener('change',event=>{if(event.target.id==='ntcuExamStatus')filterLibrary()});
  function installNavigation(){
    const target=document.getElementById('nav');
    if(!target || target.querySelector('[data-page="exam"]'))return;
    const btn=document.createElement('button');btn.type='button';btn.dataset.page='exam';btn.textContent='線上測驗';
    const ref=target.querySelector('[data-page="progress"]');
    if(ref)ref.after(btn);else target.appendChild(btn);
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',installNavigation,{once:true});else installNavigation();
})();
