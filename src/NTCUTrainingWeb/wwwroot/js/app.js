'use strict';
const $ = (s,root=document) => root.querySelector(s);
const $$ = (s,root=document) => [...root.querySelectorAll(s)];
let state={csrf:'',user:null,demoPreview:false,demoSchedules:[],courses:[],my:[],announcements:[],faqs:[],page:'home',watchTimer:null,watchSession:null,activeCourse:null,schedules:[],calendar:{courses:{month:'2026-11',day:'',keyword:'',category:'全部',status:'全部'},mine:{month:'2026-11',day:'',keyword:'',category:'全部',status:'全部'}}};
// 選課清單僅供前台流程展示；與正式選修 API / 研習時數分離。
const DEMO_CART_KEY='ntcu-demo-course-cart-v1';
function getDemoCart(){try{const value=JSON.parse(localStorage.getItem(DEMO_CART_KEY)||'[]');return Array.isArray(value)?value.map(Number).filter(Number.isInteger):[]}catch{return []}}
let demoCart=getDemoCart();
function saveDemoCart(){localStorage.setItem(DEMO_CART_KEY,JSON.stringify(demoCart))}
// 2026 年 11 月示範課表：非後台公告排程，僅用於展示月曆課名與課程詳細視窗。
const demoDates=[{day:3,index:0},{day:10,index:1},{day:17,index:2},{day:20,index:0},{day:24,index:1},{day:27,index:2}];
function demoEventsFor(ym){if(ym!=='2026-11')return [];return demoDates.map(e=>({...e,course:state.courses[e.index]})).filter(e=>!!e.course)}
function demoPreviewCourse(id){return state.courses.find(c=>c.id===Number(id))}
function demoCartSection(){const items=demoCart.map(demoPreviewCourse).filter(Boolean);return `<section class="demo-cart panel" id="demoSelectionList" aria-label="選課清單"><div class="demo-cart-heading"><div><span class="kicker">COURSE SELECTION</span><h2>選課清單 <span class="cal-result-count">${items.length} 門</span></h2><p class="muted small">選擇想參加的課程，完成確認後即可查看清單。</p></div></div>${items.length?`<ul class="demo-cart-items">${items.map(c=>`<li><div><strong>${escapeHtml(c.name)}</strong><small>${escapeHtml(c.category)} · 研習目標 ${fmtTime(c.requiredSeconds)}</small></div><div class="demo-cart-buttons"><button type="button" class="btn outline" data-demo-detail="${c.id}">查看介紹</button><button type="button" class="btn light" data-demo-remove="${c.id}" aria-label="從選課清單移除 ${escapeHtml(c.name)}">移除</button></div></li>`).join('')}</ul>`:'<p class="demo-cart-empty">尚未加入課程。請點選月曆內的課程名稱，開啟介紹後按「加入選課清單」。</p>'}</section>`}
let demoModalLastFocus=null;
function closeDemoDetail(){const node=document.getElementById('demoCourseDialog');if(!node)return;const video=node.querySelector('video');if(video){video.pause();video.removeAttribute('src');video.load()}node.remove();demoModalLastFocus?.focus?.();demoModalLastFocus=null}
function openDemoDetail(id){const c=demoPreviewCourse(id);if(!c){toast('找不到此課程，請重新整理。');return}closeDemoDetail();demoModalLastFocus=document.activeElement;const schedule=scheduleOf(c.id);const inCart=demoCart.includes(c.id);const owned=state.my.some(x=>x.id===c.id);const content=`<div class="demo-modal-backdrop" id="demoCourseDialog"><section class="demo-modal" role="dialog" aria-modal="true" aria-labelledby="demoCourseHeading" tabindex="-1"><button class="demo-modal-close" type="button" data-demo-close aria-label="關閉課程介紹">×</button><span class="kicker">COURSE INTRODUCTION · 課程介紹</span><h2 id="demoCourseHeading">${escapeHtml(c.name)}</h2><p class="demo-modal-category">${escapeHtml(c.category)}　·　研習目標 ${fmtTime(c.requiredSeconds)}</p><p class="demo-modal-description">${escapeHtml(c.description)}</p><p class="demo-modal-hint">請登入並選修後，從「進入課程」觀看本課程影片。</p><p class="demo-modal-hint">請確認課程介紹後再加入選課清單。</p><p class="demo-modal-meta">${schedule?'管理端排程：'+dateText(schedule.openDate)+' ～ '+dateText(schedule.closeDate):'正式開課日期待管理端公告'}${owned?'　｜　你已正式選修此課程':''}</p><div class="demo-modal-actions"><button class="btn primary" type="button" data-demo-add="${c.id}" ${inCart?'disabled':''}>${inCart?'已加入選課清單':'＋ 加入選課清單'}</button></div></section></div>`;document.body.insertAdjacentHTML('beforeend',content);document.querySelector('.demo-modal')?.focus()}
function refreshDemoCart(){if(state.page==='courses')render('courses')}
const escapeHtml=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const fmtTime=s=>{s=Math.max(0,Math.floor(s||0));return [Math.floor(s/3600),Math.floor(s%3600/60),s%60].map(v=>String(v).padStart(2,'0')).join(':')};
function toast(message,isError=false){window.NtcuNotify.message(message,isError)}
async function api(path,{method='GET',body}={}){
  const r=await fetch('/api'+path,{method,credentials:'same-origin',headers:{...(method!=='GET'?{'X-CSRF-TOKEN':state.csrf,'Content-Type':'application/json'}:{})},body:body===undefined?undefined:JSON.stringify(body)});
  let data;try{data=await r.json()}catch{data={error:'伺服器回傳格式有誤'}}
  if(!r.ok)throw Error(data.error||data.title||`伺服器錯誤 ${r.status}`);
  return data;
}
async function loadAll(){let d=await api('/session');state.csrf=d.csrf;state.user=d.user;let [courses,announcements,faqs,schedules]=await Promise.all([api('/courses'),api('/announcements'),api('/faq'),api('/course-schedules')]);Object.assign(state,{courses,announcements,faqs,schedules});await reloadMy();updateHeader()}
function buildDemoMy(){return state.courses.slice(0,3).map((c,i)=>({...c,hasVideo:true,watchedSeconds:[c.requiredSeconds,Math.round(c.requiredSeconds*.42),0][i],bestScore:[92,-1,-1][i],completed:i===0,passed:i===0}))}
function setDemoSchedules(){state.demoSchedules=state.courses.slice(0,3).map((c,i)=>({courseId:c.id,openDate:['2026-11-03','2026-11-10','2026-11-17'][i],closeDate:['2026-11-29','2026-11-30','2026-11-30'][i]}))}
async function reloadMy(){state.demoPreview=false;state.my=state.user?await api('/my-courses'):[]}

function updateHeader(){const signedIn=!!state.user;$('#loginNav').classList.toggle('hidden',signedIn);$('#registerNav').classList.toggle('hidden',signedIn);$('#logoutNav').classList.toggle('hidden',!signedIn);const w=$('#welcome');w.classList.toggle('hidden',!signedIn);w.textContent=signedIn?`您好，${state.user?state.user.name:(demoStore('profile',{name:'教師'}).name||'教師').replace(/^示範教師$/,'教師')}`:'';$('#loginNav span').textContent='會員登入'}
function stopWatch(){if(state.watchTimer){clearInterval(state.watchTimer);state.watchTimer=null}for(const id of ['learningVideo','demoLearningVideo']){const v=document.getElementById(id);if(v)v.pause()}state.watchSession=null}
// Homepage course playback is a modal presentation of the existing learning workflow.
let coursePlayerLastFocus=null;
let coursePlayerDemoTimer=null;
let coursePlayerDemoElapsed=0;
function playerContextActive(id){return Number(state.activeCourse)===Number(id)&&(state.page==='watch'||!!document.getElementById('coursePlayerDialog'))}
function closeCoursePlayer({restoreFocus=true}={}){
 const dialog=document.getElementById('coursePlayerDialog');if(!dialog)return;
 if(coursePlayerDemoTimer){clearInterval(coursePlayerDemoTimer);coursePlayerDemoTimer=null}
 stopWatch();
 const video=dialog.querySelector('video');if(video){video.pause();video.removeAttribute('src');video.load()}
 dialog.remove();document.body.classList.remove('course-player-open');state.activeCourse=null;
 const focus=coursePlayerLastFocus;coursePlayerLastFocus=null;
 if(restoreFocus && focus?.isConnected)focus.focus({preventScroll:true});
}
function coursePlayerVideo(){return document.querySelector('#coursePlayerDialog video')}
function updateCoursePlayerTime(){const v=coursePlayerVideo();if(!v)return;const current=document.getElementById('coursePlayerPosition');const duration=document.getElementById('coursePlayerDuration');if(current)current.textContent=fmtTime(v.currentTime);if(duration)duration.textContent=Number.isFinite(v.duration)?fmtTime(v.duration):'--:--:--'}
function openCoursePlayer(id){
 if(!state.user){toast('請先登入後觀看課程。');nav('login');return}
 const c=state.my.find(x=>Number(x.id)===Number(id));if(!c)return;
 if(!state.demoPreview&&!c.hasVideo){toast('此課程尚未上傳影片教材。');return}
 closeDemoDetail();closeCoursePlayer();coursePlayerLastFocus=document.activeElement;
 state.activeCourse=Number(id);coursePlayerDemoElapsed=0;
 const isDemo=state.demoPreview;
 const markup=`<div id="coursePlayerDialog" class="course-player-backdrop"><section class="course-player-dialog" role="dialog" aria-modal="true" aria-labelledby="coursePlayerTitle" aria-describedby="coursePlayerHelp" tabindex="-1"><header class="course-player-header"><div><span class="kicker">MY LEARNING · 課程學習</span><h2 id="coursePlayerTitle">${escapeHtml(c.name)}</h2></div><button type="button" class="course-player-close" data-player-close aria-label="關閉課程播放器">×</button></header><p id="coursePlayerHelp" class="course-player-help">播放器可操作播放、暫停、音量、進度、全螢幕及倍速；有效研習時數另依伺服器驗證。</p><div class="course-player-layout"><div class="course-player-main"><video id="${isDemo?'demoLearningVideo':'learningVideo'}" controls playsinline preload="metadata" ${isDemo?'src="/videos/demo.mp4"':''} aria-label="${escapeHtml(c.name)} 研習影片"></video><div class="course-player-controls"><span class="course-player-clock" aria-live="off">播放位置：<output id="coursePlayerPosition">00:00:00</output> ／ <output id="coursePlayerDuration">--:--:--</output></span><label for="coursePlayerSpeed">播放速度 <select id="coursePlayerSpeed"><option value="0.75">0.75×</option><option selected value="1">1×</option><option value="1.25">1.25×</option><option value="1.5">1.5×</option><option value="2">2×</option></select></label><button type="button" class="btn light" data-player-restart>從頭播放</button><button type="button" class="btn light" data-player-fullscreen>全螢幕</button></div><p class="course-player-note">${isDemo?'目前為展示影片：即時播放時間不代表正式有效研習時數。':'播放進度將由伺服器定期核驗；快轉與重複區間不保證累計為有效時數。'}字幕需由後台提供字幕檔，若無字幕檔不會虛構字幕。</p></div><aside class="course-player-aside"><span class="kicker">LEARNING PROGRESS</span><h3>本課程進度</h3><p>${escapeHtml(c.description)}</p><div class="stat"><span>${isDemo?'展示觀看時間（本次）':'已累計有效觀看'}</span><strong id="watchedCounter">${isDemo?'00:00:00':fmtTime(c.watchedSeconds)}</strong><div class="mini-progress" role="progressbar" aria-label="${isDemo?'影片播放進度':'有效觀看時數進度'}" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${isDemo?0:Math.min(100,Math.round(100*c.watchedSeconds/Math.max(c.requiredSeconds,1)))}"><div id="watchedBar" style="width:${isDemo?0:Math.min(100,100*c.watchedSeconds/Math.max(c.requiredSeconds,1))}%"></div></div><small>研習要求 ${fmtTime(c.requiredSeconds)}</small></div><p class="hint notice" id="watchMsg" role="status">${isDemo?'展示模式：不寫入正式學習紀錄。':'正在連線學習時數服務...'}</p><div class="course-player-actions"><button type="button" class="btn primary" disabled data-watch-gated title="請先完整觀看本課程所有影片" data-action="go-exam" data-id="${c.id}">參加線上測驗</button><button type="button" class="btn outline" disabled data-watch-gated title="請先完整觀看本課程所有影片" data-player-survey="${c.id}">${surveyReceipts().some(r=>String(r.courseId)===String(c.id))?'查看已填問卷':'課程滿意度問卷'}</button><button type="button" class="btn light" disabled data-watch-gated title="請先完整觀看本課程所有影片" data-page="progress">查看學習成果與證明</button><button type="button" class="btn light" data-page="mine">我的課程</button></div></aside></div>${videoSurveyPanel(c.id)}</section></div>`;
 document.body.insertAdjacentHTML('beforeend',markup);
 document.body.classList.add('course-player-open');
 const v=coursePlayerVideo();v.addEventListener('timeupdate',updateCoursePlayerTime);v.addEventListener('loadedmetadata',updateCoursePlayerTime);v.addEventListener('durationchange',updateCoursePlayerTime);
 document.querySelector('#coursePlayerDialog .course-player-dialog')?.focus();
 if(isDemo){
  v.addEventListener('ended',()=>{updateCoursePlayerTime();showVideoSurveyAfterEnd(id)});
  coursePlayerDemoTimer=setInterval(()=>{
   if(!document.getElementById('coursePlayerDialog'))return;
   if(v&&!v.paused&&!v.seeking&&!v.ended){coursePlayerDemoElapsed++;
    const counter=document.getElementById('watchedCounter');if(counter)counter.textContent=fmtTime(coursePlayerDemoElapsed);
    const percent=Number.isFinite(v.duration)&&v.duration>0?Math.min(100,Math.round(v.currentTime/v.duration*100)):0;
    const bar=document.getElementById('watchedBar');if(bar)bar.style.width=percent+'%';
    const progress=bar?.parentElement;if(progress)progress.setAttribute('aria-valuenow',String(percent));
   }
  },1000);
 }else initWatch(id);
}
document.addEventListener('click',ev=>{
 if(!document.getElementById('coursePlayerDialog'))return;
 if(ev.target.closest('[data-player-close]')||ev.target.id==='coursePlayerDialog'){ev.preventDefault();closeCoursePlayer();return}
 const v=coursePlayerVideo();if(!v)return;
 if(ev.target.closest('[data-player-restart]')){v.currentTime=0;v.play().catch(()=>{});return}
 if(ev.target.closest('[data-player-fullscreen]')){if(document.fullscreenElement)document.exitFullscreen?.();else v.requestFullscreen?.().catch(()=>{});return}
 const survey=ev.target.closest('[data-player-survey]');if(survey){ev.preventDefault();const id=Number(survey.dataset.playerSurvey);const done=surveyReceipts().some(r=>String(r.courseId)===String(id));surveySelectedId=id;surveyDetailCourseId=done?String(id):null;surveyPanelMode=done?'history':'form';nav('survey')}
});
document.addEventListener('change',ev=>{if(ev.target?.id==='coursePlayerSpeed'){const v=coursePlayerVideo();if(v)v.playbackRate=Number(ev.target.value)||1}});
document.addEventListener('keydown',ev=>{
 const modal=document.querySelector('#coursePlayerDialog .course-player-dialog');if(!modal)return;
 if(ev.key==='Escape'&&!document.fullscreenElement){ev.preventDefault();closeCoursePlayer();return}
 if(ev.key!=='Tab')return;
 const items=[...modal.querySelectorAll('button:not(:disabled),select,video[controls],a[href],input:not(:disabled)')].filter(el=>el.getClientRects().length&&!el.closest('[hidden]'));
 if(!items.length)return;
 const first=items[0],last=items[items.length-1];
 if(ev.shiftKey&&(document.activeElement===first||document.activeElement===modal)){ev.preventDefault();last.focus()}
 else if(!ev.shiftKey&&(document.activeElement===last||document.activeElement===modal)){ev.preventDefault();first.focus()}
});
let courseReturn=null;
function returnToCourse(){if(!courseReturn)return;const saved=courseReturn;courseReturn=null;state.playerResume=saved;nav(saved.page);openCoursePlayer(saved.id);}
document.addEventListener('click',e=>{if(e.target.closest('[data-return-course]')){e.preventDefault();returnToCourse();}});

