/* Video introduction metadata v4: presentation only, never modifies watch/session APIs. */
(function () {
  'use strict';
  const DEMO = Object.freeze({
    videoNo: '202401002', source: '—', count: '1',
    educationHours: '1', views: '2456'
  });
  const LABELS = ['影片編號', '資源出處', '影片數量', '播放總時長', '教育時數', '觀看次數'];
  function mk(tag, cls, text) {
    const n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text !== undefined) n.textContent = String(text);
    return n;
  }
  function formatDuration(seconds) {
    if (!Number.isFinite(seconds) || seconds <= 0) return '影片載入後顯示';
    const total = Math.round(seconds);
    const h = Math.floor(total / 3600), m = Math.floor(total % 3600 / 60), s = total % 60;
    return h ? [h,m,s].map((x,i)=>i?String(x).padStart(2,'0'):String(x)).join(':')
      : [m,s].map(x=>String(x).padStart(2,'0')).join(':');
  }
  function apply(root) {
    if (!root || root.dataset.ntcuMetadataV4 === 'ready') return true;
    const info = root.querySelector('.ntcu-course-information');
    const existingFacts = info?.querySelector('.ntcu-course-facts');
    const video = root.querySelector('.ntcu-course-video-column video');
    if (!info || !existingFacts || !video) return false;
    const isDemo = video.id === 'demoLearningVideo';
    // Do not copy demonstration figures to actual learner courses.
    const values = isDemo ? DEMO : {
      videoNo: video.dataset.videoNumber || '—',
      source: video.dataset.resourceSource || '—',
      count: video.dataset.videoCount || '—',
      educationHours: video.dataset.educationHours || '—',
      views: video.dataset.viewCount || '—'
    };
    const duration = mk('span', 'ntcu-metadata-duration', formatDuration(video.duration));
    const factList = mk('dl', 'ntcu-course-facts ntcu-video-metadata');
    const data = [values.videoNo, values.source, values.count, duration, values.educationHours, values.views];
    LABELS.forEach((label, i) => {
      const item = mk('div', 'ntcu-course-fact');
      item.appendChild(mk('dt', '', label));
      const dd = mk('dd', '', '');
      if (data[i] instanceof Node) dd.appendChild(data[i]);
      else dd.textContent = String(data[i]);
      item.appendChild(dd);
      factList.appendChild(item);
    });
    existingFacts.replaceWith(factList);
    root.classList.add('ntcu-video-metadata-v4');
    root.dataset.ntcuMetadataV4 = 'ready';
    const descriptionTitle = info.querySelector('.ntcu-course-information-heading');
    if (descriptionTitle) descriptionTitle.textContent = '影片說明及介紹';
    const introTitle = info.querySelector('.ntcu-course-intro h4');
    if (introTitle) introTitle.textContent = '影片介紹';
    let note = info.querySelector('.ntcu-metadata-note');
    if (!note) {
      note = mk('p', 'ntcu-metadata-note');
      factList.after(note);
    }
    note.textContent = isDemo
      ? '以上編號、數量、教育時數及觀看次數為提供的展示資料；正式觀看紀錄及研習資格仍依伺服器判定。'
      : '如資料尚未提供，顯示「—」；正式課程資訊以後台資料為準。';
    const updateDuration = () => { duration.textContent = formatDuration(video.duration); };
    video.addEventListener('loadedmetadata', updateDuration);
    video.addEventListener('durationchange', updateDuration);
    updateDuration();
    return true;
  }
  function scan() {
    const root = document.getElementById('coursePlayerDialog');
    if (!root || root.dataset.ntcuMetadataV4 === 'ready') return;
    if (!apply(root)) {
      // Existing layout enhancement runs after the modal is inserted.
      let attempts = 0;
      function retry() {
        if (!root.isConnected || apply(root) || ++attempts >= 24) return;
        requestAnimationFrame(retry);
      }
      requestAnimationFrame(retry);
    }
  }
  function init() {
    if (!document.body) return;
    const observer = new MutationObserver(changes => {
      if (changes.some(x => Array.from(x.addedNodes).some(n => n.nodeType === 1 &&
        (n.id === 'coursePlayerDialog' || n.querySelector?.('#coursePlayerDialog'))))) scan();
    });
    observer.observe(document.body, {childList: true});
    scan();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, {once:true});
  else init();
})();
