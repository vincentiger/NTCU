/* NTCU V8: relocate the already wired restart control without duplicating its event handler. */
(() => {
  'use strict';
  const id = 'coursePlayerDialog';
  function patch() {
    const root = document.getElementById(id);
    if (!root || root.dataset.ntcuLayoutV5 !== 'ready') return false;
    const buttons = root.querySelector('.ntcu-v5-inline-actions');
    const restart = root.querySelector('[data-player-restart]');
    if (!buttons || !restart) return false;
    if (restart.parentElement !== buttons) {
      restart.classList.add('ntcu-v5-text-action');
      restart.textContent = '從頭播放';
      buttons.appendChild(restart);
    }
    root.classList.add('ntcu-course-ui-v8');
    return true;
  }
  function scan() {
    if (patch()) return;
    let attempts = 0;
    function retry() {
      if (patch() || ++attempts >= 120 || !document.getElementById(id)) return;
      requestAnimationFrame(retry);
    }
    if (document.getElementById(id)) requestAnimationFrame(retry);
  }
  function init() {
    const observer = new MutationObserver(changes => {
      for (const change of changes) {
        if ([...change.addedNodes].some(n => n.nodeType === 1 && (n.id === id || n.querySelector?.('#'+id)))) { scan(); break; }
      }
    });
    observer.observe(document.body, {childList:true,subtree:false});
    scan();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, {once:true});
  else init();
})();