const pageBackStack=[];
let currentRoute=null,returningPage=false;
function rememberPage(page,params){
 if(!returningPage&&currentRoute&&(currentRoute.page!==page||JSON.stringify(currentRoute.params)!==JSON.stringify(params))){
  pageBackStack.push({...currentRoute,scroll:window.scrollY||0,listScroll:document.getElementById('myCourseScroll')?.scrollTop||0});
  if(pageBackStack.length>30)pageBackStack.shift();
 }
 currentRoute={page,params:{...params}};
 const button=document.getElementById('siteBackButton');if(button)button.hidden=pageBackStack.length===0;
}
function goPreviousPage(){
 const previous=pageBackStack.pop();if(!previous)return;
 returningPage=true;
 try{nav(previous.page,previous.params);}finally{returningPage=false;}
 requestAnimationFrame(()=>{window.scrollTo(0,previous.scroll);const list=document.getElementById('myCourseScroll');if(list)list.scrollTop=previous.listScroll;});
}
document.addEventListener('click',event=>{if(event.target.closest('[data-site-back]')){event.preventDefault();goPreviousPage();}});
function nav(page,params={}){rememberPage(page,params);const player=document.getElementById('coursePlayerDialog');if(player&&['exam','survey','progress'].includes(page)){const video=coursePlayerVideo();courseReturn={id:Number(state.activeCourse),page:state.page,videoId:Number(video?.dataset.videoId)||null,position:video?.currentTime||0};}else if(!['exam','survey','progress'].includes(page)){courseReturn=null;}closeCoursePlayer({restoreFocus:false});closeDemoDetail();stopWatch();state.page=page;$$('#nav button').forEach(x=>{const active=x.dataset.page===page;x.classList.toggle('on',active);if(active)x.setAttribute('aria-current','page');else x.removeAttribute('aria-current')});render(page,params);window.scrollTo(0,0);requestAnimationFrame(()=>{const heading=$('#app h1');if(heading){heading.setAttribute('tabindex','-1');heading.focus({preventScroll:true})}})}
function head(title,description=''){
 const portraits={news:1,courses:2,mine:3,progress:4,survey:5,faq:6,downloads:7,contact:8,profile:9,assistant:6,login:9,register:9,forgot:9,reset:9,watch:3,exam:4};
 const portrait=String(portraits[state.page]??1).padStart(2,'0');
 return (courseReturn?`<div class="course-return-bar"><span>課程學習</span><button type="button" class="btn outline" data-return-course>← 返回課程影片</button></div>`:'')+`<div class="page-head page-head-illustrated"><div class="page-head-copy"><h1>${escapeHtml(title)}${['login','mine'].includes(state.page)?` <button type="button" class="login-intro-play" data-login-intro aria-controls="loginIntroVideo" aria-label="播放頁面介紹（含聲音）" title="播放頁面介紹（含聲音）"><span class="home-hero-glyph" aria-hidden="true"></span></button>`:''}</h1><p>${escapeHtml(description)}</p></div>${['login','mine'].includes(state.page)?`<video id="loginIntroVideo" class="page-head-portrait login-intro-video" playsinline preload="none" hidden aria-label="頁面介紹影片"><source src="videos/${state.page==='mine'?'mine-side':'login-side'}.mp4?v=20261130-reminders" type="video/mp4"></video>`:''}<img class="page-head-portrait page-head-portrait-image" src="/images/b${portrait}.png?v=20261121-transparent1" alt="" aria-hidden="true" width="170" height="170"></div>`;
}
function assistantPage(){
 return head('AI 助理','網站操作解答與教材內文檢索，提供可追溯的資料來源')+`<section class="ai-layout" aria-label="網站 AI 助理">
 <div class="panel ai-main">
  <div class="ai-head"><div class="ai-orb" aria-hidden="true">✦</div><div><h2>有什麼可以幫你？</h2><p>可以詢問選課、影片時數、測驗、研習證明，或直接搜尋教材內容。</p></div></div>
  <div id="assistantConversation" class="ai-conversation" aria-label="問答紀錄" aria-live="polite" aria-relevant="additions text">
    <div class="ai-msg ai-response"><strong>網站助理</strong><p>您好！請選擇常見問題，或輸入想查詢的網站功能與教材關鍵字。我會列出回答依據。</p></div>
  </div>
  <form id="assistantAskForm" class="ai-form"><label for="assistantQuestion">輸入問題或教材關鍵字</label><div class="ai-input-row"><textarea id="assistantQuestion" name="question" maxlength="300" rows="2" required placeholder="例如：觀看時數怎麼計算？" aria-describedby="assistantHelp"></textarea><button class="btn primary" id="assistantSubmit" type="submit">送出問題</button></div>
  <p id="assistantHelp" class="ai-help">目前提供網站內容檢索及來源摘要，不會把找不到的內容當作事實。請勿輸入身分證字號或密碼。</p></form>
 </div><aside class="panel ai-side"><h2>常見問題</h2><div class="ai-suggestions">${['如何選課？','有效觀看時數怎麼計算？','如何取得研習證明？','忘記密碼怎麼辦？','教材在哪裡下載？','線上測驗可以重考嗎？'].map(q=>`<button type="button" class="ai-prompt" data-ai-prompt="${escapeHtml(q)}">${escapeHtml(q)} <span aria-hidden="true">›</span></button>`).join('')}</div>
 <div class="ai-tip"><strong>資料來源</strong><p>網站使用說明、常見問答、已發布課程、公告，以及你有權查看的下載教材。</p><p>PDF 暫提供標題與分類搜尋；文字及部分 Office 文件可檢索內文。</p></div></aside>
 </section>`;
}
let assistantBusy=false;
function appendAssistantMessage(role,message,sources=[]){
 const log=document.getElementById('assistantConversation');if(!log)return;
 const el=document.createElement('article');el.className='ai-msg '+(role==='user'?'ai-question':'ai-response');
 const label=document.createElement('strong');label.textContent=role==='user'?'我的問題':'網站助理';
 const content=document.createElement('p');content.textContent=message;
 el.append(label,content);
 if(sources.length){const box=document.createElement('div');box.className='ai-sources';const title=document.createElement('b');title.textContent='查詢來源';box.append(title);const list=document.createElement('ul');
  for(const src of sources){const li=document.createElement('li');const a=document.createElement('a');a.href=src.url;a.textContent=`${src.title}（${src.type}）`;if(src.url.startsWith('/api/downloads/'))a.setAttribute('download','');li.append(a);list.append(li)}box.append(list);el.append(box)}
 log.append(el);log.scrollTop=log.scrollHeight;
}
async function askAssistant(question){
 const q=question.trim();if(assistantBusy||q.length<2)return;
 assistantBusy=true;const btn=document.getElementById('assistantSubmit');if(btn){btn.disabled=true;btn.textContent='查詢中…'}
 appendAssistantMessage('user',q);
 const inp=document.getElementById('assistantQuestion');if(inp)inp.value='';
 try{const result=await api('/assistant/ask',{method:'POST',body:{question:q}});appendAssistantMessage('assistant',result.answer,result.sources||[])}
 catch(error){appendAssistantMessage('assistant','目前查詢未成功：'+error.message+'。請稍後重試。')}
 finally{assistantBusy=false;const current=document.getElementById('assistantSubmit');if(current){current.disabled=false;current.textContent='送出問題'}document.getElementById('assistantQuestion')?.focus()}
}
document.addEventListener('submit',ev=>{if(ev.target.id!=='assistantAskForm')return;ev.preventDefault();askAssistant(document.getElementById('assistantQuestion')?.value||'')});
document.addEventListener('click',ev=>{const b=ev.target.closest('[data-ai-prompt]');if(b)askAssistant(b.dataset.aiPrompt)});
function needLogin(){return `<div class="panel empty"><strong>請先登入會員</strong><p>登入後即可選修、觀看影片及查詢個人研習成果。</p><button class="btn primary" data-page="login">會員登入</button><button class="btn light" data-page="register">註冊新帳號</button></div>`}
function render(page,params={}){
 const app=$('#app'); if(!state.user&&!state.demoPreview&&['mine','progress','profile','survey','watch','exam'].includes(page)){app.innerHTML=head('會員專區')+needLogin();return}
 const views={home:homePage,news:newsPage,courses:coursesPage,mine:minePage,progress:progressPage,login:loginPage,register:registerPage,forgot:forgotPage,reset:resetPage,profile:profilePage,faq:faqPage,downloads:downloadPage,contact:contactPage,assistant:assistantPage,survey:surveyPage,watch:watchPage,exam:examPage};
 app.innerHTML=(state.demoPreview&&demoViews[page]?demoViews[page](params):(views[page]||homePage)(params));
 if(page==='survey')surveyUpdateProgress();
 if(page==='downloads')loadDownloadLibrary();
 if(state.demoPreview){if(page==='watch')initDemoWatch(params.id);return}
 if(page==='watch')initWatch(params.id);
 if(page==='exam')initExam(params.id);
 if(page==='profile')loadProfile();
}
function homePage(){
 ecSlideIndex=0;
 const ordered=state.courses.slice().sort((a,b)=>(Date.parse(b.publishDate)||0)-(Date.parse(a.publishDate)||0)||Number(b.id)-Number(a.id));
 const picks=ordered.slice(0,3);
 const recommended=ordered.filter(c=>String(c.tag||'').split(/[,，、;；\s]+/).includes('推薦')).slice(0,3);
 const slides=[
  ['文化理解・專業成長','原住民族教育師資<br>線上研習課程平台','讓文化走進教室，讓教育持續發光。透過線上課程、影片學習與測驗，陪伴每一位教育工作者累積專業。','探索研習課程','courses'],
  ['自主學習・數位連結','依自己的步調<br>開啟學習旅程','從選課行事曆找到合適課程，隨時查看觀看進度、測驗成績與研習成果。','前往我的課程','mine'],
  ['多元視野・共享資源','共享文化知識<br>拓展教學視野','掌握研習消息，探索教材與教學資源，將每一次學習帶回教育現場。','查看最新公告','news']
 ];
 return `<div class="educat-home">
 <section class="ec-hero educat-slider" aria-label="研習平台主視覺輪播" aria-roledescription="輪播">
 ${slides.map((s,i)=>`<div class="ec-slide" data-ec-slide="${i}" ${i?'hidden':''} role="group" aria-label="第 ${i+1} 張，共 ${slides.length} 張">${i===0?`<video class="home-hero-video" id="homeHeroVideo" playsinline preload="none" poster="images/educat/entry-1.jpg" aria-hidden="true" tabindex="-1"><source src="videos/home-hero.mp4" type="video/mp4"></video>`:''}<div class="ec-slide-copy"><span class="ec-eyebrow">${s[0]}</span><${i?'h2':'h1'}>${s[1]}</${i?'h2':'h1'}><span class="educat-title-rule" aria-hidden="true"></span><p>${s[2]}</p><div class="ec-hero-actions">${i===0?`<button type="button" class="home-hero-sound" aria-controls="homeHeroVideo" aria-label="播放背景影片（含聲音）" title="播放背景影片（含聲音）" data-hero-sound><span class="home-hero-glyph" aria-hidden="true"></span></button>`:`<button type="button" class="ec-hero-cta" data-page="${s[4]}">${s[3]} <span aria-hidden="true">→</span></button>`}</div></div></div>`).join('')}
 <div id="ecSlideStatus" class="sr-only" role="status" aria-live="polite">第 1 張橫幅，共 ${slides.length} 張</div>
 <button type="button" class="ec-hero-arrow prev" data-ec-direction="-1" aria-label="上一張橫幅">‹</button><button type="button" class="ec-hero-arrow next" data-ec-direction="1" aria-label="下一張橫幅">›</button>
 <div class="educat-slide-dots" role="group" aria-label="選擇橫幅">${slides.map((s,i)=>`<button type="button" class="educat-slide-dot ${i?'':'active'}" data-ec-go="${i}" aria-pressed="${i===0}" aria-label="顯示第 ${i+1} 張橫幅"><span aria-hidden="true"></span></button>`).join('')}</div>
 </section>
 </div>

 <div class="section-title" id="latest-courses"><div><span class="section-overline">LATEST COURSES</span><h2>最新研習課程</h2><p>最近上架的三門研習課程</p></div><button class="btn outline" data-page="courses">所有課程 →</button></div>
 <div class="grid course-highlight-grid">${picks.map(c=>courseCard(c)).join('')||'<p class="muted">目前尚無已上架課程。</p>'}</div><section id="recommended-courses"><div class="section-title"><div><span class="section-overline">RECOMMENDED COURSES</span><h2>推薦研習課程</h2><p>標示「推薦」的已上架課程</p></div></div><div class="grid course-highlight-grid">${recommended.map(c=>courseCard(c)).join('')||'<p class="muted">目前尚無推薦課程。</p>'}</div></section>
 <div class="section-title centered"><div><span class="section-overline">DISCOVER OUR SERVICES</span><h2>線上研習服務</h2><p>從課程選修、影片學習到線上測驗，一站完成教師研習旅程</p></div></div>
 <div class="grid three feature-grid">${[['01','課程選修','瀏覽研習課程、確認課程內容與選修狀態。','courses'],['02','有效觀看時數','依影片觀看紀錄累計有效學習秒數，掌握學習進度。','mine'],['03','線上測驗與成果','完成線上測驗，查詢成績、學習數據與研習證明。','progress']].map(([n,title,desc,page])=>`<article class="card feature-card"><span class="feature-number">${n}</span><div class="feature-icon" aria-hidden="true">${n==='01'?'▤':n==='02'?'▶':'✓'}</div><h3>${title}</h3><p>${desc}</p><button class="text-link" data-page="${page}">瞭解更多 <span aria-hidden="true">→</span></button></article>`).join('')}</div>
 <section class="registration-callout"><div><span class="section-overline">JOIN THE COMMUNITY</span><h2>開啟你的專業學習旅程</h2><p>加入研習平台，隨時查看學習進度、測驗成績與研習成果。</p><button class="btn warn" data-page="${state.user?'mine':'register'}">${state.user?'前往我的課程':'立即註冊'} →</button></div><div class="callout-stats" aria-hidden="true"><strong>學習 · 交流 · 成長</strong><span>INDIGENOUS EDUCATION</span></div></section>
 <div class="section-title"><div><span class="section-overline">LATEST NEWS</span><h2>最新公告</h2><p>研習資訊與平台消息</p></div><button class="btn outline" data-page="news">全部公告 →</button></div><div class="news-grid">${state.announcements.slice(0,3).map(a=>`<article class="news-item"><div class="news-date">${new Date(a.publishedUtc).toLocaleDateString('zh-TW')}</div><h3>${escapeHtml(a.title)}</h3><p>${escapeHtml(a.body)}</p></article>`).join('')}</div>`;
}
// Announcement dates consistently use the site's Taiwan time zone.
function announcementDay(value){
 const date=new Date(value);if(Number.isNaN(date.getTime()))return '';
 const parts=new Intl.DateTimeFormat('en-US',{timeZone:'Asia/Taipei',year:'numeric',month:'2-digit',day:'2-digit'}).formatToParts(date);
 const part=type=>parts.find(p=>p.type===type).value;
 return `${part('year')}-${part('month')}-${part('day')}`;
}
function filterAnnouncements(items,{start='',end='',keyword=''}={}){
 const terms=keyword.normalize('NFKC').trim().toLocaleLowerCase('zh-TW').split(/\s+/).filter(Boolean);
 return items.filter(a=>{
  const day=announcementDay(a.publishedUtc);
  const text=`${a.title||''} ${a.body||''}`.normalize('NFKC').toLocaleLowerCase('zh-TW');
  return (!start||(day&&day>=start))&&(!end||(day&&day<=end))&&terms.every(term=>text.includes(term));
 }).slice().sort((a,b)=>new Date(b.publishedUtc)-new Date(a.publishedUtc));
}
function announcementRows(items){return items.map(a=>{
 const day=announcementDay(a.publishedUtc);
 return `<article class="list-row"><span class="kicker">公告日期｜${day?`<time datetime="${day}">${day.replaceAll('-','/')}</time>`:'日期未提供'}</span><h3>${escapeHtml(a.title)}</h3><p class="news-body">${escapeHtml(a.body)}</p></article>`;
}).join('')||'<p class="hint">沒有符合條件的公告，請調整日期或關鍵字，或按「清除條件」查看全部公告。</p>'}
function newsPage(){const items=filterAnnouncements(state.announcements);return head('公告資訊','最新研習消息與系統公告')+`
 <section class="panel news-search-panel" aria-labelledby="newsSearchHeading">
 <h2 id="newsSearchHeading">搜尋公告</h2>
 <p id="newsSearchHelp" class="muted">日期以臺灣時間為準，包含起日與迄日；可只填一端。關鍵字搜尋標題與內文，多個詞請以空格分隔。</p>
 <form id="newsSearchForm" class="news-search" role="search" aria-label="公告搜尋" aria-describedby="newsSearchHelp">
 <div class="field"><label for="newsStart">開始日期</label><input id="newsStart" name="start" type="date" aria-describedby="newsSearchHelp newsSearchError"></div>
 <div class="field"><label for="newsEnd">結束日期</label><input id="newsEnd" name="end" type="date" aria-describedby="newsSearchHelp newsSearchError"></div>
 <div class="field"><label for="newsKeyword">關鍵字</label><input id="newsKeyword" name="keyword" type="search" placeholder="搜尋公告標題或內文" aria-describedby="newsSearchHelp"></div>
 <div class="news-search-actions"><button type="submit" class="btn primary" aria-controls="newsResults">搜尋公告</button><button type="reset" class="btn light" aria-controls="newsResults">清除條件</button></div>
 </form><p id="newsSearchError" class="news-search-error" role="alert" aria-atomic="true"></p>
 </section>
 <section class="panel news-results" aria-labelledby="newsResultsHeading"><h2 id="newsResultsHeading">公告列表</h2>
 <p id="newsResultCount" role="status" aria-live="polite" aria-atomic="true">顯示全部 ${items.length} 則公告。</p><div id="newsResults">${announcementRows(items)}</div></section>`}
