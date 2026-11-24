/* NTCU learning-time explanation, UI-only; no changes to timer or player APIs. */
(() => {
  'use strict';
  const rows = [
    ['正常播放影片', '累計經驗證的有效觀看時間'],
    ['暫停影片', '不累計'],
    ['拖動進度條跳過內容', '跳過區間不累計'],
    ['重播已計入的片段', '不重複計入'],
    ['影片卡住或緩衝', '不累計'],
    ['切換到其他瀏覽器分頁', '暫停有效時數累計'],
    ['關閉瀏覽器後重新進入', '保留伺服器已驗證的進度'],
    ['同一帳號開啟兩個播放器', '不允許同時重複累計'],
    ['倍速播放', '按實際時間與已觀看內容計算，上限依課程政策設定']
  ];
  const safe = s => String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
  const markup = () => `<details id="ntcu-watch-policy" class="ntcu-watch-policy" ${window.matchMedia('(min-width: 751px)').matches ? 'open' : ''}><summary>有效研習時數說明 <span class="ntcu-policy-hint">查看計算規則</span></summary><div class="ntcu-policy-content"><p class="ntcu-policy-intro">有效研習時數由系統驗證，不等於影片播放位置。</p><table><caption class="sr-only">有效研習時數累計情境</caption><thead><tr><th scope="col">操作情境</th><th scope="col">是否累計</th></tr></thead><tbody>${rows.map(([a,b])=>`<tr><th scope="row">${safe(a)}</th><td>${safe(b)}</td></tr>`).join('')}</tbody></table><p class="ntcu-policy-note">本表為計算規則設計說明；正式有效時數、倍速及完課資格須以課程設定和伺服器實際驗證結果為準。展示模式不會產生正式研習時數。</p></div></details>`;
  const insert = () => {
    const aside = document.querySelector('#coursePlayerDialog .course-player-aside');
    if (!aside || aside.querySelector('#ntcu-watch-policy')) return;
    const actions = aside.querySelector('.course-player-actions');
    if (actions) actions.insertAdjacentHTML('beforebegin',markup());
    else aside.insertAdjacentHTML('beforeend',markup());
  };
  const observer = new MutationObserver(insert);
  const start = () => { insert(); observer.observe(document.body, { childList: true, subtree: true }); };
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start, {once:true});
  else start();
})();
