document.addEventListener('click', async event => {
  const button=event.target.closest('[data-login-intro]');
  if(!button)return;
  const video=document.getElementById('loginIntroVideo');
  if(!video)return;
  const portrait=video.parentElement.querySelector('img.page-head-portrait');
  const update=(playing,label)=>{button.dataset.playing=String(playing);button.title=label;button.setAttribute('aria-label',label);};
  const restore=()=>{video.hidden=true;if(portrait)portrait.hidden=false;update(false,'重新播放頁面介紹（含聲音）');};
  if(!video.dataset.bound){
    video.dataset.bound='true';
    video.addEventListener('play',()=>{video.hidden=false;if(portrait)portrait.hidden=true;update(true,'暫停頁面介紹');});
    video.addEventListener('pause',()=>update(false,'播放頁面介紹（含聲音）'));
    video.addEventListener('ended',restore);
    video.addEventListener('error',()=>{restore();update(false,'影片無法載入，點此重試');});
  }
  if(!video.paused){video.pause();return;}
  button.disabled=true;
  try{if(video.error)video.load();video.muted=false;await video.play();}
  catch{restore();update(false,'影片未能播放，點此重試');}
  finally{button.disabled=false;}
});
