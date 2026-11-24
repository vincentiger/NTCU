/* NTCU course player v6: presentation only; leave app.js, video events and API calls untouched. */
(() => {
  'use strict';
  const ROOT = 'coursePlayerDialog';
  function apply(root) {
    if (!root || root.dataset.ntcuLayoutV5 !== 'ready') return false;
    if (root.dataset.ntcuCleanV6 === 'ready') return true;
    const originalTitle = root.querySelector('#coursePlayerTitle');
    const name = root.querySelector('.ntcu-v5-name-value');
    const info = root.querySelector('.ntcu-course-information');
    const topLinks = root.querySelector('.ntcu-v5-top-links');
    const actionButtons = root.querySelectorAll('.ntcu-v5-inline-actions > button');
    if (!originalTitle || !name || !info || !topLinks || actionButtons.length < 3) return false;

    // v5 inadvertently uses the first metadata value (video ID) as the course name.
    // The original title remains in the DOM and is populated by app.js.
    const actualName = originalTitle.textContent.replace(/\s*[（(]互動展示[）)]\s*/g, '').trim();
    if (actualName) name.textContent = actualName;
    const title = root.querySelector('#ntcuV5CourseTitle');
    const dialog = root.querySelector('.course-player-dialog');
    if (title && dialog) dialog.setAttribute('aria-labelledby', title.id);
    // The help paragraph is visually removed; avoid a hidden aria-describedby target.
    if (dialog?.getAttribute('aria-describedby') === 'coursePlayerHelp') dialog.removeAttribute('aria-describedby');

    // Reuse existing buttons so all original click handlers and permissions survive.
    const labels = [['go-exam','線上測驗'], ['player-survey','滿意度調查']];
    for (const [attr, text] of labels) {
      const button = attr === 'go-exam' ? root.querySelector('[data-action="go-exam"]') : root.querySelector('[data-player-survey]');
      if (button) button.textContent = text;
    }
    const certificate = [...actionButtons].find(b => b.hasAttribute('data-action') && b.getAttribute('data-action') !== 'go-exam' && /證明|成果/.test(b.textContent));
    if (certificate) certificate.textContent = '學習成果證明';
    else {
      const btn = [...actionButtons].find(b => /證明|成果/.test(b.textContent));
      if (btn) btn.textContent = '學習成果證明';
    }
    // Keep course metadata fields unchanged; remove two demonstration-only disclaimer notes visually.
    root.classList.add('ntcu-clean-course-v6');
    root.dataset.ntcuCleanV6 = 'ready';
    return true;
  }
  function scan() {
    const root = document.getElementById(ROOT);
    if (!root || root.dataset.ntcuCleanV6 === 'ready') return;
    if (apply(root)) return;
    let count = 0;
    const retry = () => {
      if (!root.isConnected || apply(root) || ++count >= 90) return;
      requestAnimationFrame(retry);
    };
    requestAnimationFrame(retry);
  }
  function init() {
    if (!document.body) return;
    new MutationObserver(changes => {
      if (changes.some(change => Array.from(change.addedNodes).some(n => n.nodeType === 1 && (n.id === ROOT || n.querySelector?.('#' + ROOT))))) scan();
    }).observe(document.body, {childList:true});
    scan();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, {once:true});
  else init();
})();
