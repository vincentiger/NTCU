(()=>{
 let current=null;
 document.addEventListener('click',async event=>{
  const button=event.target.closest('[data-course-trial]');if(!button)return;
  event.preventDefault();if(current)current();
  const id=Number(button.dataset.courseTrial);
  const course=state.courses.find(c=>Number(c.id)===id);if(!course)return;
  const dialog=document.createElement('dialog');dialog.className='course-reminder-dialog course-trial-dialog';
  dialog.setAttribute('aria-labelledby','courseTrialTitle');
  dialog.innerHTML='<header><h2 id="courseTrialTitle">課程試播</h2><button type="button" data-trial-close aria-label="關閉試播">×</button></header><div class="reminder-dialog-body"><h3></h3><video controls playsinline preload="metadata" style="width:100%;max-height:65vh;background:#000" aria-label="課程試播影片"></video><p data-trial-message role="status">正在載入試播影片…</p><div class="actions"><button type="button" class="btn outline" data-trial-close>關閉</button></div></div>';
  dialog.querySelector('h3').textContent=course.name;
  const video=dialog.querySelector('video'),message=dialog.querySelector('[data-trial-message]');
  let hls=null,closed=false;
  const close=()=>{closed=true;video.pause();hls?.destroy();video.removeAttribute('src');video.load();dialog.close();dialog.remove();current=null;if(button.isConnected)button.focus();};
  current=close;dialog.addEventListener('cancel',e=>{e.preventDefault();close();});dialog.addEventListener('click',e=>{if(e.target.closest('[data-trial-close]'))close();});
  document.body.append(dialog);dialog.showModal();
  try{
   const data=await api('/courses/'+id+'/trial',{method:'POST',body:{}});
   if(closed)return;
   const limit=()=>{if(video.currentTime>=60){video.pause();video.currentTime=60;message.textContent='試播結束，請選修後至「我的課程」觀看完整影片。';}};
   video.addEventListener('timeupdate',limit);video.addEventListener('seeking',limit);
   video.addEventListener('ended',()=>{message.textContent='試播結束，請選修後至「我的課程」觀看完整影片。';});
   video.addEventListener('error',()=>{message.textContent='試播影片暫時無法播放，請稍後重試。';});
   if(window.Hls?.isSupported()){hls=new Hls();hls.on(Hls.Events.ERROR,(_,d)=>{if(d.fatal){video.pause();message.textContent='試播串流無法載入，請稍後重試。';}});hls.loadSource(data.url);hls.attachMedia(video);}
   else video.src=data.url;
   message.textContent='試播開頭一分鐘內的內容，不計入研習時數。';video.play().catch(()=>{});
  }catch(error){if(!closed){message.textContent=error.message;toast(error.message,true);}}
 });
})();
