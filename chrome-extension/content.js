// InfoPanel Like Bridge – meldet jede Sekunde den Like-Status des spielenden Tabs und führt Like/Dislike aus.
(() => {
  const host = location.hostname;
  let lastDone = 0;

  // ---------- YouTube ----------
  function ytButtons() {
    const like = document.querySelector('#top-level-buttons-computed like-button-view-model button, segmented-like-dislike-button-view-model like-button-view-model button, ytd-watch-metadata like-button-view-model button, #segmented-like-button button');
    const dislike = document.querySelector('#top-level-buttons-computed dislike-button-view-model button, segmented-like-dislike-button-view-model dislike-button-view-model button, ytd-watch-metadata dislike-button-view-model button, #segmented-dislike-button button');
    return { like, dislike };
  }
  function ytState() {
    const v = document.querySelector('video.html5-main-video');
    const playing = !!v && !v.paused && !v.ended && location.pathname.startsWith('/watch');
    const { like, dislike } = ytButtons();
    if (!like) return { playing: false };
    const state = like.getAttribute('aria-pressed') === 'true' ? 'like' : (dislike && dislike.getAttribute('aria-pressed') === 'true') ? 'dislike' : 'none';
    if (!location.pathname.startsWith('/watch')) return { playing: false };
    const h = document.querySelector('ytd-watch-metadata h1');
    const title = (h && h.textContent.trim()) || document.title.replace(/^\(\d+\)\s*/, '').replace(/ - YouTube$/, '');
    return { site: 'youtube', playing, state, canDislike: !!dislike, title };
  }
  function ytDo(cmd) {
    const b = ytButtons()[cmd];
    if (b && b.getAttribute('aria-pressed') !== 'true') b.click();
  }

  // ---------- YouTube Music ----------
  function ytmRenderer() { return document.querySelector('ytmusic-player-bar ytmusic-like-button-renderer'); }
  function ytmState() {
    const v = document.querySelector('video');
    const r = ytmRenderer();
    const playing = !!v && !v.paused && !v.ended;
    if (!r) return { playing: false };
    const ls = (r.getAttribute('like-status') || '').toUpperCase();
    return { site: 'ytmusic', playing, state: ls === 'LIKE' ? 'like' : ls === 'DISLIKE' ? 'dislike' : 'none', canDislike: true, title: (document.querySelector('ytmusic-player-bar .title') || {}).textContent?.trim() || document.title.replace(/ - YouTube Music$/, '') };
  }
  function ytmDo(cmd) {
    const r = ytmRenderer(); if (!r) return;
    const want = cmd === 'like' ? 'LIKE' : 'DISLIKE';
    if ((r.getAttribute('like-status') || '').toUpperCase() === want) return;
    const b = r.querySelector(cmd === 'like' ? '#button-shape-like button, .like button, button[aria-label*="like" i]:not([aria-label*="dislike" i])' : '#button-shape-dislike button, .dislike button, button[aria-label*="dislike" i]');
    if (b) b.click();
  }

  // ---------- Apple Music (über apple-main.js im Seitenkontext, MusicKit) ----------
  let appleState = { playing: false };
  window.addEventListener('message', e => {
    if (e.source === window && e.data && e.data.__ipl === 'state') appleState = e.data.state || { playing: false };
  });
  function appleDo(cmd) { window.postMessage({ __ipl: 'cmd', cmd }, location.origin); }

  function getState() {
    if (host === 'www.youtube.com') return ytState();
    if (host === 'music.youtube.com') return ytmState();
    if (host === 'music.apple.com') { window.postMessage({ __ipl: 'poll' }, location.origin); return appleState; }
    return { playing: false };
  }
  function doCmd(cmd) {
    if (cmd !== 'like' && cmd !== 'dislike') return;
    if (host === 'www.youtube.com') ytDo(cmd);
    else if (host === 'music.youtube.com') ytmDo(cmd);
    else if (host === 'music.apple.com') appleDo(cmd);
  }

  setInterval(() => {
    let st;
    try { st = getState(); } catch { st = { playing: false }; }
    if (!st || !st.title) return; // Tabs mit Titel melden sich; pausierte zaehlen nur, wenn der Titel zur Wiedergabe passt
    st.done = lastDone;
    try {
      chrome.runtime.sendMessage(st, resp => {
        void chrome.runtime.lastError;
        if (resp && resp.cmd && resp.id && resp.id !== lastDone) { lastDone = resp.id; doCmd(resp.cmd); }
      });
    } catch { /* Erweiterung neu geladen */ }
  }, 1000);
})();
