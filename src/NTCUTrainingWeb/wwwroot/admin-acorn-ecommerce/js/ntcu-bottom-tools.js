/* NTCU V12: account on the left; Acorn utilities hidden below it until hovered/focused. */
(function () {
  'use strict';
  function init() {
    var nav = document.querySelector('#nav .nav-content');
    if (!nav) return;
    var tools = nav.querySelector('ul.menu-icons');
    var user = nav.querySelector('.user-container');
    var menu = nav.querySelector('.menu-container');
    if (!tools || !user || !menu) return;
    var footer = nav.querySelector('.ntcu-sidebar-footer');
    if (!footer) {
      footer = document.createElement('div');
      footer.className = 'ntcu-sidebar-footer';
      footer.setAttribute('aria-label', '管理員與側欄工具');
      menu.insertAdjacentElement('afterend', footer);
    }
    var bar = footer.querySelector('.ntcu-sidebar-userbar');
    if (!bar) {
      bar = document.createElement('div');
      bar.className = 'ntcu-sidebar-userbar';
      footer.appendChild(bar);
    }
    bar.appendChild(user);
    user.classList.add('ntcu-bottom-user');
    var name = user.querySelector('.name');
    if (name) name.textContent = 'Vincent';
    var anchor = user.querySelector('a.user');
    if (anchor) {
      anchor.setAttribute('aria-label', 'Vincent，管理員選單');
      anchor.setAttribute('title', 'Vincent，管理員選單');
    }
    var redundant = footer.querySelector('.ntcu-tools-toggle');
    if (redundant) redundant.remove();
    footer.appendChild(tools);
    tools.classList.add('ntcu-bottom-tools');
    tools.id = 'ntcu-bottom-tools';
    tools.setAttribute('aria-label', '側欄工具');
    ['搜尋', '固定或收合側欄', '切換外觀', '通知'].forEach(function (label, i) {
      var li = tools.children[i];
      var a = li && li.querySelector('a');
      if (a) { a.setAttribute('aria-label', label); a.setAttribute('title', label); }
    });
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, { once: true });
  else init();
})();
