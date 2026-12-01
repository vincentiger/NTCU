(()=>{
 let pending=false;
 const states={
  unknown:['is-unknown','影音服務狀態確認中'],
  unconfigured:['is-unknown','頻寬額度尚未設定'],
  unavailable:['is-unknown','影音服務暫時無法確認'],
  normal:['is-normal','頻寬暢通'],
  busy:['is-busy','觀看擁擠，請稍候'],
  limited:['is-limited','已達觀看人數限制，請稍候']
 };
 function render(result){
  const online=document.getElementById('onlineCount'),watching=document.getElementById('watchingCount'),status=document.getElementById('mediaServiceStatus');
  if(online)online.textContent=Number.isInteger(result?.online)?result.online+' 人':'暫無資料';
  if(watching)watching.textContent=Number.isInteger(result?.watching)?result.watching+' 人':'暫無資料';
  if(status){const [cls,label]=states[result?.mediaStatus]||states.unknown;status.className='media-service-state '+cls;status.querySelector('span').textContent=label;}
 }
 async function heartbeat(){
  if(pending||document.hidden||typeof state==='undefined'||!state.csrf)return;
  pending=true;
  try{render(await api('/presence',{method:'POST',body:{}}));}catch{render(null);}finally{pending=false;}
 }
 setInterval(heartbeat,10000);setTimeout(heartbeat,1500);
 document.addEventListener('visibilitychange',heartbeat);
 new MutationObserver(()=>{if(document.getElementById('onlineCount')?.textContent==='讀取中')heartbeat();}).observe(document.body,{childList:true,subtree:true});
})();
