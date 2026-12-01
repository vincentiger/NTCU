window.NtcuManagedPlayer=async function({id,items,api,fmtTime,onEnd,active,onTimer,resume=null}){
 const video=document.getElementById('learningVideo'),select=document.createElement('select');select.className='ntcu-video-select';select.id='ntcuVideoSelect';select.setAttribute('aria-label','選擇課程/章節影片');
 items.forEach((v,i)=>{const o=document.createElement('option');o.value=v.videoId;o.textContent=(i+1)+'. '+v.name+'（已看 '+fmtTime(v.watchedSeconds)+'）';select.append(o);});const chooser=document.createElement('div');chooser.className='ntcu-video-chooser';const label=document.createElement('label');label.htmlFor=select.id;label.textContent='課程/章節影片';const count=document.createElement('span');count.className='ntcu-video-count';count.textContent='共 '+items.length+' 支';const heading=document.createElement('div');heading.className='ntcu-video-chooser-heading';heading.append(label,count);chooser.append(heading,select);video.before(chooser);

 function updateCompletion(rows){
  const complete=rows.length>0&&rows.every(x=>Number(x.durationSeconds)>0&&Number(x.watchedSeconds)>=Math.max(1,Number(x.durationSeconds)-1));
  if(!active()||!video.isConnected)return false;
  document.querySelectorAll('#coursePlayerDialog [data-watch-gated]').forEach(b=>{b.disabled=!complete;b.setAttribute('aria-disabled',String(!complete));b.title=complete?'':'請先完整觀看本課程所有影片';});
  return complete;
 }
 let lastCompletionCheck=0;
 async function refreshCompletion(){
  try{const rows=await api('/learning/'+id+'/videos');lastCompletionCheck=Date.now();return updateCompletion(rows);}
  catch{updateCompletion([]);return false;}
 }
 updateCompletion(items);
 const materials=await api(`/learning/${id}/files`).catch(()=>[]);if(active()&&video.isConnected&&materials.length){const box=document.createElement('div');box.className='actions';for(const f of materials){const a=document.createElement('a');a.href=`/api/learning/${id}/files/${f.id}`;a.textContent='下載教材：'+f.name;a.className='btn light';a.download=f.name;box.append(a);}chooser.after(box);}
 let session,vid,timer,hls,sending=false,inFlight;const msg=document.getElementById('watchMsg');
 const errorBox=document.createElement('p');errorBox.className='hint notice';errorBox.setAttribute('role','alert');errorBox.hidden=true;video.after(errorBox);
 function failure(message){errorBox.textContent=message;errorBox.hidden=false;}
 video.addEventListener('error',()=>failure('影片無法播放（媒體錯誤 '+(video.error?.code||'未知')+'）：'+(video.error?.message||'請重新開啟課程，若仍失敗請提供此訊息。')));

 function ping(){if(inFlight)return inFlight;inFlight=sendPing().finally(()=>inFlight=null);return inFlight;}
 async function sendPing(){if(!session||sending||!active()||!video.isConnected)return;sending=true;try{const result=await api(`/learning/${id}/videos/${vid}/ping`,{method:'POST',body:{session,position:video.currentTime,playing:!video.seeking&&(!video.paused||video.ended)}});const counter=document.getElementById('watchedCounter');if(counter)counter.textContent=fmtTime(result.watchedSeconds);const bar=document.getElementById('watchedBar');if(bar)bar.style.width=Math.min(100,100*result.watchedSeconds/Math.max(1,result.requiredSeconds))+'%';if(Date.now()-lastCompletionCheck>15000)await refreshCompletion();}catch(e){if(msg)msg.textContent=e.message;}finally{sending=false;}}
 async function start(){errorBox.hidden=true;clearInterval(timer);hls?.destroy();video.pause();session=null;try{vid=Number(select.value);const d=await api(`/learning/${id}/videos/${vid}/start`,{method:'POST',body:{}});if(!active()||!video.isConnected)return;session=d.session;video.dataset.videoId=String(vid);if(resume&&Number(resume.videoId)===vid){const position=resume.position;resume=null;video.addEventListener('loadedmetadata',()=>{if(Number.isFinite(position)&&position>0)video.currentTime=Math.min(position,Number.isFinite(video.duration)?video.duration:position);},{once:true});}video.querySelectorAll('track').forEach(t=>t.remove());if(d.subtitle){const track=document.createElement('track');track.kind='subtitles';track.src=d.subtitle;track.srclang='zh';track.label='中文字幕';track.default=true;video.append(track);}
 if(d.url.includes('.m3u8')&&window.Hls?.isSupported()){hls=new Hls();hls.on(Hls.Events.ERROR,(_,d)=>{if(d.fatal){failure('串流載入失敗：'+d.type+' / '+d.details+(d.response?.code?'（HTTP '+d.response.code+'）':''));clearInterval(timer);}});hls.loadSource(d.url);hls.attachMedia(video);}else video.src=d.url;
 if(msg)msg.textContent='已連接學習紀錄服務。切換影片後按播放繼續。';timer=setInterval(ping,1500);onTimer(timer);
 }catch(e){if(msg)msg.textContent=e.message;failure(e.message);}}
 if(resume?.videoId&&items.some(x=>Number(x.videoId)===resume.videoId))select.value=String(resume.videoId);select.onchange=()=>{resume=null;start();};video.addEventListener('play',ping);video.addEventListener('pause',ping);video.addEventListener('ended',async()=>{await ping();await ping();if(await refreshCompletion())onEnd();});await start();
 const obs=new MutationObserver(()=>{if(!video.isConnected){clearInterval(timer);hls?.destroy();obs.disconnect();}});obs.observe(document.body,{childList:true,subtree:true});
};