function updateNewsResults(filters,reset=false){
 const items=filterAnnouncements(state.announcements,filters);
 $('#newsResults').innerHTML=announcementRows(items);
 $('#newsResultCount').textContent=reset?`已清除條件，顯示全部 ${items.length} 則公告。`:`找到 ${items.length} 則公告（共 ${state.announcements.length} 則）。`;
}
document.addEventListener('submit',event=>{
 if(event.target.id!=='newsSearchForm')return;
 event.preventDefault();
 const start=$('#newsStart'),end=$('#newsEnd'),error=$('#newsSearchError');
 if(start.value&&end.value&&start.value>end.value){
  error.textContent='結束日期不可早於開始日期，請調整日期後重新搜尋。';
  end.setAttribute('aria-invalid','true');end.focus();return;
 }
 error.textContent='';end.removeAttribute('aria-invalid');
 updateNewsResults({start:start.value,end:end.value,keyword:$('#newsKeyword').value});
});
document.addEventListener('input',event=>{
 if(!['newsStart','newsEnd'].includes(event.target.id))return;
 $('#newsEnd').removeAttribute('aria-invalid');$('#newsSearchError').textContent='';
});
document.addEventListener('reset',event=>{
 if(event.target.id!=='newsSearchForm')return;
 $('#newsSearchError').textContent='';$('#newsEnd').removeAttribute('aria-invalid');
 updateNewsResults({},true);
});
function courseCard(c,owned=false){let e=state.my.find(x=>x.id===c.id);let idx=Math.max(0,state.courses.findIndex(x=>x.id===c.id))%4;return `<article class="card course-card"><div class="course-image"><img class="public-course-cover" src="${c.hasCover?`api/courses/${Number(c.id)}/cover`:'images/course-default-cover.png'}" alt="" loading="lazy"></div><div class="course-body"><span class="course-label">${escapeHtml(c.category)}</span><h3>${escapeHtml(c.name)}</h3>${String(c.description||'').length>100?`<details class="course-description"><summary><span class="course-description-short">${escapeHtml(String(c.description).slice(0,100))}…</span><span class="course-description-toggle">展開說明</span></summary><p>${escapeHtml(c.description)}</p></details>`:`<p>${escapeHtml(c.description)}</p>`}<div class="small muted course-meta">${c.hasVideo?'可播放教材':'教材準備中'} · 研習目標 ${fmtTime(c.requiredSeconds)}</div>${e?`<div class="mini-progress"><div style="width:${Math.min(100,e.watchedSeconds/c.requiredSeconds*100)}%"></div></div><div class="small muted">累計 ${fmtTime(e.watchedSeconds)}${e.completed?' · 已完成':''}</div>`:''}<div class="bottom"><button class="btn primary" data-action="${e?'open-course':'enroll'}" data-id="${c.id}">${e?'進入課程':'選修課程'} →</button></div></div></article>`}
// 服務建議書第 28～29 頁：選課行事曆與個人研習行事曆。日期來自 /api/course-schedules。
const isoDay = (y,m,d) => `${y}-${String(m).padStart(2,'0')}-${String(d).padStart(2,'0')}`;
const labelMonth = ym => {const [y,m]=ym.split('-');return `${y} 年 ${Number(m)} 月`};
function moveMonth(ym,offset){const [y,m]=ym.split('-').map(Number);const t=new Date(y,m-1+offset,1);return isoDay(t.getFullYear(),t.getMonth()+1,1).slice(0,7)}
function scheduleOf(id){return state.schedules.find(s=>s.courseId===id)||(state.demoPreview?state.demoSchedules.find(s=>s.courseId===id):null)}
function dateText(str){if(!str)return '日期待公告';const [y,m,d]=str.split('-');return `${y}/${m}/${d}`}
function scheduleRelevant(schedule,day){return !!schedule && schedule.openDate<=day && day<=schedule.closeDate}
function courseStatus(c,mode,day){if(mode==='mine')return c.completed?'已完成':c.watchedSeconds>0?'修習中':'待修習';let sch=scheduleOf(c.id);if(state.my.some(x=>x.id===c.id))return '已選修';if(!sch)return '日期待公告';return day<sch.openDate?'尚未開放':day>sch.closeDate?'已截止':'可選修'}
function scheduleDays(ym,mode,courses,filter){const days={};for(const c of courses){const sch=scheduleOf(c.id);if(!sch)continue;const start=new Date(`${sch.openDate}T12:00:00`),end=new Date(`${sch.closeDate}T12:00:00`);if(!(start<=end))continue;const pointer=new Date(start);let guard=0;while(pointer<=end && guard++<450){const day=isoDay(pointer.getFullYear(),pointer.getMonth()+1,pointer.getDate());if(day.startsWith(ym)){const old=days[day]||{count:0,opens:0,ends:0,active:0};old.count++;old.active++;if(day===sch.openDate)old.opens++;if(day===sch.closeDate)old.ends++;days[day]=old}pointer.setDate(pointer.getDate()+1)}}return days}
function matchesCourse(c,mode,f,ignoreDate=false){const sch=scheduleOf(c.id),query=f.keyword.trim().toLowerCase(),now=isoDay(new Date().getFullYear(),new Date().getMonth()+1,new Date().getDate());if(query&&!`${c.name} ${c.category} ${c.description}`.toLowerCase().includes(query))return false;if(f.category!=='全部'&&c.category!==f.category)return false;const status=courseStatus(c,mode,now);if(f.status!=='全部'){
 if(mode==='mine'&&status!==f.status)return false;
 if(mode==='courses'){
  if(f.status==='已選修'&&!state.my.some(x=>x.id===c.id))return false;
  if(f.status==='可選修'&&(status!=='可選修'))return false;
  if(f.status==='即將截止'&&(!sch||sch.closeDate<now||((new Date(`${sch.closeDate}T12:00:00`)-new Date(`${now}T12:00:00`))/86400000)>7))return false;
 }
}
if(!ignoreDate&&f.day&&(!sch||!scheduleRelevant(sch,f.day)))return false;
if(!ignoreDate&&!f.day&&sch&&!((sch.openDate.slice(0,7)<=f.month)&&(sch.closeDate.slice(0,7)>=f.month)))return false;
if(!ignoreDate&&!f.day&&!sch)return false;
return true}
function calendarPage(mode){const mine=mode==='mine';const f=state.calendar[mode];const all=mine?state.my:state.courses;const filteredByConditions=all.filter(c=>matchesCourse(c,mode,{...f,day:''},true));const shown=all.filter(c=>matchesCourse(c,mode,f));const categories=['全部',...new Set(all.map(c=>c.category))];const options=(mine?['全部','待修習','修習中','已完成']:['全部','可選修','已選修','即將截止']);const [year,month]=f.month.split('-').map(Number);const offset=new Date(year,month-1,1).getDay();const daysInMonth=new Date(year,month,0).getDate();const eventDays=scheduleDays(f.month,mode,filteredByConditions,f);const today=isoDay(new Date().getFullYear(),new Date().getMonth()+1,new Date().getDate());const selected=f.day;const title=mine?'我的課程':'選課專區';let header=head(title,mine?'個人研習行事曆與修課狀態，可依日期查看已選修課程':'行事曆＋課程清單：依開放日期、課程類別與關鍵字選修課程');
let cells='';const dayEvents=demoEventsFor(f.month);
for(let x=0;x<Math.ceil((offset+daysInMonth)/7)*7;x++){
 const d=x-offset+1;
 if(d<1||d>daysInMonth){cells+='<div class="cal-cell cal-spacer" aria-hidden="true"></div>';continue}
 const day=isoDay(year,month,d),e=eventDays[day];
 const demoForDay=mine?[]:dayEvents.filter(item=>item.day===d&&matchesCourse(item.course,'courses',{...f,day:''},true));
 const badge=e?.ends?'截止':e?.opens?'開課':e?'可選':'';
 const cls=e?.ends?'end':e?.opens?'open':'active';
 cells+=`<div class="cal-cell cal-day ${e?'has-event':''} ${selected===day?'selected':''} ${today===day?'today':''} ${demoForDay.length?'demo-event-day':''}"><button type="button" class="cal-date-button" data-cal-day="${day}" data-cal-mode="${mode}" aria-pressed="${selected===day}" aria-label="${dateText(day)}，${demoForDay.length?`${demoForDay.length} 門課程`:(e?`${e.count} 門課程，${badge}`:'無排程')}"><span class="cal-number">${d}</span>${mine&&e?`<span class="cal-tag ${cls}">${badge}</span>`:''}</button>${demoForDay.map(item=>`<button type="button" class="cal-event-name" data-demo-detail="${item.course.id}" title="查看${escapeHtml(item.course.name)}的課程介紹">${escapeHtml(item.course.name)}</button>`).join('')}</div>`
}
const rows=shown.map(c=>{const sch=scheduleOf(c.id);const own=state.my.find(x=>x.id===c.id);const status=courseStatus(c,mode,today);const ended=sch&&today>sch.closeDate;const wait=sch&&today<sch.openDate;return `<article class="cal-course" aria-label="課程：${escapeHtml(c.name)}"><div class="cal-course-info"><div class="cal-course-title"><span class="pill">${escapeHtml(c.category)}</span><h3>${escapeHtml(c.name)}</h3><span class="pill ${status==='已完成'?'':'gold'}">${status}</span></div><p>${escapeHtml(c.description)}</p><p class="small muted">${sch?`開放期間：${dateText(sch.openDate)} ～ ${dateText(sch.closeDate)}`:'選課期間：尚未設定'}　｜　研習目標：${fmtTime(c.requiredSeconds)}</p>${own?`<div class="mini-progress"><div style="width:${Math.min(100,100*own.watchedSeconds/Math.max(1,c.requiredSeconds))}%"></div></div><p class="small muted">有效觀看：${fmtTime(own.watchedSeconds)}／${fmtTime(c.requiredSeconds)}</p>`:''}</div>${mine&&own?`<div class="cal-course-actions cal-course-links"><button type="button" class="cal-link" data-demo-detail="${c.id}">課程介紹／試播</button><span class="cal-link-sep" aria-hidden="true">|</span><button type="button" class="cal-link" data-action="open-course" data-id="${c.id}">進入課程</button><span class="cal-link-sep" aria-hidden="true">|</span><button type="button" class="cal-link" data-course-reminder="${c.id}" aria-label="設定 ${escapeHtml(c.name)} 的提醒">設定</button>${state.demoPreview||own.canCancel!==true?"":`<span class="cal-link-sep" aria-hidden="true">|</span><button type="button" class="cal-link" data-course-cancel="${c.id}" aria-label="取消選修 ${escapeHtml(c.name)}">取消</button>`}</div>`:`<div class="cal-course-actions"><button type="button" class="btn outline" data-demo-detail="${c.id}">課程介紹／試播</button>${own?`<button class="btn primary" data-action="open-course" data-id="${c.id}">進入課程</button>${mine?`<button type="button" class="btn outline" data-course-reminder="${c.id}" aria-label="設定 ${escapeHtml(c.name)} 的提醒">設定</button>`:''}`:`<button class="btn primary" data-demo-add="${c.id}" ${demoCart.includes(c.id)?'disabled':''}>${demoCart.includes(c.id)?'已加入清單':'加入選課清單'}</button>`}</div>`}</article>`}).join('')||`<div class="empty panel"><strong>此篩選條件沒有課程</strong><p>${f.day?'請改選其他日期或清除日期篩選。':'請切換月份或調整查詢條件。'}</p><button class="btn outline" data-cal-clear="${mode}">清除日期篩選</button></div>`;
return `${header}${mine?`<div class="mine-course-shortcuts"><button type="button" class="btn outline" data-home-courses="recommended-courses">推薦課程</button><button type="button" class="btn outline" data-home-courses="latest-courses">最新課程</button></div>`:''}<section class="cal-layout" aria-label="${title}行事曆"><div class="cal-panel panel"><div class="cal-heading"><div><span class="kicker">${mine?'MY LEARNING CALENDAR':'COURSE CALENDAR'}</span><h2>${labelMonth(f.month)} ${mine?'個人研習':'選課'}行事曆</h2></div><div class="cal-arrows"><button aria-label="上個月" class="cal-arrow" data-cal-shift="-1" data-cal-mode="${mode}">‹</button><button aria-label="下個月" class="cal-arrow" data-cal-shift="1" data-cal-mode="${mode}">›</button></div></div><p class="cal-support">${mine?'顯示我已選修課程的開放期間':'點選日期，查看該日可選修的課程'}</p><div class="cal-weekdays">${['日','一','二','三','四','五','六'].map(w=>`<span>${w}</span>`).join('')}</div><div class="cal-grid">${cells}</div><div class="cal-legend"><span><i class="legend-open"></i>開課</span><span><i class="legend-active"></i>選修期間</span><span><i class="legend-end"></i>截止</span></div><p class="cal-disclaimer">${mine?'狀態依個人觀看與測驗紀錄顯示。':'實際選課日期請以課程公告為準。'}</p></div><div class="cal-sidebar"><div class="panel cal-filter"><h2>篩選課程</h2><label class="field">課程類別<select data-cal-filter="category" data-cal-mode="${mode}">${categories.map(x=>`<option ${f.category===x?'selected':''} value="${escapeHtml(x)}">${escapeHtml(x)}</option>`).join('')}</select></label><label class="field">關鍵字<input data-cal-keyword="${mode}" type="search" value="${escapeHtml(f.keyword)}" placeholder="輸入課程名稱或主題"></label><label class="field">${mine?'修課狀態':'選修狀態'}<select data-cal-filter="status" data-cal-mode="${mode}">${options.map(x=>`<option ${f.status===x?'selected':''} value="${x}">${x}</option>`).join('')}</select></label><div class="actions"><button class="btn primary" data-cal-search="${mode}">搜尋課程</button><button class="btn light" data-cal-reset="${mode}">重設</button></div></div>${mine?'':'<div class="cal-tip">可透過 Tab 鍵操作日期，也能使用下方課程清單選修。</div>'}</div></section><section class="cal-results" aria-label="${mine?'我的修課清單':'可選修課程清單'}"><div class="cal-list-title"><div><span class="kicker">${mine?'MY COURSES':'COURSE LIST'}</span><h2>${mine?'我的修課清單':'課程清單'} <span class="cal-result-count">${shown.length} 門</span></h2><p>${f.day?'篩選日期：'+dateText(f.day):'顯示 '+labelMonth(f.month)+' 的排程'}${f.day?`　<button class="cal-clear-link" data-cal-clear="${mode}">清除日期 ×</button>`:''}</p></div></div><div class="cal-list">${rows}</div><div class="cal-note">請點選課程名稱，查看介紹與影片。</div></section>${mine?'':demoCartSection()}`}

