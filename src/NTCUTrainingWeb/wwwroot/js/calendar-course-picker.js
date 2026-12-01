(() => {
 let panel=null,anchor=null,suppressFocus=false;
 const selector='[data-cal-day][data-cal-mode="mine"]';
 function close(restore=false){if(!panel)return;panel.remove();panel=null;const previous=anchor;anchor=null;if(previous){previous.setAttribute('aria-expanded','false');if(restore&&previous.isConnected){suppressFocus=true;previous.focus();suppressFocus=false;}}}
 function open(button,keyboard=false){
  if(state.page!=='mine')return;
  const day=button.dataset.calDay;
  const courses=state.my.filter(c=>{const s=scheduleOf(c.id);return s&&s.openDate<=day&&s.closeDate>=day;});
  if(!courses.length){close();return;}
  if(anchor===button&&panel)return;
  close();anchor=button;button.setAttribute('aria-expanded','true');button.setAttribute('aria-haspopup','dialog');
  panel=document.createElement('section');panel.className='calendar-course-picker';panel.dataset.dayCoursePicker='';panel.setAttribute('role','dialog');panel.setAttribute('aria-labelledby','calendarCoursePickerTitle');
  panel.innerHTML=`<div class="calendar-picker-heading"><h3 id="calendarCoursePickerTitle">${day.replaceAll('-','/')} 的課程</h3><button type="button" data-close-course-picker aria-label="關閉課程視窗">×</button></div><p class="small muted">當天已選修的 ${courses.length} 門課程。尚未開始研習的課程可取消選修。</p><div class="calendar-picker-courses">${courses.map(c=>`<div class="calendar-enrolled-course"><span>${escapeHtml(c.name)}</span>${state.user&&c.canCancel===true?`<button type="button" class="calendar-course-trash" data-course-cancel="${c.id}" title="取消選修" aria-label="取消選修 ${escapeHtml(c.name)}"><svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7M14 10v7"/></svg></button>`:'<span class="small muted">不可取消</span>'}</div>`).join('')}</div>`;
  document.body.append(panel);
  const rect=button.getBoundingClientRect(),width=Math.min(380,Math.max(240,window.innerWidth-24));panel.style.width=width+'px';panel.style.left=Math.max(12,Math.min(rect.left,window.innerWidth-width-12))+'px';panel.style.top=Math.max(12,Math.min(rect.bottom+6,window.innerHeight-panel.offsetHeight-12))+'px';
  panel.querySelector('[data-close-course-picker]').onclick=()=>close(true);
  if(keyboard)panel.querySelector('[data-close-course-picker]')?.focus();
 }
 document.addEventListener('mouseover',e=>{const button=e.target.closest(selector);if(button)open(button);});
 document.addEventListener('focusin',e=>{const button=e.target.closest(selector);if(button&&!suppressFocus)open(button);});
 // Capture prevents the existing date-filter handler from replacing the calendar before selection.
 document.addEventListener('click',e=>{const button=e.target.closest(selector);if(button){const day=button.dataset.calDay;if(state.my.some(c=>{const s=scheduleOf(c.id);return s&&s.openDate<=day&&s.closeDate>=day;})){e.preventDefault();e.stopImmediatePropagation();open(button,true);}return;}if(panel&&!panel.contains(e.target))close();},true);
 document.addEventListener('keydown',e=>{if(e.key==='Escape'&&panel){e.preventDefault();close(true);}});
 window.addEventListener('resize',()=>close());
 new MutationObserver(()=>{if(anchor&&!anchor.isConnected)close();}).observe(document.getElementById('app')||document.body,{childList:true,subtree:true});
})();
