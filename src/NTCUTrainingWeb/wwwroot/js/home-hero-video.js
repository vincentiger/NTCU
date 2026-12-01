function showPlatformTechnology(trigger) {
  let dialog = document.getElementById('platformTechnologyDialog');
  if (!dialog) {
    dialog = document.createElement('dialog');
    dialog.id = 'platformTechnologyDialog';
    dialog.setAttribute('aria-labelledby', 'platformTechnologyTitle');
    dialog.innerHTML = '<header class="platform-technology-toolbar"><h2 id="platformTechnologyTitle">平台製作方式與技術架構</h2><button type="button" data-close-technology autofocus>關閉 ×</button></header><iframe title="前後台製作方式與六層技術架構" src="information/platform-technology.html"></iframe>';
    document.body.appendChild(dialog);
    dialog.querySelector('[data-close-technology]').addEventListener('click', () => dialog.close());
    dialog.addEventListener('close', () => {
      if (dialog.returnFocus?.isConnected) dialog.returnFocus.focus();
    });
  }
  dialog.returnFocus = trigger;
  if (!dialog.open) dialog.showModal();
}
document.addEventListener('click', async event => {
  const button = event.target.closest('[data-hero-sound]');
  if (!button) return;
  const video = document.getElementById('homeHeroVideo');
  if (!video) return;
  const update = (playing, label) => {
    button.dataset.playing = String(playing);
    button.setAttribute('aria-label', label);
    button.title = label;
  };
  if (!video.dataset.controlsBound) {
    video.dataset.controlsBound = 'true';
    video.addEventListener('play', () => update(true, '暫停背景影片'));
    video.addEventListener('pause', () => update(false, '播放背景影片（含聲音）'));
    video.addEventListener('error', () => update(false, '影片無法載入，點此重試'));
    video.addEventListener('ended', () => {
      update(false, '重新播放背景影片（含聲音）');

    });
  }
  if (!video.paused) { video.pause(); return; }
  button.disabled = true;
  try {
    if (video.error) video.load();
    video.muted = false;
    video.volume = 1;
    await video.play();
  } catch {
    update(false, '影片未能播放，點此重試');
  } finally { button.disabled = false; }
});

document.addEventListener("click", event => {
  const link = event.target.closest("[data-platform-technology]");
  if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
  event.preventDefault();
  document.getElementById("homeHeroVideo")?.pause();
  showPlatformTechnology(link);
});