function coursesPage(){return calendarPage('courses')}
function minePage(){
 const f=state.calendar.mine,query=f.keyword.trim().toLocaleLowerCase();
 const status=c=>c.completed?'已完成':(c.watchedSeconds>0||c.bestScore>=0)?'修習中':'待修習';
 const categories=['全部',...new Set(state.my.map(c=>c.category).filter(Boolean))];
 const timestamp=c=>{const t=Date.parse(c.enrolledUtc);return Number.isFinite(t)?t:0;};
 const shown=state.my.filter(c=>(f.category==='全部'||c.category===f.category)&&(f.status==='全部'||status(c)===f.status)&&(!query||`${c.name} ${c.category||''} ${c.description||''}`.toLocaleLowerCase().includes(query))).sort((a,b)=>timestamp(b)-timestamp(a)||b.id-a.id);
 const enrolledText=c=>timestamp(c)?new Date(c.enrolledUtc).toLocaleString('zh-TW',{timeZone:'Asia/Taipei',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hour12:false}):'未提供';
 const filterKey=JSON.stringify([f.keyword,f.category,f.status]);
 if(f.listFilterKey!==filterKey){f.listPage=1;f.listFilterKey=filterKey;}
 const pageSize=10,totalPages=Math.max(1,Math.ceil(shown.length/pageSize));
 f.listPage=Math.min(totalPages,Math.max(1,Number(f.listPage)||1));
 const page=f.listPage,offset=(page-1)*pageSize;
 const pageNumbers=Array.from({length:totalPages},(_,i)=>i+1).filter(n=>n===1||n===totalPages||Math.abs(n-page)<=2);
 const pagination=`<nav class="my-course-pagination" aria-label="選課清單分頁"><span class="my-course-page-summary" role="status">共 ${shown.length} 門，顯示 ${shown.length?offset+1:0}–${Math.min(offset+pageSize,shown.length)} 門</span><div class="my-course-page-buttons"><button type="button" class="btn outline" data-my-course-page="${page-1}" ${page===1?'disabled':''}>上一頁</button>${pageNumbers.map((n,i)=>`${i&&n-pageNumbers[i-1]>1?'<span aria-hidden="true">…</span>':''}<button type="button" class="btn ${n===page?'primary':'outline'}" data-my-course-page="${n}" aria-label="第 ${n} 頁" ${n===page?'aria-current="page"':''}>${n}</button>`).join('')}<button type="button" class="btn outline" data-my-course-page="${page+1}" ${page===totalPages?'disabled':''}>下一頁</button></div></nav>`;
 const rows=shown.slice(offset,offset+pageSize).map(c=>`<article class="cal-course" aria-label="課程：${escapeHtml(c.name)}"><div class="cal-course-info"><div class="cal-course-title"><span class="pill">${escapeHtml(c.category||'未分類')}</span><h3>${escapeHtml(c.name)}</h3><span class="pill ${c.completed?'':'gold'}">${status(c)}</span></div><p>${escapeHtml(Array.from(c.description||'').slice(0,100).join(''))}${Array.from(c.description||'').length>100?' . . . .':''}</p><p class="small muted">選課時間：${enrolledText(c)}　｜　研習目標：${fmtTime(c.requiredSeconds)}</p><div class="mini-progress"><div style="width:${Math.max(0,Math.min(100,100*c.watchedSeconds/Math.max(1,c.requiredSeconds)))}%"></div></div><p class="my-course-achievements"><strong>已獲得學習時數：</strong>${Number.isFinite(Number(c.awardedHours))?Number(c.awardedHours).toLocaleString('zh-TW',{maximumFractionDigits:1})+' 小時':'尚未取得資料'}　｜　<strong>測驗成績：</strong>${c.bestScore>=0?escapeHtml(c.bestScore)+' 分':'尚未測驗'}</p><p class="small muted">有效觀看：${fmtTime(c.watchedSeconds)}／${fmtTime(c.requiredSeconds)}</p></div><div class="cal-course-actions cal-course-links"><button type="button" class="cal-link" data-demo-detail="${c.id}">課程介紹／試播</button><span class="cal-link-sep" aria-hidden="true">|</span><button type="button" class="cal-link" data-action="open-course" data-id="${c.id}">進入課程</button><span class="cal-link-sep" aria-hidden="true">|</span><button type="button" class="cal-link" data-course-reminder="${c.id}" aria-label="設定 ${escapeHtml(c.name)} 的提醒">設定</button>${!state.demoPreview&&c.canCancel===true?`<span class="cal-link-sep" aria-hidden="true">|</span><button type="button" class="cal-link" data-course-cancel="${c.id}" aria-label="取消選修 ${escapeHtml(c.name)}">取消</button>`:''}</div></article>`).join('');
 return head('我的課程','查看已選修的線上課程，選擇課程即可開始研習。')+`<div class="mine-course-shortcuts mine-course-text-links"><button type="button" class="mine-course-shortcut-link" data-home-courses="recommended-courses"><span aria-hidden="true">➡</span> 您可能有興趣的<span class="course-shortcut-highlight">推薦課程</span></button><button type="button" class="mine-course-shortcut-link" data-home-courses="latest-courses"><span aria-hidden="true">➡</span> 來去看看<span class="course-shortcut-highlight">最新課程</span></button></div><section class="panel my-course-search" aria-labelledby="myCourseSearchTitle"><h2 id="myCourseSearchTitle">搜尋課程</h2><div class="my-course-search-fields"><label class="field">課程類別<select data-cal-filter="category" data-cal-mode="mine">${categories.map(x=>`<option value="${escapeHtml(x)}" ${f.category===x?'selected':''}>${escapeHtml(x)}</option>`).join('')}</select></label><label class="field">關鍵字<input type="search" data-cal-keyword="mine" value="${escapeHtml(f.keyword)}" placeholder="輸入課程名稱或主題"></label><label class="field">修課狀態<select data-cal-filter="status" data-cal-mode="mine">${['全部','待修習','修習中','已完成'].map(x=>`<option value="${x}" ${f.status===x?'selected':''}>${x}</option>`).join('')}</select></label></div><div class="actions"><button type="button" class="btn primary" data-cal-search="mine">搜尋課程</button><button type="button" class="btn light" data-cal-reset="mine">重設</button></div></section><section class="cal-results my-course-results" aria-label="選課清單"><div class="cal-list-title"><div><span class="kicker">MY COURSES</span><h2>選課清單 <span class="cal-result-count">${shown.length} 門</span></h2><p>依選課時間由近至遠排序</p></div></div><div class="cal-list my-course-scroll" id="myCourseScroll" role="region" aria-label="本頁選課清單，可捲動" tabindex="0">${rows||`<div class="empty panel"><strong>${state.my.length?'沒有符合搜尋條件的課程':'目前尚未選修課程'}</strong><p>${state.my.length?'請調整搜尋條件或按重設。':'請至選課專區選擇想研習的課程。'}</p><div class="actions"><button type="button" class="btn outline" ${state.my.length?'data-cal-reset="mine"':'data-page="courses"'}>${state.my.length?'重設搜尋':'前往選課專區'}</button></div></div>`}</div>${pagination}</section>`;
}

