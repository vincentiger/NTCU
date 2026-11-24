/* NTCU course dialog layout enhancement. Does not replace app.js or the learning tracker. */
(function () {
  'use strict';
  const HELP = [
    ['正常播放', '依後端驗證結果累計有效觀看時間'],
    ['暫停影片', '不累計'],
    ['拖動跳過', '跳過的影片區間不累計'],
    ['重播片段', '已計入的區間不重複累計'],
    ['緩衝或影片卡住', '不累計'],
    ['切換分頁', '暫停有效時數累計'],
    ['關閉後重新進入', '保留伺服器已驗證進度'],
    ['同帳號多播放器', '不得重複累計'],
    ['倍速播放', '依課程政策、實際時間與已觀看內容計算']
  ];

  function el(tag, className, text) {
    const n = document.createElement(tag);
    if (className) n.className = className;
    if (text !== undefined) n.textContent = text;
    return n;
  }

  function upgrade(root) {
    if (!root || root.dataset.courseLayoutV2 === 'ready') return;
    const dialog = root.querySelector('.course-player-dialog');
    const layout = root.querySelector('.course-player-layout');
    const player = root.querySelector('.course-player-main');
    const aside = root.querySelector('.course-player-aside');
    const buttons = root.querySelector('.course-player-actions');
    const title = root.querySelector('#coursePlayerTitle');
    if (!dialog || !layout || !player || !aside || !buttons || !title) return;
    root.dataset.courseLayoutV2 = 'ready';
    root.classList.add('ntcu-course-layout-v2');

    // Preserve original page code, handlers, video node, heartbeat IDs and progress DOM.
    // Only rearrange existing nodes after the original app creates the dialog.
    title.textContent = title.textContent.replace(/\s*[（(]互動展示[）)]\s*/g, '').trim();
    const description = aside.querySelector(':scope > p:not(.hint)');
    const requirement = aside.querySelector('.stat small');
    const video = player.querySelector('video');

    const information = el('section', 'ntcu-course-information');
    information.setAttribute('aria-labelledby', 'ntcuCourseInfoHeading');
    const heading = el('h3', 'ntcu-course-information-heading', '影片說明及介紹');
    heading.id = 'ntcuCourseInfoHeading';
    information.appendChild(heading);

    const details = el('dl', 'ntcu-course-facts');
    function fact(label, valueNode) {
      const item = el('div', 'ntcu-course-fact');
      item.appendChild(el('dt', '', label));
      const dd = el('dd');
      if (typeof valueNode === 'string') dd.textContent = valueNode;
      else dd.appendChild(valueNode);
      item.appendChild(dd); details.appendChild(item);
      return dd;
    }
    fact('課程名稱', title.textContent);
    const duration = el('span', '', '影片載入後顯示');
    fact('影片長度', duration);
    if (requirement) fact('研習要求', requirement.textContent.replace(/^研習要求\s*/, '') || '依課程設定');
    information.appendChild(details);

    const intro = el('section', 'ntcu-course-intro');
    intro.appendChild(el('h4', '', '課程簡介'));
    const introText = el('p', '', description ? description.textContent.trim() : '課程介紹以正式發布內容為準。');
    intro.appendChild(introText);
    information.appendChild(intro);

    const note = el('p', 'ntcu-course-small-note', '學習內容、講師及教材資訊請以課程正式公告為準。有效研習時數由系統依規則認定。');
    information.appendChild(note);

    // Keep video in its original node. The original event listeners still work.
    const controls = player.querySelector('.course-player-controls');
    const noteOld = player.querySelector('.course-player-note');
    if (noteOld) noteOld.classList.add('ntcu-course-legacy-note');

    const actionsArea = el('div', 'ntcu-player-actions-area');
    actionsArea.appendChild(buttons);
    const mine = buttons.querySelector('[data-page="mine"]');
    if (mine) mine.textContent = '返回我的課程';

    const help = el('details', 'ntcu-learning-time-details');
    const summary = el('summary', 'btn light ntcu-course-action-button', '有效研習時數說明');
    help.appendChild(summary);
    const helpBody = el('div', 'ntcu-learning-time-content');
    helpBody.appendChild(el('p', '', '以下為計算規則說明；實際累計與完課資格以伺服器驗證結果為準。'));
    const list = el('dl', 'ntcu-learning-time-grid');
    HELP.forEach(([scenario, result]) => {
      const item = el('div', 'ntcu-learning-time-rule');
      item.appendChild(el('dt', '', scenario));
      item.appendChild(el('dd', '', result));
      list.appendChild(item);
    });
    helpBody.appendChild(list);
    help.appendChild(helpBody);
    if (mine) mine.before(help); else buttons.appendChild(help);

    const column = el('div', 'ntcu-course-video-column');
    column.appendChild(player);
    column.appendChild(actionsArea);
    layout.replaceChildren(information, column);

    // Keep live server progress and watchMsg elements in the DOM for app.js updates.
    aside.classList.add('ntcu-course-data-support');
    aside.setAttribute('aria-hidden', 'true');
    dialog.appendChild(aside);

    function renderDuration() {
      if (!video) return;
      const s = Number(video.duration);
      if (!Number.isFinite(s) || s <= 0) return;
      const hh = Math.floor(s / 3600);
      const mm = Math.floor((s % 3600) / 60);
      const ss = Math.floor(s % 60);
      duration.textContent = (hh ? String(hh).padStart(2, '0') + ':' : '') + String(mm).padStart(2, '0') + ':' + String(ss).padStart(2, '0');
    }
    if (video) {
      video.addEventListener('loadedmetadata', renderDuration);
      video.addEventListener('durationchange', renderDuration);
      renderDuration();
    }
  }

  function detect() {
    const root = document.getElementById('coursePlayerDialog');
    if (root) upgrade(root);
  }

  const observer = new MutationObserver((changes) => {
    // Watch direct body children only: original app appends/removes the modal here.
    if (changes.some(x => [...x.addedNodes].some(n => n.nodeType === 1 && (n.id === 'coursePlayerDialog' || n.querySelector?.('#coursePlayerDialog'))))) detect();
  });
  function init() {
    observer.observe(document.body, {childList: true});
    detect();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, {once: true});
  else init();
})();
