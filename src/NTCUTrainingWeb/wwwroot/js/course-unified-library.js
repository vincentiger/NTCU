/* NTCU unified course library: Survey and Certificates. Leaves original API and forms untouched. */
(() => {
  'use strict';
  if (typeof state === 'undefined' || typeof surveyPage !== 'function' ||
      typeof demoSurveyPage !== 'function' || typeof progressPage !== 'function' ||
      typeof demoProgressPage !== 'function' || typeof nav !== 'function') {
    console.warn('[NTCU Library] Existing page functions missing.'); return;
  }
  const baseSurvey = surveyPage;
  const baseDemoSurvey = demoSurveyPage;
  let surveySelection = null;
  let progressSelection = null;
  let libraryFilter = {survey: {term:'', status:'all'}, progress:{term:'', status:'all'}};
  const safe = value => String(value ?? '').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
  const courses = () => Array.isArray(state.my) ? state.my : [];
  const watched = () => courses().filter(c=>Number(c.watchedSeconds)>0);
  const courseById = id => courses().find(c=>String(c.id)===String(id));
  const time = secs => typeof fmtTime === 'function' ? fmtTime(Number(secs)||0) : `${Math.floor(Number(secs)||0)} 秒`;
  const receipts = () => typeof surveyReceipts === 'function' ? surveyReceipts() : [];
  const receiptFor = c => receipts().find(r=>String(r.courseId)===String(c.id));
  const hasSurvey = c => !!receiptFor(c);
  const complete = c => c.completed === true;
  function searchRows(kind) {
    const rows = watched();
    const status = kind==='survey' ? c=>hasSurvey(c)?'done':'pending' : c=>complete(c)?'done':'pending';
    const stateText=kind==='survey' ? c=>hasSurvey(c)?'已填問卷':'尚未填寫' : c=>complete(c)?'符合完課條件':'尚未完成';
    const name = kind==='survey' ? '課程滿意度問卷' : '學習成果與研習證明';
    const intro=kind==='survey'?'選擇已觀看的課程，可填寫九題問卷或查詢已提交答案。':'查詢已觀看課程的學習成果、測驗成績及研習證明資格。';
    const selectId = `ntcu-library-${kind}-search`;
    return head(name,intro) + `<section class="ntcu-course-library" aria-labelledby="ntcuLibraryTitle">
      <h2 id="ntcuLibraryTitle">已觀看影片</h2>
      <div class="ntcu-course-library__filters">
        <label for="${selectId}">搜尋課程／影片名稱<input id="${selectId}" type="search" data-library-search="${kind}" value="${safe(libraryFilter[kind].term)}" placeholder="輸入影片名稱或課程類別" autocomplete="off"></label>
        <label for="ntcu-library-${kind}-status">狀態篩選<select id="ntcu-library-${kind}-status" data-library-status="${kind}">
          <option value="all" ${libraryFilter[kind].status==='all'?'selected':''}>全部</option>
          <option value="pending" ${libraryFilter[kind].status==='pending'?'selected':''}>${kind==='survey'?'尚未填寫':'尚未完成'}</option>
          <option value="done" ${libraryFilter[kind].status==='done'?'selected':''}>${kind==='survey'?'已填問卷':'已完成'}</option>
        </select></label>
        <button type="button" class="btn light ntcu-course-library__clear" data-library-reset="${kind}">清除查詢</button>
      </div>
      <p id="ntcu-library-${kind}-count" class="ntcu-course-library__count" role="status" aria-live="polite">已觀看影片：${rows.length} 門</p>
      <div class="ntcu-course-library__list">${rows.map(c=>`<article class="ntcu-course-library__item" data-library-item="${kind}" data-search="${safe(`${c.name||''} ${c.category||''}`.toLocaleLowerCase())}" data-status="${status(c)}">
        <div><h3>${safe(c.name)}</h3><p>類別：${safe(c.category||'研習課程')}｜已觀看：${safe(time(c.watchedSeconds))}｜${safe(stateText(c))}</p>
          ${kind==='progress'?`<p>測驗最高成績：${Number(c.bestScore)<0?'尚未測驗':safe(c.bestScore)+' 分'}</p>`:''}
        </div><button type="button" class="btn ${status(c)==='done'?'outline':'primary'}" data-library-choose="${kind}" data-id="${safe(c.id)}" aria-label="${kind==='survey'?'開啟問卷':'查看學習成果'}：${safe(c.name)}">${kind==='survey'?(hasSurvey(c)?'查看已填問卷':'填寫問卷'):'查看學習成果'}</button>
      </article>`).join('') || '<p class="ntcu-course-library__empty">目前沒有已觀看的課程。請先前往「我的課程」觀看影片。</p>'}</div>
      <p id="ntcu-library-${kind}-empty" class="ntcu-course-library__empty" hidden>沒有符合條件的影片。</p>
      <div class="ntcu-course-library__footer">${kind==='survey'?`<button type="button" class="btn outline" data-library-all-surveys>查詢已填問卷</button>`:''}<button type="button" class="btn light" data-page="mine">返回我的課程</button></div>
    </section>`;
  }
  function surveyWithSelection(base) {
    if (surveySelection === null) return searchRows('survey');
    const course=courseById(surveySelection);
    if (!course || Number(course.watchedSeconds)<=0) {surveySelection=null;return searchRows('survey');}
    surveySelectedId=String(course.id);
    const content=base();
    const navBack=`<div class="ntcu-course-library__back"><button type="button" class="btn outline" data-library-back="survey">← 返回已觀看影片查詢</button><strong>目前課程：${safe(course.name)}</strong></div>`;
    return navBack + content;
  }
  surveyPage=()=>surveyWithSelection(baseSurvey);
  demoSurveyPage=()=>surveyWithSelection(baseDemoSurvey);
  function progressDetail(isDemo) {
    if (progressSelection === null) return searchRows('progress');
    const c=courseById(progressSelection);
    if(!c || Number(c.watchedSeconds)<=0){progressSelection=null;return searchRows('progress');}
    const isFinished=complete(c);
    const cert=isFinished ? (isDemo
      ? `<button class="btn primary" type="button" data-demo-cert="${safe(c.id)}">查看研習證明預覽</button>`
      : `<a class="btn primary" href="/api/courses/${encodeURIComponent(String(c.id))}/certificate" target="_blank" rel="noopener">查看／列印研習證明</a>`)
      : '<span class="ntcu-course-library__ineligible">尚未達成核發條件</span>';
    return head('學習成果與研習證明｜'+String(c.name),'依目前會員的課程進度顯示，正式核發資格由伺服器判定。')+`
      <section class="ntcu-course-library ntcu-course-library--detail"><div class="ntcu-course-library__back"><button class="btn outline" type="button" data-library-back="progress">← 返回影片查詢</button><strong>${safe(c.name)}</strong></div>
        <h2>本課程學習成果</h2>
        <dl class="ntcu-course-library__stats"><div><dt>影片名稱</dt><dd>${safe(c.name)}</dd></div><div><dt>有效觀看時間</dt><dd>${safe(time(c.watchedSeconds))}</dd></div><div><dt>研習要求</dt><dd>${safe(time(c.requiredSeconds))}</dd></div><div><dt>最高測驗成績</dt><dd>${Number(c.bestScore)<0?'尚未測驗':safe(c.bestScore)+' 分'}</dd></div><div><dt>完成狀態</dt><dd>${isFinished?'已完成':'尚未完成'}</dd></div><div><dt>問卷紀錄</dt><dd>${hasSurvey(c)?'本裝置已有提交回執':'無本裝置回執／尚待後端查詢'}</dd></div></dl>
        <div class="ntcu-course-library__footer">${cert}<button type="button" class="btn outline" data-library-to-survey="${safe(c.id)}">${hasSurvey(c)?'查看已填問卷':'填寫課程問卷'}</button><button type="button" class="btn outline" data-library-to-exam="${safe(c.id)}">進入線上測驗</button></div>
        <p class="ntcu-course-library__note">${isDemo?'展示模式：證明為預覽，非正式核發文件。':'正式版：不因前端顯示完成即產生證明；實際資格由原有證明 API 驗證。'}</p>
      </section>`;
  }
  progressPage=()=>progressDetail(false);
  demoProgressPage=()=>progressDetail(true);
  function filter(kind){
    const root=document.querySelector('.ntcu-course-library');
    if(!root)return;
    const f=libraryFilter[kind];let shown=0,total=0;
    for(const row of root.querySelectorAll(`[data-library-item="${kind}"]`)){
      total++;
      const match=(!f.term || (row.dataset.search||'').includes(f.term.trim().toLocaleLowerCase())) && (f.status==='all' || row.dataset.status===f.status);
      row.hidden=!match;if(match)shown++;
    }
    const count=document.getElementById(`ntcu-library-${kind}-count`);
    if(count)count.textContent=`查詢結果 ${shown} 門（已觀看 ${total} 門）`;
    const empty=document.getElementById(`ntcu-library-${kind}-empty`);
    if(empty)empty.hidden=shown>0||total===0;
  }
  function chooseSurvey(id,showHistory){
    const c=courseById(id);if(!c||Number(c.watchedSeconds)<=0)return;
    surveySelection=String(c.id);
    surveySelectedId=String(c.id);
    surveyDetailCourseId=showHistory?String(c.id):null;
    surveyPanelMode=showHistory?'history':'form';
    nav('survey');
  }
  // Capture before the app's delegated listener, but do not suppress its normal routing unless we own the action.
  document.addEventListener('click',e=>{
    const t=e.target;if(!(t instanceof Element))return;
    const choose=t.closest('[data-library-choose]');
    if(choose){e.preventDefault();e.stopImmediatePropagation();const kind=choose.dataset.libraryChoose;
      if(kind==='survey')chooseSurvey(choose.dataset.id,hasSurvey(courseById(choose.dataset.id)));
      else{progressSelection=String(choose.dataset.id);nav('progress');}return;}
    const back=t.closest('[data-library-back]');
    if(back){e.preventDefault();e.stopImmediatePropagation();if(back.dataset.libraryBack==='survey'){surveySelection=null;surveyPanelMode='form';nav('survey');}
      else{progressSelection=null;nav('progress');}return;}
    if(t.closest('[data-library-reset]')){e.preventDefault();const kind=t.closest('[data-library-reset]').dataset.libraryReset;libraryFilter[kind]={term:'',status:'all'};const s=document.getElementById(`ntcu-library-${kind}-search`);const f=document.getElementById(`ntcu-library-${kind}-status`);if(s)s.value='';if(f)f.value='all';filter(kind);s?.focus();return;}
    if(t.closest('[data-library-all-surveys]')){e.preventDefault();e.stopImmediatePropagation();surveySelection=watched()[0]?.id??null;if(surveySelection!==null){surveyPanelMode='history';surveyDetailCourseId=null;nav('survey');}return;}
    if(t.closest('[data-library-to-survey]')){e.preventDefault();e.stopImmediatePropagation();const id=t.closest('[data-library-to-survey]').dataset.libraryToSurvey;chooseSurvey(id,hasSurvey(courseById(id)));return;}
    if(t.closest('[data-library-to-exam]')){e.preventDefault();e.stopImmediatePropagation();nav('exam',{id:Number(t.closest('[data-library-to-exam]').dataset.libraryToExam)});return;}
    if(t.closest('[data-video-survey]')){surveySelection=String(t.closest('[data-video-survey]').dataset.videoSurvey);return;}
    // The player may navigate by a button that stores the active course ID.
    if(t.closest('#coursePlayerDialog [data-action="go-survey"],#coursePlayerDialog [data-page="survey"]')){
      const id=t.closest('#coursePlayerDialog [data-action="go-survey"],#coursePlayerDialog [data-page="survey"]').dataset.id || state.activeCourse;
      if(id && courseById(id)) surveySelection=String(id);return;
    }
    // Standard nav: start in search/list mode, not a previously selected course.
    if(t.closest('#nav [data-page="survey"]')){surveySelection=null;surveyPanelMode='form';surveyDetailCourseId=null;}
    if(t.closest('#nav [data-page="progress"]'))progressSelection=null;
  },true);
  document.addEventListener('input',e=>{const kind=e.target?.dataset?.librarySearch;if(!kind||!libraryFilter[kind])return;libraryFilter[kind].term=e.target.value;filter(kind)});
  document.addEventListener('change',e=>{const kind=e.target?.dataset?.libraryStatus;if(!kind||!libraryFilter[kind])return;libraryFilter[kind].status=e.target.value;filter(kind)});
  // In the member header, expose the same three workflows without changing user identity.
  function installNav(){const navEl=document.getElementById('nav');if(!navEl)return;
    // Existing progress and survey navigation remains unchanged.
    for(const [id,label] of [['survey','滿意度問卷'],['progress','學習成果與證明']]){
      if(navEl.querySelector(`[data-page="${id}"]`))continue;
      const b=document.createElement('button');b.type='button';b.dataset.page=id;b.textContent=label;navEl.appendChild(b);
    }
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',installNav,{once:true});else installNav();
})();