function progressPage(){return head('學習數據與研習證明','每門課程獨立累計有效觀看秒數、成績及通過狀態')+`<div class="panel table-wrap"><table><thead><tr><th>課程名稱</th><th>有效觀看</th><th>測驗最高成績</th><th>完成狀態</th><th>研習證明</th></tr></thead><tbody>${state.my.map(c=>`<tr><td>${escapeHtml(c.name)}</td><td>${fmtTime(c.watchedSeconds)} / ${fmtTime(c.requiredSeconds)}</td><td>${c.bestScore<0?'未測驗':c.bestScore+' 分'}</td><td><span class="pill ${c.completed?'':'gray'}">${c.completed?'已完成':'進行中'}</span></td><td>${c.completed?`<a href="/api/courses/${c.id}/certificate" target="_blank" rel="noopener">查看／列印證明</a>`:'尚未符合條件'}</td></tr>`).join('')||'<tr><td colspan="5">目前沒有修課資料</td></tr>'}</tbody></table></div><div class="hint notice" style="margin-top:15px">研習證明須符合課程時數及測驗條件後核發。</div>`}
function loginPage(){return head('會員登入','請使用已完成電子郵件驗證的帳號登入')+`<div class="panel auth"><form id="loginForm" class="form-grid"><label class="field full">電子郵件<input name="email" type="email" autocomplete="username" required></label><div class="field full"><label for="loginPassword">密碼</label><div class="password-visibility-field"><input id="loginPassword" name="password" type="password" autocomplete="current-password" required><button type="button" class="password-eye" data-password-toggle aria-controls="loginPassword" aria-label="顯示密碼" title="顯示密碼" aria-pressed="false"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12Z"/><circle cx="12" cy="12" r="3"/><path class="password-eye-slash" d="m3 3 18 18"/></svg></button></div></div><div class="actions full"><label class="login-remember"><input type="checkbox" name="rememberMe"> 記住我</label><button class="btn primary" type="submit">登入研習平台</button><button type="button" class="btn light" data-page="forgot">忘記密碼？</button><button type="button" class="btn light" data-page="register">註冊帳號</button></div></form></div>`}
function registerPage(){return head('會員註冊','建立教師研習帳號，完成 E-mail 驗證後即可登入')+`<div class="panel auth"><form id="registerForm" class="form-grid"><label class="field">姓名<input name="name" autocomplete="name" required maxlength="80"></label><label class="field">身分證字號<input name="citizenId" required maxlength="20" autocomplete="off"></label><label class="field">所屬縣市<input name="county" required maxlength="30" placeholder="例如：臺中市"></label><label class="field">服務單位<input name="organization" required maxlength="100" placeholder="例如：○○國民小學"></label><label class="field">教師類別<select name="teacherCategory" required><option value="">請選擇</option><option>國小教師</option><option>國中教師</option><option>高中教師</option><option>其他教育人員</option></select></label><label class="field">電子郵件<input name="email" type="email" required autocomplete="email"></label><label class="field full">密碼（至少 10 個字元）<input name="password" type="password" required minlength="10" autocomplete="new-password"></label><div class="actions full"><button class="btn primary" type="submit">送出註冊與驗證</button><button class="btn light" data-page="login" type="button">已有帳號，前往登入</button></div><div class="hint full">註冊資料僅限會員作業用途，請確認資料正確。</div></form></div>`}
function forgotPage(){return head('忘記密碼','輸入註冊電子郵件，取得限時重設連結')+`<div class="panel auth"><form id="forgotForm"><label class="field">註冊電子郵件<input name="email" type="email" autocomplete="email" required></label><div class="actions"><button class="btn primary" type="submit">寄送密碼重設信</button><button type="button" class="btn light" data-page="login">返回登入</button></div></form></div>`}
function resetPage(p){return head('設定新密碼','重設連結有效時間為 30 分鐘')+`<div class="panel auth"><form id="resetForm"><input name="token" type="hidden" value="${escapeHtml(p.token||'')}"><label class="field">新密碼（至少 10 個字元）<input name="password" type="password" minlength="10" autocomplete="new-password" required></label><div class="actions"><button class="btn primary" type="submit">更新密碼</button></div></form></div>`}
function profilePage(){return head('個人資料','修改服務單位等個人資料，系統保留異動紀錄')+`<div class="panel"><div id="profileContent">讀取中...</div></div>`}
async function loadProfile(){try{let [m,a]=await Promise.all([api('/me'),api('/me/audit')]);$('#profileContent').innerHTML=`<div class="info-row"><span>會員姓名</span><strong>${escapeHtml(m.name)}</strong></div><div class="info-row"><span>電子郵件</span>${escapeHtml(m.email)}</div><div class="info-row"><span>註冊日期</span>${new Date(m.registeredUtc).toLocaleDateString('zh-TW')}</div><form id="profileForm" class="form-grid" style="margin-top:20px"><label class="field">縣市<input name="county" required value="${escapeHtml(m.county)}"></label><label class="field">服務單位<input name="organization" required value="${escapeHtml(m.organization)}"></label><label class="field">教師類別<input name="teacherCategory" required value="${escapeHtml(m.teacherCategory)}"></label><div class="actions full"><button class="btn primary" type="submit">儲存個人資料</button></div></form><h3>資料異動紀錄</h3><div class="table-wrap"><table><thead><tr><th>異動時間</th><th>欄位</th><th>異動前</th><th>異動後</th></tr></thead><tbody>${a.map(x=>`<tr><td>${new Date(x.changedUtc).toLocaleString('zh-TW')}</td><td>${escapeHtml(x.field)}</td><td>${escapeHtml(x.before)}</td><td>${escapeHtml(x.after)}</td></tr>`).join('')||'<tr><td colspan="4">目前沒有異動紀錄</td></tr>'}</tbody></table></div>`}catch(e){toast(e.message,true)}}
function faqPage(){return head('常見問答','查詢網站操作使用資訊')+`<div class="panel">${state.faqs.map(f=>`<details><summary>${escapeHtml(f.question)}</summary><p>${escapeHtml(f.answer)}</p></details>`).join('')}</div>`}
function downloadPage(){return head('下載區','搜尋與下載研習教材及平台文件')+`
<section class="panel download-library" aria-label="研習文件下載">
 <form id="downloadsSearch" class="download-search" role="search">
  <label>關鍵字搜尋<input id="downloadKeyword" type="search" placeholder="搜尋文件名稱或檔案名稱" autocomplete="off"></label>
  <label>文件分類<select id="downloadCategory"><option value="">全部類別</option></select></label>
  <div class="actions"><button class="btn primary" type="submit">搜尋文件</button><button class="btn light" type="button" id="downloadReset">清除條件</button></div>
 </form>
 <p id="downloadCount" class="muted" role="status" aria-live="polite">讀取可下載文件中…</p>
 <div id="downloadList" class="download-result" aria-live="polite"></div>
</section>`}
let publicDownloads=[];
async function loadDownloadLibrary(){
 const list=$('#downloadList');if(!list)return;
 try {
  const response=await fetch('/api/downloads',{credentials:'same-origin'});
  if(!response.ok)throw Error(`伺服器回傳 HTTP ${response.status}`);
  const data=await response.json();publicDownloads=Array.isArray(data)?data:[];
  const select=$('#downloadCategory');if(select)select.innerHTML='<option value="">全部類別</option>'+[...new Set(publicDownloads.map(d=>d.category))].sort().map(x=>`<option value="${escapeHtml(x)}">${escapeHtml(x)}</option>`).join('');
  renderPublicDownloads();
 }catch(err){list.innerHTML=`<div class="hint notice" role="alert">無法載入下載文件：${escapeHtml(err.message)}</div>`;$('#downloadCount').textContent='下載清單讀取失敗'}
}
function renderPublicDownloads(){
 const list=$('#downloadList'),count=$('#downloadCount');if(!list||!count)return;
 const keyword=($('#downloadKeyword')?.value||'').trim().toLowerCase(),category=$('#downloadCategory')?.value||'';
 const results=publicDownloads.filter(d=>(!category||d.category===category)&&(!keyword||`${d.title} ${d.fileName} ${d.category}`.toLowerCase().includes(keyword)));
 count.textContent=`符合條件的文件：${results.length} 份`;
 list.innerHTML=results.length?results.map(d=>`<article class="download-card">
  <div class="download-icon" aria-hidden="true">↓</div>
  <div class="download-info"><h2>${escapeHtml(d.title)}</h2><p>${escapeHtml(d.category)} · ${escapeHtml(d.fileName)} · ${Math.ceil(d.sizeBytes/1024)} KB</p><small>${escapeHtml(d.audienceLabel)}</small></div>
  <a class="btn primary" href="/api/downloads/${encodeURIComponent(d.id)}/file" aria-label="下載 ${escapeHtml(d.title)}">下載文件</a>
 </article>`).join(''):'<p class="hint notice">目前沒有符合條件的文件。可調整搜尋條件，或由管理員於後台發布教材。</p>';
}

function contactPage(){return head('與我們聯絡','承辦單位與聯絡資訊')+`<div class="panel"><div class="info-row"><span>承辦單位</span>國立臺中教育大學</div><div class="info-row"><span>聯絡窗口</span>待機關確認</div><div class="info-row"><span>電子郵件</span>待機關確認</div><div class="info-row"><span>聯絡電話</span>待機關確認</div><p class="hint notice">最新聯絡方式請以校方公告為準。</p></div>`}
// 課程滿意度問卷：題目由後台「共用題目＋各課專用題目」設計（GET /courses/{id}/survey-form），最後固定整體滿意度與建議。
const SURVEY_DRAFT_PREFIX='ntcu-survey-v3-draft-';
const SURVEY_SCALE_LABELS=['非常不同意','不同意','普通','同意','非常同意'];
let surveySelectedId=null;
let surveyPanelMode='form';
let surveyDetailCourseId=null;
const surveyForms={};// courseId -> {loading,data,error}
// A local receipt is only a convenience copy; it does not replace server-side official records.
function surveyReceiptKey(){
 if(state.demoPreview)return 'ntcu-preview-survey';
 const memberId=String(state.user?.id??state.user?.email??'unknown');
 return 'ntcu-survey-v2-submission-receipts-'+encodeURIComponent(memberId);
}
function surveyReceipts(){
 try{const rows=JSON.parse(localStorage.getItem(surveyReceiptKey())||'[]');return Array.isArray(rows)?rows.filter(r=>r&&r.courseId):[]}catch{return []}
}
function surveySaveReceipt(answer){
 const rows=surveyReceipts().filter(r=>String(r.courseId)!==String(answer.courseId));
 rows.push({...answer,submittedAt:new Date().toISOString()});
 localStorage.setItem(surveyReceiptKey(),JSON.stringify(rows));
}
function surveyDate(value){
 if(!value)return '未提供';const dt=new Date(value);
 return Number.isNaN(dt.getTime())?'未提供':new Intl.DateTimeFormat('zh-TW',{dateStyle:'medium',timeStyle:'short'}).format(dt);
}
function surveyHistoryTabs(){
 const count=surveyReceipts().length;
 return `<div class="survey-view-tabs" role="group" aria-label="問卷檢視方式"><button type="button" class="btn ${surveyPanelMode==='form'?'primary':'light'}" data-survey-mode="form" aria-pressed="${surveyPanelMode==='form'}">填寫問卷</button><button type="button" class="btn ${surveyPanelMode==='history'?'primary':'light'}" data-survey-mode="history" aria-pressed="${surveyPanelMode==='history'}">已填問卷（${count}）</button></div>`;
}
function surveyRecordName(row){
 const course=state.my.find(c=>String(c.id)===String(row.courseId))||state.courses.find(c=>String(c.id)===String(row.courseId));
 return course?.name||row.courseName||`課程編號 ${row.courseId}`;
}
// 舊版（固定 9 題）回執的作答內容。
function surveyLegacyDetail(detail){
 const answerText=(num)=>{const x=Number(detail['q'+num]);return x>=1&&x<=5?`${x} 分｜${SURVEY_SCALE_LABELS[x-1]}`:'未記錄'};
 const choiceText=(arr,options)=>Array.isArray(arr)&&arr.length?arr.map(x=>options[Number(x)]).filter(Boolean).join('、'):'未填寫';
 return `<dl>${[1,2,3,4,5].map(n=>`<div><dt>${n}. ${escapeHtml(surveyLikert[n-1])}</dt><dd>${escapeHtml(answerText(n))}</dd></div>`).join('')}<div><dt>6. 整體滿意度</dt><dd>${escapeHtml(String(detail.q6||detail.rating||'未記錄'))} 分</dd></div><div><dt>7. 最有收穫的部分</dt><dd>${escapeHtml(choiceText(detail.q7,surveyBenefits))}${detail.other?'；其他：'+escapeHtml(detail.other):''}</dd></div><div><dt>8. 希望開設的研習主題</dt><dd>${escapeHtml(choiceText(detail.q8,surveyFuture))}</dd></div><div><dt>9. 其他建議</dt><dd class="survey-preserve">${escapeHtml(detail.comment||'未填寫')}</dd></div></dl>`;
}
function surveyHistoryPage(){
 const rows=surveyReceipts().slice().sort((a,b)=>String(b.submittedAt||'').localeCompare(String(a.submittedAt||'')));
 const note=state.demoPreview?'此處僅顯示本瀏覽器的體驗問卷紀錄，不代表正式送出。':'此處僅顯示本裝置成功提交時留存的回執，不是伺服器端的完整歷史。跨裝置正式查詢仍須建置會員專屬查詢 API。';
 const detail=rows.find(r=>String(r.courseId)===String(surveyDetailCourseId));
 const body=detail?(Array.isArray(detail.items)?`<dl>${detail.items.map((x,i)=>`<div><dt>${i+1}. ${escapeHtml(x.title)}</dt><dd class="survey-preserve">${escapeHtml(x.text||'未填寫')}</dd></div>`).join('')}</dl>`:surveyLegacyDetail(detail)):'';
 const details=detail?`<section class="panel survey-history-detail" aria-labelledby="surveyHistoryDetailTitle"><div class="survey-history-detail-heading"><h3 id="surveyHistoryDetailTitle">${escapeHtml(surveyRecordName(detail))}｜問卷內容</h3><button class="btn light" type="button" data-survey-history-back>返回清單</button></div><p>送出時間：<time>${escapeHtml(surveyDate(detail.submittedAt))}</time></p>${body}</section>`:'';
 return head('已填問卷查詢','檢視已送出的課程問卷與作答內容')+`<section class="survey-wrap">${surveyHistoryTabs()}<div class="panel survey-history"><h2>已填問卷紀錄</h2><p class="survey-bottom-note">${escapeHtml(note)}</p>${rows.length?`<div class="survey-history-list">${rows.map(r=>`<article class="survey-history-item"><div><h3>${escapeHtml(surveyRecordName(r))}</h3><p>送出日期：<time>${escapeHtml(surveyDate(r.submittedAt))}</time>　｜　整體滿意度：${escapeHtml(String(r.rating||r.q6||'—'))} 分</p></div><button class="btn light" type="button" data-survey-detail="${escapeHtml(String(r.courseId))}" aria-label="查看 ${escapeHtml(surveyRecordName(r))} 的完整問卷">查看完整答案</button></article>`).join('')}</div>`:'<p class="hint notice">目前沒有本裝置留存的已提交問卷紀錄。請先選擇課程完成問卷。</p>'}</div>${details}</section>`;
}

