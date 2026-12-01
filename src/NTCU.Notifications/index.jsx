import React from 'react';
import {createRoot} from 'react-dom/client';
import {flushSync} from 'react-dom';
import {Toaster, toast} from 'sonner';
import './notifications.css';

const rootElement=document.createElement('div');
rootElement.id='ntcu-notifications';
document.body.append(rootElement);
const root=createRoot(rootElement);
flushSync(()=>root.render(<>
  <Toaster id="ntcu-center" position="top-center" className="ntcu-toast-center" theme="light" richColors visibleToasts={1} swipeDirections={[]} toastOptions={{closeButton:false}} />
  <Toaster id="ntcu-notices" position="bottom-right" theme="light" richColors closeButton toastOptions={{duration:6000}} />
  <Toaster id="ntcu-confirm" position="top-center" className="ntcu-toast-center ntcu-confirm-host" theme="light" visibleToasts={1} swipeDirections={[]} toastOptions={{closeButton:false}} />
  <Toaster id="ntcu-help" position="top-center" className="ntcu-toast-center ntcu-help-host" theme="light" visibleToasts={1} swipeDirections={[]} />
</>));

function position(){
  const area=document.querySelector('.cm-toolbar')||document.querySelector('#ntcu-admin-main');
  const bounds=area?.getBoundingClientRect();
  rootElement.style.setProperty('--ntcu-toast-center-x',(bounds?.width?bounds.left+bounds.width/2:window.innerWidth/2)+'px');
}
position();window.addEventListener('resize',position);
let cancelConfirmation,closeHelp,sequence=0,resultId;
function showTranscodeHelp(trigger,upload=false){
  closeHelp?.();position();const id='ntcu-help-'+(++sequence),parent=trigger.closest('[data-sonner-toast]');if(parent)parent.inert=true;
  const escapeHelp=e=>{if(e.key==="Escape"&&!parent){e.preventDefault();e.stopPropagation();finishHelp();}};document.addEventListener("keydown",escapeHelp,true);
  let closed=false;const finishHelp=()=>{document.removeEventListener("keydown",escapeHelp,true);if(closed)return;closed=true;closeHelp=null;toast.dismiss(id);if(parent)parent.inert=false;if(trigger.isConnected)trigger.focus();};closeHelp=finishHelp;
  toast(upload?'影片上傳與處理說明':'什麼是轉碼檔？',{
    id,testId:id,toasterId:'ntcu-help',duration:Infinity,closeButton:false,className:'ntcu-transcode-help',
    description:upload?<><p><strong>選擇章節 → 分段上傳 → 完整性驗證 → 原解析度 HLS → 授權播放</strong></p>
      <ul>
        <li><strong>適用章節：</strong>可複選；「共用」代表本課程所有章節，包含日後新增章節，影片只存一份。</li>
        <li><strong>檔案與命名：</strong>支援 MP4、MOV、WebM，最大 10 GiB；儲存檔名採影片編號並保留副檔名，不會更改您電腦上的原始檔。</li>
        <li><strong>自動分段上傳：</strong>每段 8 MiB，逐段校驗完整性；不必自行剪片。中斷後選擇相同原始檔，按「繼續上傳」接續，已傳分段保留 7 天。</li>
        <li><strong>保留原解析度：</strong>不另產生 360p／720p。相容的 H.264／AAC 或無音軌影片，驗證後直接封裝為 HLS，不重新壓縮；原片為 1080p 或 4K，就保留該解析度。</li>
        <li><strong>必要時才轉碼：</strong>不相容的影像編碼才轉為 H.264，保留原解析度；只有音訊不相容則僅轉音訊。轉碼仍可能改變畫質，不能視為無損；不支援的格式或損壞影片會顯示失敗原因。</li>
        <li><strong>串流檔案：</strong>以 4 秒為目標切成 .ts 檔；直接封裝時實際段長取決於原片關鍵影格，並產生 .m3u8 播放清單（HLS），讓播放器逐段載入；這與上傳時的 8 MiB 分段用途不同。</li>
        <li><strong>處理時間：</strong>依影片長度、格式、磁碟與主機負載而異；直接封裝省去重新編碼，但仍須完成驗證。上傳進度 100% 只代表傳送完成，不代表已可播放。</li>
        <li><strong>觀看影片：</strong>單一原解析度 HLS 完成並確認成功後，影片列表才會開放觀看；播放前會檢查使用者與課程權限。</li>
      </ul><p><strong>狀態說明：</strong>「等待影片處理」表示排隊；「影片處理中」可能正在驗證、封裝或必要轉碼，不代表一定重新壓縮。顯示「可播放」後才能觀看。</p><p><strong>失敗與重試：</strong>已驗證且相符的完成階段可供重試重用；未完成的編碼階段可能重新處理。原始檔與播放成品均透過權限控管，不直接公開。</p></>:<><p><strong>串流成品是供網頁播放的檔案；封裝不等於重新編碼。只有不相容格式才需要轉碼。</strong></p>
      <p>例如上傳一支「課程影片.mp4」，目前系統會產生：</p><ul>
        <li><strong>單一原解析度影片</strong>：相容編碼直接封裝，不另製作低解析度版本。</li>
        <li><strong>影片分段檔（.ts）</strong>：把影片切成許多小段，播放時逐段下載。</li>
        <li><strong>播放清單（.m3u8）</strong>：告訴播放器各段影片的位置與播放順序。</li>
      </ul><p>這組檔案稱為 <strong>HLS 串流影片</strong>，學員不用先下載完整影片，就能開始觀看。</p>
      <ul><li><strong>原始檔</strong>：你上傳的 MP4 等影片。</li><li><strong>轉碼檔</strong>：系統產生、供網頁播放的檔案。</li></ul>
      <p>這與「大檔分段上傳」不同：分段上傳是為了方便傳送；轉碼分段是為了方便播放。</p></>,
    action:{label:'關閉說明',onClick:finishHelp},onDismiss:finishHelp
  });
  const observer=new MutationObserver(()=>{const help=rootElement.querySelector('[data-testid="'+id+'"]');if(help&&!closed){help.setAttribute('role','dialog');help.setAttribute('aria-label',upload?'影片上傳與處理說明':'轉碼檔說明');help.querySelector('[data-action]')?.focus();observer.disconnect();}});observer.observe(rootElement,{childList:true,subtree:true});setTimeout(()=>observer.disconnect(),1500);
}
function confirmDeletion(count){
  cancelConfirmation?.();position();
  const previous=document.activeElement,id='ntcu-delete-'+(++sequence);
  return new Promise(resolve=>{
    let settled=false;
    const finish=value=>{if(settled)return;settled=true;closeHelp?.();cancelConfirmation=null;document.removeEventListener('keydown',escape,true);toast.dismiss(id);if(previous?.isConnected)previous.focus();resolve(value);};
    const escape=e=>{if(e.key==='Escape'){e.preventDefault();e.stopPropagation();if(closeHelp){closeHelp();return;}finish(false);}};
    cancelConfirmation=()=>finish(false);
    document.addEventListener('keydown',escape,true);
    toast('刪除課程警告',{
      id,testId:id,toasterId:'ntcu-confirm',duration:Infinity,dismissible:true,closeButton:false,className:'ntcu-confirm-toast',
      description:<><p>即將刪除 {count} 門課程。</p><ul>
        <li>刪除課程將一併移除章節、專用影片及原始檔、轉碼檔<button type="button" className="ntcu-info-trigger" aria-label="轉碼檔說明" aria-haspopup="dialog" onClick={e=>{e.stopPropagation();showTranscodeHelp(e.currentTarget);}}>𖦹</button>。</li>
        <li>其他課程仍使用的影片保留，只解除關聯。</li>
        <li>學習紀錄與操作紀錄保留。</li>
      </ul><strong>確定刪除?</strong></>,
      cancel:{label:'取消',onClick:()=>finish(false)},
      action:{label:'確定刪除',onClick:()=>finish(true)},
      onDismiss:()=>finish(false)
    });
    // Sonner schedules rendering; focus the safer native Cancel action once mounted.
    const observer=new MutationObserver(()=>{
      const cancel=rootElement.querySelector('[data-testid="'+id+'"] [data-cancel]');
      if(cancel){cancel.focus();observer.disconnect();}
    });
    observer.observe(rootElement,{childList:true,subtree:true});
    setTimeout(()=>observer.disconnect(),1500);
  });
}
window.NtcuNotify={
  async success(text='儲存成功',{small=false,duration=1000}={}){
    position();if(resultId)toast.dismiss(resultId);const id='ntcu-result-'+(++sequence);resultId=id;toast.success(text,{id,toasterId:'ntcu-center',duration,className:small?'ntcu-added-toast':'ntcu-saved-toast'});
    await new Promise(resolve=>setTimeout(resolve,duration));toast.dismiss(id);
  },
  message(text,isError=false){
    if(!text){toast.dismiss('ntcu-message');return;}
    (isError?toast.error:toast.success)(String(text),{id:'ntcu-message',toasterId:'ntcu-notices',duration:isError?8000:5000});
  },
  error(text){toast.error(String(text),{id:'ntcu-error',toasterId:'ntcu-notices',duration:8000});},
  progress(text){toast.loading(String(text),{id:'ntcu-upload',toasterId:'ntcu-notices',duration:Infinity,closeButton:false});},
  endProgress(){toast.dismiss('ntcu-upload');},
  uploadHelp(trigger){showTranscodeHelp(trigger,true);},
  confirmDeletion,
  cancelConfirmation(){cancelConfirmation?.();},
  dispose(){closeHelp?.();cancelConfirmation?.();toast.dismiss();window.removeEventListener('resize',position);root.unmount();rootElement.remove();}
};
