/* NTCU floating website assistant — standalone UI; respects existing ASP.NET Core authentication. */
(() => {
  'use strict';
  const prefix = 'ntcu-floating-assistant';
  if (document.getElementById(prefix)) return;
  const common = [
    { title: '選課與課程', icon: '📅', questions: ['如何選課？', '我的課程在哪裡查看？', '如何查看開放選修的課程？'] },
    { title: '學習與測驗', icon: '📚', questions: ['有效觀看時數怎麼計算？', '線上測驗可以重考嗎？', '如何取得研習證明？'] },
    { title: '教材與操作', icon: '🔍', questions: ['教材在哪裡下載？', '忘記密碼怎麼辦？', '如何修改個人資料？'] }
  ];
  const root = document.createElement('section');
  root.id = prefix;
  root.className = 'ntcu-fa';
  root.setAttribute('aria-label', 'AI 助理');
  root.innerHTML = `
    <button class="ntcu-fa-launch" type="button" aria-label="開啟 AI 助理" aria-expanded="false" aria-controls="ntcu-fa-dialog" title="AI 助理">
      <img src="/images/ai-secretary-smile.gif?v=20261120-1" width="56" height="56" alt="" loading="eager" decoding="async" />
      <span class="ntcu-fa-launch-label" aria-hidden="true">AI 助理</span>
    </button>
    <div id="ntcu-fa-dialog" class="ntcu-fa-dialog" role="dialog" aria-modal="false" aria-labelledby="ntcu-fa-title" hidden>
      <div class="ntcu-fa-header">
        <img src="/images/ai-secretary-smile.gif?v=20261120-1" width="40" height="40" alt="" />
        <div class="ntcu-fa-heading"><strong id="ntcu-fa-title">原教研習 AI 助理</strong><small>網站操作、課程與教材搜尋</small><small class="ntcu-fa-voice-status" role="status">配音：曉臻</small></div>
        <button type="button" class="ntcu-fa-voice" aria-label="關閉歡迎語音" aria-pressed="true">語音開</button>
        <button type="button" class="ntcu-fa-close" aria-label="關閉 AI 助理" title="關閉">×</button>
      </div>
      <div class="ntcu-fa-chat" id="ntcu-fa-chat" role="log" aria-live="polite" aria-relevant="additions" aria-label="AI 助理對話紀錄">
        <div class="ntcu-fa-message ntcu-fa-answer"><strong>網站助理</strong><p>您好！可以詢問選課、影片觀看、測驗、研習證明或教材搜尋。回答會盡量附上網站資料來源。</p></div>
      </div>
      <section class="ntcu-fa-shortcuts" aria-label="常見問題">
        <div class="ntcu-fa-shortcuts-title">常見問題，點選即可提問</div>
        <div class="ntcu-fa-categories" role="group" aria-label="問題分類"></div>
        <div class="ntcu-fa-prompts"></div>
      </section>
      <form class="ntcu-fa-form">
        <label for="ntcu-fa-question">請輸入想詢問的問題</label>
        <div class="ntcu-fa-compose"><textarea id="ntcu-fa-question" name="question" rows="2" maxlength="300" required placeholder="例如：如何取得研習證明？"></textarea><button type="submit" class="ntcu-fa-send">送出</button></div>
        <small class="ntcu-fa-note">請勿輸入身分證字號、密碼或其他敏感個資。回答依網站可檢索資料提供。</small>
      </form>
    </div>`;
  if (!document.body) { document.addEventListener('DOMContentLoaded', () => document.body.appendChild(root), { once: true }); }
  else { document.body.appendChild(root); }
  const $ = s => root.querySelector(s);
  const launch = $('.ntcu-fa-launch'), dlg = $('.ntcu-fa-dialog'), closeBtn = $('.ntcu-fa-close');
  const chat = $('.ntcu-fa-chat'), input = $('.ntcu-fa-form textarea'), form = $('.ntcu-fa-form');
  const categories = $('.ntcu-fa-categories'), prompts = $('.ntcu-fa-prompts');
  let selected = 0, busy = false;
  let lastFocus = null;
  const voiceButton = $('.ntcu-fa-voice');
  const speech = window.speechSynthesis;
  const canSpeak = !!speech && typeof window.SpeechSynthesisUtterance === 'function';
  function selectedVoice() {
    if (!canSpeak) return null;
    const voices = speech.getVoices();
    return voices.find(v => /HsiaoChen|曉臻|晓臻/i.test(`${v.name || ''} ${v.voiceURI || ''}`) && /^zh[-_]TW$/i.test(v.lang))
      || voices.find(v => /Yating|雅婷/i.test(v.name) && /^zh[-_]TW$/i.test(v.lang))
      || voices.find(v => /^zh[-_]TW$/i.test(v.lang))
      || voices.find(v => /^zh/i.test(v.lang)) || null;
  }
  function updateVoiceStatus() {
    const voice = selectedVoice();
    $('.ntcu-fa-voice-status').textContent = !canSpeak ? '此瀏覽器不支援語音' :
      voice ? (/HsiaoChen|曉臻|晓臻/i.test(`${voice.name} ${voice.voiceURI}`) ? `配音：${voice.name}` : `曉臻未提供，目前配音：${voice.name}`) : '尚未取得中文語音，請稍後再次點擊小助理';
  }
  if (canSpeak) speech.addEventListener('voiceschanged', updateVoiceStatus);
  updateVoiceStatus();
  let voiceEnabled = canSpeak, utterance = null, lastGreeting = -Infinity, speechTimer;
  const greeting = '您好！我是原教研習 AI 小助理，很高興為您服務。可以詢問選課、影片學習、測驗或研習證明喔！';
  function finishSpeech(current) {
    if (utterance !== current) return;
    clearTimeout(speechTimer);
    utterance = null;
    launch.classList.remove('is-speaking');
  }
  function stopSpeech() {
    if (!utterance) return;
    const current = utterance;
    finishSpeech(current);
    speech.cancel();
  }
  function speakGreeting() {
    if (!voiceEnabled || utterance || document.hidden || Date.now() - lastGreeting < 30000) return;
    const preferred = selectedVoice();
    updateVoiceStatus();
    if (!preferred) return;
    const current = new window.SpeechSynthesisUtterance(greeting);
    current.lang = preferred ? preferred.lang : 'zh-TW';
    current.rate = 0.95;
    if (preferred) current.voice = preferred;
    utterance = current;
    current.onstart = () => {
      if (utterance !== current) return;
      lastGreeting = Date.now();
      launch.classList.add('is-speaking');
      launch.title = 'AI 小助理正在說話；可在對話框關閉語音';
    };
    current.onend = () => { finishSpeech(current); launch.title = '移入小助理聆聽歡迎語音，點擊開啟對話'; };
    current.onerror = () => {
      if (utterance !== current) return;
      finishSpeech(current);
      lastGreeting = -Infinity;
      launch.title = '請點擊小助理啟用歡迎語音';
      $('.ntcu-fa-voice-status').textContent = '語音未播放，請重新開啟語音，並確認瀏覽器音效未靜音';
    };
    // Release a blocked hover attempt so an explicit click can retry.
    speechTimer = setTimeout(() => {
      if (utterance === current) { stopSpeech(); launch.title = '請點擊小助理啟用歡迎語音'; }
    }, 20000);
    try { speech.speak(current); } catch { finishSpeech(current); }
  }
  if (!canSpeak) {
    voiceButton.disabled = true;
    voiceButton.textContent = '無語音';
    voiceButton.setAttribute('aria-pressed', 'false');
    voiceButton.setAttribute('aria-label', '此瀏覽器不支援語音');
  }
  voiceButton.addEventListener('click', () => {
    voiceEnabled = !voiceEnabled;
    voiceButton.textContent = voiceEnabled ? '語音開' : '語音關';
    voiceButton.setAttribute('aria-pressed', String(voiceEnabled));
    voiceButton.setAttribute('aria-label', voiceEnabled ? '關閉歡迎語音' : '開啟歡迎語音');
    if (voiceEnabled) { lastGreeting = -Infinity; speakGreeting(); } else stopSpeech();
  });
  launch.addEventListener('mouseenter', speakGreeting);
  window.addEventListener('pagehide', stopSpeech);
  document.addEventListener('visibilitychange', () => { if (document.hidden) stopSpeech(); });

  function setOpen(on) {
    dlg.hidden = !on;
    launch.setAttribute('aria-expanded', String(on));
    launch.setAttribute('aria-label', on ? 'AI 助理已展開' : '開啟 AI 助理');
    if (on) {
      lastFocus = document.activeElement;
      closeBtn.focus();
    } else {
      stopSpeech();
      (lastFocus && lastFocus.isConnected ? lastFocus : launch).focus();
    }
  }
  launch.addEventListener('click', () => {
    const opening = dlg.hidden;
    setOpen(opening);
    if (opening) {
      if (utterance && !speech.speaking) stopSpeech();
      speakGreeting();
    }
  });
  closeBtn.addEventListener('click', () => setOpen(false));
  root.addEventListener('keydown', (e) => {
    if (dlg.hidden) return;
    if (e.key === 'Escape') { e.preventDefault(); setOpen(false); return; }
    if (e.key === 'Tab' && window.matchMedia('(max-width: 600px)').matches) {
      const focusables = Array.from(dlg.querySelectorAll('button:not([disabled]),textarea:not([disabled]),a[href]')).filter(el => el.getClientRects().length);
      if (!focusables.length) return;
      const first = focusables[0], last = focusables[focusables.length - 1];
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    }
  });
  function renderSuggestions() {
    categories.replaceChildren(); prompts.replaceChildren();
    common.forEach((group, i) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.textContent = `${group.icon} ${group.title}`;
      btn.className = 'ntcu-fa-category';
      btn.setAttribute('aria-pressed', String(i === selected));
      btn.addEventListener('click', () => { selected = i; renderSuggestions(); });
      categories.appendChild(btn);
    });
    common[selected].questions.forEach(question => {
      const btn = document.createElement('button');
      btn.type = 'button'; btn.className = 'ntcu-fa-prompt';
      btn.textContent = question;
      btn.addEventListener('click', () => ask(question));
      prompts.appendChild(btn);
    });
  }
  renderSuggestions();

  function addMessage(who, message, sources = []) {
    const item = document.createElement('article');
    item.className = 'ntcu-fa-message ' + (who === 'user' ? 'ntcu-fa-user' : 'ntcu-fa-answer');
    const head = document.createElement('strong'); head.textContent = who === 'user' ? '我的問題' : '網站助理';
    const p = document.createElement('p'); p.textContent = message;
    item.append(head, p);
    if (sources.length) {
      const list = document.createElement('ul'); list.className = 'ntcu-fa-sources';
      const label = document.createElement('b'); label.textContent = '資料來源';
      item.append(label);
      sources.forEach(source => {
        if (!source || typeof source.url !== 'string' || !source.url.startsWith('/') || source.url.startsWith('//')) return;
        const li = document.createElement('li'), a = document.createElement('a');
        a.href = source.url; a.textContent = String(source.title || '網站資料');
        li.appendChild(a); list.appendChild(li);
      });
      item.append(list);
    }
    chat.appendChild(item);
    chat.scrollTop = chat.scrollHeight;
  }
  async function ask(question) {
    const q = question.trim();
    if (!q || busy) return;
    busy = true;
    input.value = '';
    $('.ntcu-fa-send').disabled = true;
    addMessage('user', q);
    try {
      // A valid anti-forgery token is required by the existing ASP.NET Core API.
      const sessionRes = await fetch('/api/session', { credentials: 'same-origin' });
      if (!sessionRes.ok) throw new Error('無法取得網站驗證資訊');
      const session = await sessionRes.json();
      const response = await fetch('/api/assistant/ask', {
        method: 'POST', credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': session.csrf || '' },
        body: JSON.stringify({ question: q })
      });
      if (response.status === 404) throw new Error('網站尚未安裝 AI 助理查詢 API');
      let data; try { data = await response.json(); } catch { throw new Error('伺服器回應格式異常'); }
      if (!response.ok) throw new Error(data.error || data.title || `查詢失敗（${response.status}）`);
      addMessage('assistant', String(data.answer || '目前找不到相關資料。'), Array.isArray(data.sources) ? data.sources : []);
    } catch (err) {
      addMessage('assistant', `${err.message}。請改用網站「常見問答」或聯絡管理單位。`);
    } finally {
      busy = false;
      $('.ntcu-fa-send').disabled = false;
      input.focus();
    }
  }
  form.addEventListener('submit', event => { event.preventDefault(); ask(input.value); });
})();