// 共用題目預設（體驗模式與後台尚未設計時相同）；舊版回執也以此解讀 q1～q5。
const surveyLikert=[
 '本課程的教學目標明確，內容符合實際教學與研習需求。',
 '課程教材（簡報、講義或補充資料）編排清晰且具參考價值。',
 '課程難易度安排適中，有助於提升對原住民族教育議題的理解。',
 '講師講解條理分明、舉例貼切，能有效引導學習重點。',
 '線上影音播放流暢、畫質與音質清晰，操作介面易於使用。'
];
const surveyBenefits=['族群文化脈絡與歷史認識','課堂教學設計與教案範例','跨文化溝通與班級經營','數位媒材與教學資源運用','其他'];
const surveyFuture=['族語融入教學實務','全民原教校本課程設計','部落踏查與戶外教育','數位科技輔助文化教學'];
const SURVEY_DEMO_FORM={enabled:true,shared:{setId:0,questions:surveyLikert.map((title,i)=>({key:'q'+(i+1),type:'scale',title,options:[]}))},course:null,overall:'您對本門課程的整體滿意度為何？',comment:'其他對本課程、講師或平台功能的建議（選填，500 字內）'};
function surveyKey(courseId){return SURVEY_DRAFT_PREFIX+(state.demoPreview?'preview-':'member-')+courseId}
function surveyDraft(courseId){try{return JSON.parse(localStorage.getItem(surveyKey(courseId))||'{}')}catch{return {}}}
function surveyFormFor(courseId){
 if(state.demoPreview)return {data:SURVEY_DEMO_FORM};
 const hit=surveyForms[courseId];if(hit)return hit;
 const entry=surveyForms[courseId]={loading:true};
 api(`/courses/${Number(courseId)}/survey-form`).then(d=>{entry.data=d}).catch(e=>{entry.error=e.message||'無法載入問卷題目'}).finally(()=>{entry.loading=false;if(document.getElementById('surveyFormLoading')&&String(surveySelectedId)===String(courseId))render('survey')});
 return entry;
}
// 所有題目依序：共用題 → 本課程專用題。
function surveyQuestions(form){
 return [...(form.shared?.questions||[]).map(q=>({...q,field:'s_'+q.key,scope:'shared'})),...(form.course?.questions||[]).map(q=>({...q,field:'c_'+q.key,scope:'course'}))];
}
function surveyQuestionHtml(q,num,draft){
 const picked=String(draft[q.field]??'');
 const legend=`<legend><span class="survey-num">${num}.</span> ${escapeHtml(q.title)} <span class="survey-required" aria-label="必填">*</span></legend>`;
 if(q.type==='single')return `<fieldset class="survey-q" data-survey-question="${escapeHtml(q.field)}">${legend}<div class="survey-check-grid">${q.options.map((o,i)=>`<label class="survey-check"><input type="radio" name="${escapeHtml(q.field)}" value="${i}" ${picked===String(i)?'checked':''} required><span>${escapeHtml(o)}</span></label>`).join('')}</div></fieldset>`;
 return `<fieldset class="survey-q" data-survey-question="${escapeHtml(q.field)}">${legend}<div class="survey-radio-grid">${SURVEY_SCALE_LABELS.map((label,i)=>`<label class="survey-radio"><input type="radio" name="${escapeHtml(q.field)}" value="${i+1}" ${picked===String(i+1)?'checked':''} required><span><b>${i+1}</b><small>${label}</small></span></label>`).join('')}</div></fieldset>`;
}
function surveyCourseList(){return state.my.filter(c=>c.surveyEnabled!==false&&(Number(c.watchedSeconds)>0||Number(c.bestScore)>=0))}
function surveyPage(){return surveyPageContent(false)}
function surveyPageContent(isDemo){
 if(surveyPanelMode==='history')return surveyHistoryPage();
 const tabs=surveyHistoryTabs();
 const participated=surveyCourseList();
 if(!participated.length)return head('課程滿意度調查問卷','針對已參與的研習課程提供回饋')+`<section class="survey-wrap">${tabs}</section>`+'<section class="panel survey-wrap"><h2>目前沒有可填寫問卷的課程</h2><p>請先至「我的課程」開始研習，已有有效參與紀錄的課程才會出現在此處。</p><button type="button" class="btn primary" data-page="mine">前往我的課程</button></section>';
 if(!participated.some(c=>String(c.id)===String(surveySelectedId)))surveySelectedId=participated[0].id;
 const c=participated.find(x=>String(x.id)===String(surveySelectedId));
 const receipt=surveyReceipts().find(r=>String(r.courseId)===String(c.id));
 const draft=surveyDraft(c.id);
 const name=state.user?.name||(isDemo?demoStore('profile',{name:'教師'}).name:'會員');
 const h=Number(c.requiredSeconds)||0;
 const hours=h>=3600?(h/3600).toFixed(h%3600?1:0)+' 小時':Math.round(h/60)+' 分鐘';
 const intro=`<div class="survey-top"><button class="btn light" type="button" data-page="mine">← 返回我的課程</button><div class="survey-progress-text" role="status" aria-live="polite">填答進度：<b id="surveyProgressText">0%</b></div></div><div class="survey-progress"><div class="survey-progress-fill" id="surveyProgressFill" style="width:0%"></div></div>`;
 const courseOptions=participated.map(x=>`<option value="${x.id}" ${x.id===c.id?'selected':''}>${escapeHtml(x.name)}</option>`).join('');
 const courseHeader=`<div class="survey-course-head"><h2>課程滿意度調查問卷</h2><label class="survey-course-select" for="surveyCourseId">已參與課程<select id="surveyCourseId" name="courseId" form="courseSurveyV2">${courseOptions}</select></label><dl class="survey-course-meta"><div><dt>課程名稱</dt><dd>${escapeHtml(c.name)}</dd></div><div><dt>授課講師</dt><dd>${escapeHtml(c.instructor||c.teacherName||'依課程公告')}</dd></div><div><dt>研習時數</dt><dd>${hours}</dd></div><div><dt>學員</dt><dd>${escapeHtml(name)}</dd></div></dl><p class="survey-instruction">問卷結果將用於課程改善與統計評鑑；系統仍須記錄本課程是否已填答，以判斷後續研習證明資格。資料統計可去識別化，但並非完全匿名。</p></div>`;
 if(receipt)return head('滿意度問卷','每門課程各自填寫一次')+`<section class="survey-wrap">${tabs}${intro}${courseHeader}<div class="panel survey-done" role="status"><h3>這門課程已提交問卷</h3><p>已完成課程回饋，可返回學習成果查看研習進度。</p><button class="btn primary" data-page="progress">查看學習成果</button><button class="btn light" type="button" data-survey-detail="${escapeHtml(String(c.id))}">查看已填答案</button></div></section>`;
 const entry=surveyFormFor(c.id);
 const pageHead=head('滿意度問卷','針對已參與課程的教學內容、學習體驗與收穫提供回饋');
 if(entry.loading)return pageHead+`<section class="survey-wrap">${tabs}${intro}${courseHeader}<div class="panel" id="surveyFormLoading" role="status">問卷題目載入中…</div></section>`;
 if(entry.error||!entry.data)return pageHead+`<section class="survey-wrap">${tabs}${intro}${courseHeader}<div class="panel" role="alert"><p>無法載入問卷題目：${escapeHtml(entry.error||'未知錯誤')}</p><button type="button" class="btn primary" data-survey-reload="${c.id}">重新載入</button></div></section>`;
 const form=entry.data;
 if(form.enabled===false)return pageHead+`<section class="survey-wrap">${tabs}${intro}${courseHeader}<div class="panel" role="status"><p>此課程目前未開放填寫問卷。</p></div></section>`;
 const questions=surveyQuestions(form);
 const sharedCount=form.shared?.questions?.length||0;
 const courseQs=questions.slice(sharedCount);
 const overallNum=questions.length+1;
 const scoreOptions=[1,2,3,4,5].map(n=>`<label class="survey-star"><input type="radio" name="rating" value="${n}" ${String(draft.rating)===String(n)?'checked':''} required><span aria-hidden="true">${'★'.repeat(n)}</span><small>${n} 分</small></label>`).join('');
 const sections=[];
 if(sharedCount)sections.push({title:'課程整體評量',body:`<p class="survey-scale">量表題：1 = 非常不同意；5 = 非常同意。<span class="survey-required">* 為必填</span></p>`+questions.slice(0,sharedCount).map((q,i)=>surveyQuestionHtml(q,i+1,draft)).join('')});
 if(courseQs.length)sections.push({title:'本課程專屬題目',body:courseQs.map((q,i)=>surveyQuestionHtml(q,sharedCount+i+1,draft)).join('')});
 sections.push({title:'整體滿意度與建議',body:`<fieldset class="survey-q" data-survey-question="rating"><legend><span class="survey-num">${overallNum}.</span> ${escapeHtml(form.overall)} <span class="survey-required" aria-label="必填">*</span></legend><div class="survey-star-grid">${scoreOptions}</div></fieldset><div class="survey-q"><label class="survey-textarea-label" for="surveyComment"><span class="survey-num">${overallNum+1}.</span> ${escapeHtml(form.comment)}</label><textarea id="surveyComment" name="comment" rows="5" maxlength="500" placeholder="請輸入您的寶貴意見...">${escapeHtml(draft.comment||'')}</textarea><p class="survey-count"><span id="surveyCommentCount">${(draft.comment||'').length}</span> / 500 字</p></div>`});
 const nums=['一','二','三'];
 const html=`<form id="courseSurveyV2" class="survey-form panel" novalidate data-shared-set="${Number(form.shared?.setId)||0}" data-course-set="${form.course?Number(form.course.setId):''}">
 ${sections.map((s,i)=>`<section class="survey-section" aria-labelledby="surveySection${i+1}"><h3 id="surveySection${i+1}">${nums[i]}、${s.title}</h3>${s.body}</section>`).join('')}
 <div class="survey-actions"><button type="button" class="btn light" id="surveySaveDraft">暫存草稿</button><button type="submit" class="btn primary">確認送出問卷</button></div><p id="surveyFormStatus" role="status" aria-live="polite" class="survey-feedback"></p>
 </form>`;
 return pageHead+`<section class="survey-wrap">${tabs}${intro}${courseHeader}${html}<p class="survey-bottom-note">${isDemo?'目前顯示評選體驗資料，答案只保存在此瀏覽器，不會產生正式研習紀錄。':'已登入會員：填答將送至問卷 API；正式證明解鎖仍需後端確認觀看時數、測驗與問卷條件。'}</p></section>`;
}
function surveyCurrentForm(){return surveyFormFor(surveySelectedId).data||SURVEY_DEMO_FORM}
function surveyAnswers(form){
 const fd=new FormData(form);const d={courseId:String(fd.get('courseId')||surveySelectedId),rating:String(fd.get('rating')||''),comment:String(fd.get('comment')||'').slice(0,500)};
 for(const q of surveyQuestions(surveyCurrentForm()))d[q.field]=String(fd.get(q.field)??'');
 return d;
}
function surveyDraftSave(form,quiet=false){const data=surveyAnswers(form);localStorage.setItem(surveyKey(data.courseId),JSON.stringify(data));if(!quiet){const msg=document.getElementById('surveyFormStatus');if(msg)msg.textContent='草稿已儲存在此瀏覽器，尚未正式送出。';toast('問卷草稿已暫存')}return data}
function surveyUpdateProgress(){
 const form=document.getElementById('courseSurveyV2');if(!form)return;const d=surveyAnswers(form);
 const fields=[...surveyQuestions(surveyCurrentForm()).map(q=>q.field),'rating'];
 const percent=Math.round(fields.filter(f=>d[f]!=='').length/fields.length*100);
 document.getElementById('surveyProgressText').textContent=percent+'%';document.getElementById('surveyProgressFill').style.width=percent+'%';
 const count=document.getElementById('surveyCommentCount');if(count)count.textContent=d.comment.length;
}
async function submitSurveyV2(form){
 const d=surveyAnswers(form);const def=surveyCurrentForm();const questions=surveyQuestions(def);
 const missing=[...questions.map(q=>q.field),'rating'].find(f=>d[f]==='');
 if(missing){document.getElementById('surveyFormStatus').textContent='請完成所有標示 * 的必填題目。';form.querySelector(`fieldset[data-survey-question="${CSS.escape(missing)}"] input`)?.focus();return}
 const pick=(scope)=>Object.fromEntries(questions.filter(q=>q.scope===scope).map(q=>[q.key,Number(d[q.field])]));
 const items=[...questions.map(q=>({title:q.title,text:q.type==='single'?(q.options[Number(d[q.field])]||''):`${d[q.field]} 分｜${SURVEY_SCALE_LABELS[Number(d[q.field])-1]}`})),{title:def.overall,text:`${d.rating} 分`},{title:def.comment,text:d.comment}];
 const receipt={courseId:d.courseId,rating:Number(d.rating),comment:d.comment,items};
 const submit=form.querySelector('[type="submit"]');submit.disabled=true;submit.textContent='送出中…';
 try{
  if(!state.demoPreview){
   await api(`/courses/${Number(d.courseId)}/survey`,{method:'POST',body:{rating:Number(d.rating),comment:d.comment,form:{sharedSetId:Number(form.dataset.sharedSet),sharedAnswers:pick('shared'),courseSetId:form.dataset.courseSet?Number(form.dataset.courseSet):null,courseAnswers:def.course?pick('course'):null}}});
  }
  surveySaveReceipt(receipt); // 正式模式僅在 API 確認成功後留存回執。
  localStorage.removeItem(surveyKey(d.courseId));toast('問卷已送出');render('survey');
 }catch(e){
  // 草稿保留；若題目已由後台改版，重新整理頁面即可取得最新題目。
  surveyDraftSave(form,true);toast(e.message,true);
  // 題目已由後台改版：重新載入最新題目，已作答且仍存在的題目由草稿帶回。
  if(/題目版本/.test(e.message||'')){delete surveyForms[d.courseId];render('survey');return}
  document.getElementById('surveyFormStatus').textContent='無法送出：'+e.message;
 }
 finally{if(submit.isConnected){submit.disabled=false;submit.textContent='確認送出問卷'}}
}
document.addEventListener('click',ev=>{const b=ev.target.closest('[data-survey-reload]');if(!b)return;delete surveyForms[b.dataset.surveyReload];render('survey')});
// Delegated events: app.innerHTML re-renders on SPA navigation.
document.addEventListener('change',ev=>{if(ev.target.id==='surveyCourseId'){surveySelectedId=ev.target.value;render('survey');return}if(ev.target.closest('#courseSurveyV2'))surveyUpdateProgress()});
document.addEventListener('input',ev=>{if(ev.target.closest('#courseSurveyV2'))surveyUpdateProgress()});
document.addEventListener('click',ev=>{
 const mode=ev.target.closest('[data-survey-mode]');
 if(mode){surveyPanelMode=mode.dataset.surveyMode;surveyDetailCourseId=null;render('survey');return}
 const detail=ev.target.closest('[data-survey-detail]');
 if(detail){surveyPanelMode='history';surveyDetailCourseId=detail.dataset.surveyDetail;render('survey');document.getElementById('surveyHistoryDetailTitle')?.scrollIntoView({block:'start'});return}
 if(ev.target.closest('[data-survey-history-back]')){surveyDetailCourseId=null;render('survey');return}
});
document.addEventListener('click',ev=>{if(ev.target.id==='surveySaveDraft'){ev.preventDefault();surveyDraftSave(document.getElementById('courseSurveyV2'))}});
document.addEventListener('submit',ev=>{if(ev.target.id==='courseSurveyV2'){ev.preventDefault();ev.stopImmediatePropagation();submitSurveyV2(ev.target)}},true);
// 問卷入口僅在「正式研習影片」播放完成後出現；課程介紹試播不觸發。
function videoSurveyPanel(id){
 return `<section id="videoSurveyAfterEnd" class="panel video-survey-followup" hidden aria-labelledby="videoSurveyAfterEndTitle" role="region" tabindex="-1"><span class="kicker">COURSE FEEDBACK</span><h2 id="videoSurveyAfterEndTitle">課程影片已播放結束</h2><p id="videoSurveyAfterEndDescription">感謝完成本次影片播放。可前往本課程滿意度調查問卷；正式研習時數與完訓資格仍依系統核驗。</p><div class="actions"><button type="button" class="btn primary" data-video-survey="${Number(id)}">填寫本課程滿意度問卷</button><button type="button" class="btn light" data-page="mine">返回我的課程</button></div></section>`;
}
function showVideoSurveyAfterEnd(id){
 if(!playerContextActive(id)||document.querySelector('#coursePlayerDialog [data-watch-gated]:disabled'))return;
 const box=document.getElementById('videoSurveyAfterEnd');if(!box)return;
 const done=surveyReceipts().some(r=>String(r.courseId)===String(id));
 const title=box.querySelector('#videoSurveyAfterEndTitle');
 const desc=box.querySelector('#videoSurveyAfterEndDescription');
 const btn=box.querySelector('[data-video-survey]');
 if(done){title.textContent='本課程問卷已填寫';desc.textContent='影片已播放結束，可以查看本課程之前送出的問卷內容。';btn.textContent='查看本課程已填問卷';}
 else{title.textContent='課程影片已播放結束';desc.textContent='請填寫本課程滿意度調查問卷。正式有效觀看時數、測驗及證明資格仍由伺服器判定。';btn.textContent='填寫本課程滿意度問卷';}
 box.hidden=false;box.focus({preventScroll:true});box.scrollIntoView({block:'nearest',behavior:'smooth'});
}
document.addEventListener('click',ev=>{
 const btn=ev.target.closest('[data-video-survey]');if(!btn)return;ev.preventDefault();
 const id=Number(btn.dataset.videoSurvey);if(!Number.isInteger(id)||!state.my.some(c=>Number(c.id)===id))return;
 const done=surveyReceipts().some(r=>String(r.courseId)===String(id));
 surveySelectedId=id;surveyDetailCourseId=done?String(id):null;surveyPanelMode=done?'history':'form';nav('survey');
});
function watchPage(p){let c=state.my.find(x=>x.id===Number(p.id));if(!c)return needLogin();return head('影片學習｜'+c.name,'觀看進度由伺服器核驗；快轉、重複區間不累加有效時數')+`<div class="video-layout"><div class="video-area"><video id="learningVideo" controls playsinline preload="metadata" aria-label="研習教材播放器"></video><div class="caption">教材播放中會定期回傳進度。暫停、快轉與切換頁面可能影響有效觀看秒數的累計。</div></div><aside class="panel"><span class="kicker">本課程學習進度</span><h2>${escapeHtml(c.name)}</h2><div class="stat"><span>已累計有效觀看</span><strong id="watchedCounter">${fmtTime(c.watchedSeconds)}</strong><div class="mini-progress"><div id="watchedBar" style="width:${Math.min(100,c.watchedSeconds/c.requiredSeconds*100)}%"></div></div><small>完成門檻 ${fmtTime(c.requiredSeconds)}</small></div><p class="hint notice" id="watchMsg">正在連線影片服務...</p><div class="actions"><button class="btn primary" data-action="go-exam" data-id="${c.id}">參與線上測驗</button><button class="btn light" data-page="progress">查看學習成果</button></div></aside></div>${videoSurveyPanel(c.id)}`}
async function initWatch(id){const resume=state.playerResume?.id===Number(id)?state.playerResume:null;state.playerResume=null;try{const managed=await api(`/learning/${id}/videos`);if(managed.length){await window.NtcuManagedPlayer({id,items:managed,api,fmtTime,resume,onEnd:()=>showVideoSurveyAfterEnd(id),active:()=>playerContextActive(id),onTimer:t=>{state.watchTimer=t;}});return;}let v=$('#learningVideo');let detail=await api(`/courses/${id}/video`),session=await api(`/courses/${id}/watch/start`,{method:'POST',body:{}});if(!playerContextActive(id))return;v.src=detail.videoUrl;state.watchSession=session.session;state.activeCourse=Number(id);$('#watchMsg').textContent='已連接學習時數紀錄服務。按播放開始學習。';
 const ping=async()=>{if(!state.watchSession||!playerContextActive(id)||!v.isConnected)return;try{let d=await api(`/courses/${id}/watch/ping`,{method:'POST',body:{session:state.watchSession,position:v.currentTime,playing:!v.paused&&!v.seeking&&!v.ended}});$('#watchedCounter').textContent=fmtTime(d.watchedSeconds);$('#watchedBar').style.width=Math.min(100,100*d.watchedSeconds/d.requiredSeconds)+'%';$('#watchedBar')?.parentElement?.setAttribute('aria-valuenow',String(Math.min(100,Math.round(100*d.watchedSeconds/d.requiredSeconds))));let row=state.my.find(x=>x.id===Number(id));if(row)row.watchedSeconds=d.watchedSeconds}catch(e){$('#watchMsg').textContent=e.message}};
 v.addEventListener('play',ping);v.addEventListener('pause',ping);v.addEventListener('ended',async()=>{await ping();showVideoSurveyAfterEnd(id)});state.watchTimer=setInterval(ping,1100);
 }catch(e){$('#watchMsg').textContent=e.message}}
