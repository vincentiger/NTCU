/* Course presentation v3: preserve course player and existing learning APIs. */
(function () {
  'use strict';
  const DEMO_INTRO = '在北得拉曼的飛鼠部落裡，一心想成為第一位女領袖的女孩吉娃斯，正因不能射箭而心情沮喪。當她與好友飛卉和猴子乃奈在山林中散心時，竟發現一條不曾走過的路，通往荒廢已久的古戰場！';
  function adjust(root) {
    if (!root || root.dataset.coursePresentationV3 === 'ready') return;
    if (!root.classList.contains('ntcu-course-layout-v2')) return;
    const main = root.querySelector('.course-player-main');
    const info = root.querySelector('.ntcu-course-information');
    const end = root.querySelector('#videoSurveyAfterEnd');
    const actions = root.querySelector('.ntcu-player-actions-area .course-player-actions');
    if (!main || !info || !end || !actions) return;

    root.dataset.coursePresentationV3 = 'ready';
    root.classList.add('ntcu-course-presentation-v3');
    const introHeading = info.querySelector('.ntcu-course-intro h4');
    const intro = info.querySelector('.ntcu-course-intro p');
    const video = main.querySelector('video');
    if (introHeading) introHeading.textContent = '影片介紹';
    // Only the demonstration video gets this story. Real course data is preserved.
    if (intro && video?.id === 'demoLearningVideo') {
      intro.textContent = DEMO_INTRO;
      const note = info.querySelector('.ntcu-course-small-note');
      if (note) note.textContent = '以上為展示影片介紹；正式研習課程請以後台發布的影片介紹與教材資訊為準。';
    }

    // The original app.js keeps control of the ended event, survey selection and focus.
    // Moving (not recreating) the existing section preserves that behavior.
    main.appendChild(end);
    end.classList.add('ntcu-end-status');
    const endLabel = end.querySelector('.kicker');
    if (endLabel) endLabel.textContent = '課程提醒';
    const survey = actions.querySelector('[data-player-survey]');
    const updateState = () => {
      const visible = !end.hidden;
      root.classList.toggle('ntcu-video-ended', visible);
      if (survey) {
        survey.classList.toggle('ntcu-action-next', visible);
        if (visible) survey.setAttribute('aria-describedby', 'videoSurveyAfterEndDescription');
        else survey.removeAttribute('aria-describedby');
      }
    };
    new MutationObserver(updateState).observe(end, { attributes: true, attributeFilter: ['hidden'] });
    updateState();
  }
  function scan() {
    const root = document.getElementById('coursePlayerDialog');
    if (!root || root.dataset.coursePresentationV3 === 'ready') return;
    adjust(root);
    // Wait for v2's mutation observer if it has not yet finished layout work.
    if (root.dataset.coursePresentationV3 !== 'ready') requestAnimationFrame(() => adjust(root));
  }
  function init() {
    new MutationObserver(scan).observe(document.body, { childList:true });
    scan();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init, {once:true});
  else init();
})();
