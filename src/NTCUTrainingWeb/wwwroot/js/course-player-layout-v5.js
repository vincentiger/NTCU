/* NTCU course-player layout v5. Presentation only; retains original controls/events/APIs. */
(() => {
  'use strict';
  function tag(name, className) {
    const node = document.createElement(name);
    if (className) node.className = className;
    return node;
  }
  function upgrade(root) {
    if (!root || root.dataset.ntcuLayoutV5 === 'ready') return true;
    const layout = root.querySelector('.course-player-layout');
    const info = root.querySelector('.ntcu-course-information');
    const column = root.querySelector('.ntcu-course-video-column');
    const main = column?.querySelector('.course-player-main');
    const actions = column?.querySelector('.course-player-actions');
    const actionArea = column?.querySelector('.ntcu-player-actions-area');
    const facts = info?.querySelector('.ntcu-video-metadata, .ntcu-course-facts');
    if (!layout || !info || !column || !main || !actions || !actionArea || !facts) return false;

    // Only present actual existing controls; do not re-create their event handlers.
    const help = actions.querySelector('.ntcu-learning-time-details');
    const back = actions.querySelector('[data-page="mine"]');
    const allButtons = [...actions.children].filter(e => e.tagName === 'BUTTON' && e !== back);
    if (!help || !back || !allButtons.length) return false;

    const oldTitle = root.querySelector('#coursePlayerTitle');
    const existingCourseName = facts.querySelector('.ntcu-course-fact:first-child dd')?.textContent?.trim();
    const courseName = existingCourseName || oldTitle?.textContent?.trim() || '課程影片';
    const titleRow = tag('div', 'ntcu-v5-title-row');
    const title = tag('h2', 'ntcu-v5-title');
    title.id = 'ntcuV5CourseTitle';
    const label = tag('span', 'ntcu-v5-name-label');
    label.textContent = '影片名稱：';
    const value = tag('span', 'ntcu-v5-name-value');
    value.textContent = courseName.replace(/\s*[（(]互動展示[）)]\s*/g, '').trim();
    title.append(label, value);
    titleRow.appendChild(title);
    info.prepend(titleRow);

    // Keep the six existing metadata fields as-is, but avoid duplicate course name.
    const heading = info.querySelector('.ntcu-course-information-heading');
    if (heading) heading.classList.add('ntcu-v5-old-heading');
    const firstFact = facts.querySelector('.ntcu-course-fact:first-child');
    if (firstFact && firstFact.querySelector('dt')?.textContent.trim() === '課程名稱') firstFact.hidden = true;
    if (oldTitle) oldTitle.classList.add('ntcu-v5-original-title');
    if (root.hasAttribute('aria-labelledby')) root.setAttribute('aria-labelledby', title.id);

    // Navigation above video: the original help and return button elements are moved.
    const topNav = tag('nav', 'ntcu-v5-top-links');
    topNav.setAttribute('aria-label', '播放器上方操作');
    help.classList.add('ntcu-v5-top-help');
    back.classList.add('ntcu-v5-text-action', 'ntcu-v5-return');
    back.textContent = '返回我的課程';
    topNav.append(help, back);
    column.insertBefore(topNav, main);

    // Put the original exam/survey/certificate buttons below the player.
    // Moving DOM nodes preserves listeners and original behavior.
    actionArea.classList.add('ntcu-v5-bottom-actions');
    actions.classList.add('ntcu-v5-inline-actions');
    allButtons.forEach(btn => btn.classList.add('ntcu-v5-text-action'));
    root.classList.add('ntcu-course-layout-v5');
    root.dataset.ntcuLayoutV5 = 'ready';
    return true;
  }
  function scan() {
    const root = document.getElementById('coursePlayerDialog');
    if (!root || root.dataset.ntcuLayoutV5 === 'ready') return;
    if (upgrade(root)) return;
    let attempt = 0;
    const retry = () => {
      if (!root.isConnected || upgrade(root) || ++attempt >= 40) return;
      requestAnimationFrame(retry);
    };
    requestAnimationFrame(retry);
  }
  function init() {
    if (!document.body) return;
    new MutationObserver(changes => {
      if (changes.some(c => [...c.addedNodes].some(n => n.nodeType === 1 &&
        (n.id === 'coursePlayerDialog' || n.querySelector?.('#coursePlayerDialog'))))) scan();
    }).observe(document.body, {childList:true});
    scan();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, {once:true});
  else init();
})();