function examPage(p){let c=state.my.find(x=>x.id===Number(p.id));return c?head('線上測驗｜'+c.name,'送出後立即評分，可依課程規則重新測驗')+'<div class="panel"><div id="examContent">題目讀取中...</div></div>':needLogin()}
async function initExam(id){try{const paper=await api(`/learning/${id}/exam/start`,{method:"POST",body:{}});const q=paper.questions;let holder=$('#examContent');if(state.page!=='exam')return;holder.innerHTML=q.length?`<p>交卷截止：${escapeHtml(new Date(paper.expiresUtc).toLocaleString())}</p><form id="examForm" data-id="${id}" data-paper="${paper.paperId}">${q.map((item,idx)=>`<fieldset class="question"><legend>第 ${idx+1} 題｜${escapeHtml(item.prompt)}</legend>${item.options.map((option,i)=>`<label><input type="radio" name="q_${item.id}" value="${i}" required> ${escapeHtml(option)}</label>`).join('')}</fieldset>`).join('')}<div class="actions"><button class="btn primary" type="submit">交卷並立即評分</button></div></form><div id="examResult"></div>`:`<div class="hint notice">目前沒有題庫，請由後台新增。</div>`}catch(e){$('#examContent').textContent=e.message}}
async function enroll(id){if(!state.user){if(state.demoPreview){if(!demoCart.includes(id)){demoCart.push(id);saveDemoCart()}toast('已加入選課清單');nav('courses');return}nav('login');return}try{const d=await api(`/courses/${id}/enroll`,{method:'POST',body:{}});await reloadMy();toast(d.message);nav('mine')}catch(e){toast(e.message,true)}}
async function openCourse(id){openCoursePlayer(id)}
function values(form){return Object.fromEntries(new FormData(form).entries())}
async function submitForm(form){try{let k=form.id,v=values(form),res;if(state.demoPreview&&demoFormSubmit(k,v,form))return;
 if(k==='loginForm'){v.rememberMe=form.elements.rememberMe.checked;res=await api('/login',{method:'POST',body:v});state.user=res;state.csrf=(await api('/session')).csrf;await reloadMy();updateHeader();toast('登入成功，歡迎 '+res.name);nav('mine')}
 else if(k==='registerForm'){res=await api('/register',{method:'POST',body:v});toast(res.message);$('#app').innerHTML=head('註冊完成')+`<div class="panel"><h2>${escapeHtml(res.message)}</h2><p>若啟動正式 SMTP，請至收件匣查收。開發模式可使用下方測試驗證連結。</p>${res.devLink?`<a href="${escapeHtml(res.devLink)}" class="btn primary">開發模式：完成電子郵件驗證</a>`:''}</div>`}
 else if(k==='forgotForm'){res=await api('/password/forgot',{method:'POST',body:v});toast(res.message);$('#app').insertAdjacentHTML('beforeend',res.devLink?`<p class="hint"><a href="${escapeHtml(res.devLink)}">開發模式重設連結</a></p>`:'')}
 else if(k==='resetForm'){res=await api('/password/reset',{method:'POST',body:v});toast(res.message);nav('login')}
 else if(k==='profileForm'){res=await api('/me',{method:'POST',body:v});toast(res.message);loadProfile()}
 else if(k==='examForm'){let answers={};new FormData(form).forEach((answer,key)=>{if(key.startsWith('q_'))answers[Number(key.slice(2))]=Number(answer)});res=await api(`/learning/${Number(form.dataset.id)}/exam/submit`,{method:'POST',body:{answers,paperId:form.dataset.paper}});await reloadMy();$('#examResult').innerHTML=`<div class="stat" style="margin-top:20px"><strong>${res.score} 分</strong><p>本次測驗${res.passed?'通過':'尚未通過'}，最高分 ${res.bestScore} 分。${res.completed?'已達成課程完成條件。':'若觀看時數尚未達標，請繼續研習。'}</p><button class="btn outline" data-action="go-exam" data-id="${form.dataset.id}">再測一次</button> <button class="btn primary" data-page="progress">查看學習成果</button></div>`;form.classList.add('hidden')}
 }catch(e){toast(e.message,true)}}

// Education Center 風格橫幅：僅控制顯示；保留既有前台 API 與選課邏輯。
let ecSlideIndex=0;
function ecSetSlide(i){
 const slides=$$('[data-ec-slide]');if(!slides.length)return;
 ecSlideIndex=(i+slides.length)%slides.length;
 slides.forEach((slide,idx)=>{slide.hidden=idx!==ecSlideIndex;slide.setAttribute('aria-hidden',idx===ecSlideIndex?'false':'true');if(slide.hidden)slide.querySelector('video.home-hero-video')?.pause()});
 $$('[data-ec-go]').forEach((btn,idx)=>{btn.classList.toggle('active',idx===ecSlideIndex);btn.setAttribute('aria-pressed',idx===ecSlideIndex?'true':'false')});
}
document.addEventListener('click',ev=>{
 const target=ev.target.closest('[data-ec-go],[data-ec-direction]');if(!target)return;
 ev.preventDefault();
 if(target.hasAttribute('data-ec-go'))ecSetSlide(Number(target.dataset.ecGo));
 else ecSetSlide(ecSlideIndex+Number(target.dataset.ecDirection));
 const live=document.getElementById('ecSlideStatus');if(live)live.textContent=`第 ${ecSlideIndex+1} 張橫幅，共 3 張`;
});

