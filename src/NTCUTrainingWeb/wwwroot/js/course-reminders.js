(() => {
 let active=null, polling=false;
 const shown=new Set();
 const fields=['dayBefore','threeHoursBefore','email','inApp'];
 function notify(notices){for(const n of notices){const key=state.user?.id+':'+n.id;if(!shown.has(key)){shown.add(key);window.NtcuNotify.message(n.body);}}}
 async function openSettings(requested,trigger){
  if(!state.user){window.NtcuNotify.error('請先登入。');return;}
  const ids=[...new Set(requested.map(Number).filter(id=>Number.isInteger(id)&&id>0))];
  if(!ids.length){window.NtcuNotify.message('請先勾選課程。');return;}
  if(active)return;
  const dialog=document.createElement('dialog');active=dialog;dialog.className='course-reminder-dialog';dialog.setAttribute('aria-labelledby','reminderDialogTitle');
  dialog.innerHTML='<header><h2 id="reminderDialogTitle">提醒設定</h2><button type="button" data-reminder-close aria-label="關閉提醒設定">×</button></header><div class="reminder-dialog-body"><p role="status">正在載入設定…</p></div>';
  document.body.append(dialog);dialog.showModal();let saving=false;
  const close=()=>{if(!saving)dialog.close();};
  dialog.querySelector('[data-reminder-close]').onclick=close;
  dialog.addEventListener('cancel',e=>{if(saving)e.preventDefault();});
  dialog.addEventListener('close',()=>{dialog.remove();if(active===dialog)active=null;if(trigger?.isConnected)trigger.focus();});
  try{
   const data=await api('/reminders');if(!dialog.isConnected)return;
   const courses=data.courses.filter(c=>ids.includes(c.id));
   const validIds=courses.map(c=>c.id);
   const details=validIds.length===1?await api('/reminders?courseId='+validIds[0]):data;
   if(!dialog.isConnected)return;
   const p=details.preferences;
   const body=dialog.querySelector('.reminder-dialog-body');
   body.innerHTML=`<p class="reminder-course-names">${courses.map(c=>escapeHtml(c.name)).join('<br>')}</p>${courses.length<ids.length?'<p class="reminder-warning">部分課程已開始、未設定開始時間或已下架，無法設定課前提醒。</p>':''}${courses.length>1?'<p class="small muted">下列設定會套用至以上所有課程，取代各課程原有設定。</p>':''}<form data-reminder-form><fieldset ${!courses.length?'disabled':''}><legend>提醒時間</legend><label><input type="checkbox" name="dayBefore" ${p.dayBefore?'checked':''}> 前一天</label><label><input type="checkbox" name="threeHoursBefore" ${p.threeHoursBefore?'checked':''}> 前三小時</label></fieldset><fieldset ${!courses.length?'disabled':''}><legend>通知方式</legend><label><input type="checkbox" name="email" ${p.email?'checked':''}> Email</label><label><input type="checkbox" name="inApp" ${p.inApp?'checked':''}> 站內提醒</label></fieldset><p class="small muted">依課程開放起始時間（台灣時間）提醒，已過提醒時間不補寄。</p>${!data.emailConfigured?'<p class="reminder-warning">Email 服務尚未設定，目前不會寄出郵件。</p>':''}<div class="actions"><button type="button" class="btn light" data-reminder-cancel>取消</button><button type="submit" class="btn primary" ${!courses.length?'disabled':''}>儲存提醒設定</button></div></form><div data-reminder-notices></div>`;
   const form=body.querySelector('form');form.querySelector('[data-reminder-cancel]').onclick=close;
   form.addEventListener('submit',async e=>{
    e.preventDefault();e.stopPropagation();if(saving||!validIds.length)return;
    const values=Object.fromEntries(fields.map(k=>[k,form.elements[k].checked]));saving=true;
    for(const el of form.querySelectorAll('button,input'))el.disabled=true;
    try{let saved=0;const errors=[];for(const courseId of validIds){try{await api('/reminders',{method:'POST',body:{...values,courseId}});saved++;}catch(error){errors.push(error.message);}}if(errors.length)throw Error(`已儲存 ${saved} 門；${errors.length} 門未成功：${errors[0]}`);window.NtcuNotify.message('提醒設定已儲存。');saving=false;dialog.close();}
    catch(error){window.NtcuNotify.error(error.message);}finally{saving=false;for(const el of form.querySelectorAll('button,input'))el.disabled=false;}
   });
   const notices=data.notices.filter(n=>ids.includes(n.courseId));const box=body.querySelector('[data-reminder-notices]');
   if(notices.length)box.innerHTML='<h3>站內提醒</h3>'+notices.map(n=>`<article class="course-reminder-notice"><p>${escapeHtml(n.body)}</p><div class="actions"><button type="button" class="btn light" data-read="${n.id}">標為已讀</button></div></article>`).join('');
   box.addEventListener('click',async e=>{const b=e.target.closest('[data-read]');if(!b)return;b.disabled=true;try{await api('/reminders/'+b.dataset.read+'/read',{method:'POST',body:{}});b.closest('article').remove();}catch(error){window.NtcuNotify.error(error.message);b.disabled=false;}});
  }catch(error){if(dialog.isConnected)dialog.querySelector('.reminder-dialog-body').textContent='提醒設定無法載入：'+error.message;}
 }
 document.addEventListener('click',e=>{const b=e.target.closest('[data-course-reminder]');if(b){e.preventDefault();openSettings([b.dataset.courseReminder],b);}});
 document.addEventListener('ntcu:reminder-courses',e=>openSettings(e.detail.ids,document.activeElement));
 async function poll(){if(polling||!state.user||state.page!=='mine'||document.hidden)return;polling=true;try{const data=await api('/reminders');if(state.user&&state.page==='mine')notify(data.notices);}catch{/* Retry next minute. */}finally{polling=false;}}
 setInterval(poll,60000);poll();
})();