document.addEventListener('click',ev=>{const t=ev.target.closest('[data-demo-detail],[data-demo-add],[data-demo-remove],[data-demo-close]');if(!t)return;ev.preventDefault();if(t.hasAttribute('data-demo-detail')){openDemoDetail(t.dataset.demoDetail)}else if(t.hasAttribute('data-demo-close')){closeDemoDetail()}else if(t.hasAttribute('data-demo-add')){const id=Number(t.dataset.demoAdd);if(!demoPreviewCourse(id))return;if(!demoCart.includes(id)){demoCart.push(id);saveDemoCart()}closeDemoDetail();refreshDemoCart();toast('已加入選課清單')}else if(t.hasAttribute('data-demo-remove')){const id=Number(t.dataset.demoRemove);demoCart=demoCart.filter(x=>x!==id);saveDemoCart();refreshDemoCart();toast('已從選課清單移除')}});
document.addEventListener('click',ev=>{if(ev.target.id==='demoCourseDialog')closeDemoDetail()});
document.addEventListener('keydown',ev=>{if(ev.key==='Escape')closeDemoDetail();const modal=document.getElementById('demoCourseDialog');if(!modal||ev.key!=='Tab')return;const buttons=[...modal.querySelectorAll('button,video[controls]')].filter(el=>!el.disabled);if(!buttons.length)return;const first=buttons[0],last=buttons[buttons.length-1];if(ev.shiftKey&&document.activeElement===first){ev.preventDefault();last.focus()}else if(!ev.shiftKey&&document.activeElement===last){ev.preventDefault();first.focus()}});
document.addEventListener('click',async ev=>{let b=ev.target.closest('[data-page],[data-action]');if(!b)return;if(b.closest('a'))return;if(b.dataset.page){ev.preventDefault();nav(b.dataset.page)}else{ev.preventDefault();let id=Number(b.dataset.id);switch(b.dataset.action){case'enroll':await enroll(id);break;case'open-course':openCourse(id);break;case'go-exam':nav('exam',{id});break}}});
document.addEventListener('click',ev=>{const t=ev.target.closest('[data-cal-day],[data-cal-shift],[data-cal-clear],[data-cal-reset],[data-cal-search]');if(!t)return;ev.preventDefault();const mode=t.dataset.calMode||t.dataset.calClear||t.dataset.calReset||t.dataset.calSearch||'courses';const f=state.calendar[mode];if(mode==='mine')f.listPage=1;if(t.dataset.calDay){f.day=f.day===t.dataset.calDay?'':t.dataset.calDay}else if(t.dataset.calShift){f.month=moveMonth(f.month,Number(t.dataset.calShift));f.day=''}else if(t.hasAttribute('data-cal-clear')){f.day=''}else if(t.hasAttribute('data-cal-reset')){Object.assign(f,{day:'',keyword:'',category:'全部',status:'全部'})}else if(t.hasAttribute('data-cal-search')){f.keyword=$(`[data-cal-keyword="${mode}"]`)?.value||''}render(mode)});
document.addEventListener('change',ev=>{const t=ev.target.closest('[data-cal-filter]');if(!t)return;state.calendar[t.dataset.calMode][t.dataset.calFilter]=t.value;state.calendar[t.dataset.calMode].keyword=$(`[data-cal-keyword="${t.dataset.calMode}"]`)?.value||'';render(t.dataset.calMode)});
document.addEventListener('keydown',ev=>{const t=ev.target.closest('[data-cal-keyword]');if(t&&ev.key==='Enter'){ev.preventDefault();const mode=t.dataset.calKeyword;state.calendar[mode].keyword=t.value;render(mode)}});
document.addEventListener('submit',ev=>{ev.preventDefault();submitForm(ev.target)});
$('#logoutNav').addEventListener('click',async()=>{try{if(state.user)await api('/logout',{method:'POST',body:{}});sessionStorage.setItem('ntcu-guest-mode','1');state.user=null;state.demoPreview=false;state.my=[];state.csrf=(await api('/session')).csrf;updateHeader();pageBackStack.length=0;currentRoute=null;toast('已登出');nav('login')}catch(e){toast(e.message,true)}});
// ============================================================================
// 評選展示模式：未登入時顯示示範會員資料，絕不偽造伺服器認證身分。
// 禁止將示範成績、問卷、影片計時寫入正式 API。
// ============================================================================
const demoViews={profile:demoProfilePage,survey:demoSurveyPage,watch:demoWatchPage,exam:demoExamPage,progress:demoProgressPage};
function demoFlag(){return ''}
function demoStore(key,def){try{return JSON.parse(localStorage.getItem('ntcu-preview-'+key))||def}catch{return def}}
function demoMemberOverview(){const d=state.my;const complete=d.filter(c=>c.completed).length;return `<section class="demo-member-overview panel" aria-label="我的研習總覽"><div><span class="kicker">MY LEARNING DASHBOARD</span><h2>歡迎回來，教師</h2><p>查看已選課程、學習進度與研習成果。</p></div><div class="demo-member-kpis"><div><strong>${d.length}</strong><span>已選修課程</span></div><div><strong>${d.filter(c=>c.watchedSeconds>0&&!c.completed).length}</strong><span>修習中</span></div><div><strong>${complete}</strong><span>已完成</span></div></div><div class="demo-member-actions"><button class="btn primary" data-page="progress">查看研習成果</button><button class="btn outline" data-page="courses">探索其他課程</button></div></section>`}
function demoProgressPage(){return head('學習數據與研習證明','已修課程、觀看進度、測驗結果及研習證明')+`<div class="panel">${demoFlag()}<div class="table-wrap"><table><thead><tr><th>課程名稱</th><th scope="col">有效觀看</th><th>最高分</th><th>完成狀態</th><th>操作</th></tr></thead><tbody>${state.my.map(c=>`<tr><td>${escapeHtml(c.name)}</td><td>${fmtTime(c.watchedSeconds)} / ${fmtTime(c.requiredSeconds)}</td><td>${c.bestScore<0?'尚未測驗':c.bestScore+' 分'}</td><td>${c.completed?'已完成':'修習中／待修習'}</td><td>${c.completed?`<button type="button" class="btn light" ${demoStore('survey',[]).some(r=>String(r.courseId)===String(c.id))?`data-demo-cert="${c.id}"`:'data-page="survey"'}>${demoStore('survey',[]).some(r=>String(r.courseId)===String(c.id))?'預覽研習證明':'填寫問卷後預覽證明'}</button>`:`<button type="button" class="btn light" data-action="open-course" data-id="${c.id}">繼續學習</button>`}</td></tr>`).join('')}</tbody></table></div></div>`}
function demoProfilePage(){const m=demoStore('profile',{name:'教師',county:'臺中市',organization:'國民小學',teacherCategory:'國小教師'});if(m.name==='示範教師')m.name='教師';return head('個人資料','會員資料設定')+`<div class="panel auth">${demoFlag()}<form id="demoProfileForm" class="form-grid"><label class="field full">姓名<input name="name" value="${escapeHtml(m.name)}" required></label><label class="field">縣市<input name="county" value="${escapeHtml(m.county)}" required></label><label class="field">服務單位<input name="organization" value="${escapeHtml(m.organization)}" required></label><label class="field">教師類別<input name="teacherCategory" value="${escapeHtml(m.teacherCategory)}" required></label><div class="actions full"><button class="btn primary" type="submit">儲存資料</button></div></form><p class="hint">儲存後即可查看更新的個人資料。</p></div>`}
function demoSurveyPage(){return surveyPageContent(true)}
function demoWatchPage(p){const c=state.my.find(x=>x.id===Number(p.id));if(!c)return head('影片學習')+'<div class="panel">找不到研習課程。<button class="btn outline" data-page="mine">回我的課程</button></div>';return head('影片學習｜'+c.name,'依課程進度觀看影片與完成研習')+`<div class="video-layout"><div class="video-area"><video id="demoLearningVideo" controls playsinline preload="metadata" src="/videos/demo.mp4" aria-label="研習影片"></video><div class="caption">請依課程安排觀看影片，完成後可參加線上測驗。</div></div><aside class="panel">${demoFlag()}<h2>${escapeHtml(c.name)}</h2><p>${escapeHtml(c.description)}</p><div class="stat"><span>累積觀看時間</span><strong>${fmtTime(c.watchedSeconds)}</strong><div class="mini-progress"><div style="width:${Math.min(100,c.watchedSeconds/Math.max(1,c.requiredSeconds)*100)}%"></div></div><small>研習門檻 ${fmtTime(c.requiredSeconds)}</small></div><p class="hint notice">有效觀看時數須依課程規定由系統驗證。</p><div class="actions"><button class="btn primary" data-action="go-exam" data-id="${c.id}">進入線上測驗</button><button class="btn light" data-page="mine">返回我的課程</button></div></aside></div>${videoSurveyPanel(c.id)}`}
function initDemoWatch(id){state.activeCourse=Number(id);const v=document.getElementById('demoLearningVideo');if(v)v.addEventListener('ended',()=>showVideoSurveyAfterEnd(id),{once:true})}
function demoExamPage(p){const c=state.my.find(x=>x.id===Number(p.id));if(!c)return head('線上測驗')+needLogin();return head('線上測驗｜'+c.name,'作答後即時查看測驗結果')+`<div class="panel">${demoFlag()}<p class="muted">請依題意作答，完成後可立即查看成績。</p><form id="demoExamForm" data-id="${c.id}"><div class="demo-exam-q"><strong>1. 課程研習的重要目的是什麼？</strong><label><input type="radio" name="q1" value="a" required> 理解不同文化並尊重差異</label><label><input type="radio" name="q1" value="b"> 只記住考試答案</label></div><div class="demo-exam-q"><strong>2. 觀看教學影片時，適當的學習方式是？</strong><label><input type="radio" name="q2" value="a" required> 隨意跳過全部內容</label><label><input type="radio" name="q2" value="b"> 按課程安排循序學習</label></div><div class="demo-exam-q"><strong>3. 教師如何應用多元文化教育？</strong><label><input type="radio" name="q3" value="a" required> 尊重學生背景並融入教學</label><label><input type="radio" name="q3" value="b"> 忽略個別文化差異</label></div><div class="actions"><button type="submit" class="btn primary">交卷並顯示成績</button><button type="button" class="btn light" data-page="mine">返回我的課程</button></div></form><div id="demoExamResult" role="status" aria-live="polite"></div></div>`}
function demoFormSubmit(k,v,form){if(k==='demoProfileForm'){localStorage.setItem('ntcu-preview-profile',JSON.stringify(v));updateHeader();toast('資料已儲存');return true}if(k==='demoExamForm'){let score=0;for(const [k0,a] of [['q1','a'],['q2','b'],['q3','a']])if(v[k0]===a)score++;const n=Math.round(score/3*100);document.querySelector('#demoExamResult').innerHTML=`<div class="stat"><strong>本次答題成績：${n} 分</strong><p>${n>=60?'已達及格門檻':'可重新作答'}。</p><button type="button" class="btn outline" data-page="mine">回我的課程</button></div>`;return true}return false}
document.addEventListener('click',ev=>{const b=ev.target.closest('[data-demo-cert]');if(!b)return;ev.preventDefault();const c=state.my.find(x=>x.id===Number(b.dataset.demoCert));if(!c)return;if(!demoStore('survey',[]).some(r=>String(r.courseId)===String(c.id))){surveySelectedId=c.id;nav('survey');toast('請先完成本課程滿意度問卷');return}const content=`<div class="demo-modal-backdrop" id="demoCourseDialog"><section class="demo-modal" role="dialog" aria-modal="true" aria-labelledby="demoCourseHeading" tabindex="-1"><button type="button" class="demo-modal-close" data-demo-close aria-label="關閉證明預覽">×</button><h2 id="demoCourseHeading">研習證明預覽</h2>${demoFlag()}<p>教師已完成「${escapeHtml(c.name)}」研習課程。</p><p>研習時數：${fmtTime(c.requiredSeconds)}　　測驗成績：${c.bestScore} 分</p><p class="hint notice">研習證明以完成核發程序的正式文件為準。</p><button class="btn light" data-demo-close>關閉</button></section></div>`;document.body.insertAdjacentHTML('beforeend',content);document.querySelector('.demo-modal')?.focus()});

(async function init(){try{await loadAll();let qs=new URLSearchParams(location.search);if(qs.get('verify')){try{let d=await api('/verify',{method:'POST',body:{token:qs.get('verify')}});history.replaceState(null,'','/');toast(d.message);nav('login')}catch(e){toast(e.message,true);nav('login')}}else if(qs.get('reset')){nav('reset',{token:qs.get('reset')})}else if(qs.get('help')&&['home','courses','mine','progress','faq','news','downloads','profile','survey','login','register','forgot','contact','assistant'].includes(qs.get('help'))){nav(qs.get('help'))}else nav('home')}catch(e){$('#app').innerHTML=`<div class="panel"><h1>網站暫時無法連線</h1><p>${escapeHtml(e.message)}</p><button class="btn primary" onclick="location.reload()">重新整理</button></div>`}})();

// 行動裝置導覽列：ARIA 狀態與 Esc 收合，不改變現有選單路由。
const mobileMenuBtn=document.getElementById('mobileMenuToggle');
function setMobileNav(open){if(!mobileMenuBtn)return;const nav=document.getElementById('nav');mobileMenuBtn.setAttribute('aria-expanded',open?'true':'false');mobileMenuBtn.textContent=open?'關閉選單':'開啟選單';nav?.classList.toggle('mobile-open',open)}
mobileMenuBtn?.addEventListener('click',()=>setMobileNav(mobileMenuBtn.getAttribute('aria-expanded')!=='true'));
document.getElementById('nav')?.addEventListener('click',e=>{if(e.target.closest('[data-page]'))setMobileNav(false)});
document.addEventListener('keydown',e=>{if(e.key==='Escape')setMobileNav(false)});
window.addEventListener('resize',()=>{if(window.innerWidth>760)setMobileNav(false)});

// 文件清單搜尋，不需整頁重新整理；後端仍獨立驗證下載資格。
document.addEventListener('submit',e=>{if(e.target.id==='downloadsSearch'){e.preventDefault();renderPublicDownloads()}});
document.addEventListener('input',e=>{if(e.target.id==='downloadKeyword')renderPublicDownloads()});
document.addEventListener('change',e=>{if(e.target.id==='downloadCategory')renderPublicDownloads()});
document.addEventListener('click',e=>{if(e.target.id==='downloadReset'){$('#downloadKeyword').value='';$('#downloadCategory').value='';renderPublicDownloads()}});


document.addEventListener("click",event=>{const button=event.target.closest("[data-password-toggle]");if(!button)return;const input=document.getElementById(button.getAttribute("aria-controls"));if(!input)return;const reveal=input.type==="password";input.type=reveal?"text":"password";button.setAttribute("aria-pressed",String(reveal));const label=reveal?"隱藏密碼":"顯示密碼";button.setAttribute("aria-label",label);button.title=label;});

document.addEventListener("click",event=>{const b=event.target.closest("[data-home-courses]");if(!b)return;nav("home");requestAnimationFrame(()=>document.getElementById(b.dataset.homeCourses)?.scrollIntoView({behavior:"smooth",block:"start"}));});

document.addEventListener("click",async event=>{const b=event.target.closest("[data-course-cancel]");if(!b)return;event.preventDefault();const id=Number(b.dataset.courseCancel);const course=state.my.find(x=>x.id===id);if(!course)return;const dialog=document.createElement("dialog");dialog.className="course-reminder-dialog course-cancel-dialog";dialog.setAttribute("aria-labelledby","courseCancelTitle");dialog.innerHTML=`<header><h2 id="courseCancelTitle">取消選修</h2><button type="button" data-cancel-close aria-label="關閉">×</button></header><div class="reminder-dialog-body"><p class="reminder-course-names">${escapeHtml(course.name)}</p><p>確定要取消選修這門課程嗎？取消後將從「我的課程」移除，並一併移除此課程的提醒設定；之後仍可於選課專區重新選修。</p><div class="actions"><button type="button" class="btn outline" data-cancel-close>保留課程</button><button type="button" class="btn primary" data-cancel-confirm>確認取消</button></div></div>`;document.body.append(dialog);const close=()=>{dialog.close();dialog.remove();b.isConnected&&b.focus()};dialog.addEventListener("cancel",e=>{e.preventDefault();close()});dialog.addEventListener("click",async e=>{if(e.target.closest("[data-cancel-close]")){close();return}const ok=e.target.closest("[data-cancel-confirm]");if(!ok||ok.disabled)return;ok.disabled=true;try{const res=await api(`/courses/${id}/cancel`,{method:"POST"});dialog.close();dialog.remove();await reloadMy();render("mine");toast(res.message||"已取消選修。")}catch(error){ok.disabled=false;toast(error.message,true)}});dialog.showModal();dialog.querySelector("[data-cancel-close]").focus()});

// Pagination changes only the enrolled-course list page.
document.addEventListener('click',event=>{const button=event.target.closest('[data-my-course-page]');if(!button||button.disabled)return;event.preventDefault();const page=Number(button.dataset.myCoursePage);if(!Number.isInteger(page)||page<1)return;const scrollY=window.scrollY;state.calendar.mine.listPage=page;render('mine');window.scrollTo(0,scrollY);const list=document.getElementById('myCourseScroll');if(list){list.scrollTop=0;list.focus({preventScroll:true});}});
