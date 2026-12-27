// Läuft im Seitenkontext von music.apple.com: liest über MusicKit den Bewertungsstatus und setzt Favorit (1) / Weniger vorschlagen (-1).
// Der Status wird nur aus Apples Antwort übernommen (nach dem Setzen wird nachgelesen).
(() => {
  let cache = { key: null, state: 'none', checked: 0 };
  const mk = () => (window.MusicKit && MusicKit.getInstance) ? MusicKit.getInstance() : null;
  function item() {
    const m = mk(); const it = m && m.nowPlayingItem; if (!it) return null;
    const cat = it.attributes && it.attributes.playParams && it.attributes.playParams.catalogId;
    const id = cat || it.id; if (!id) return null;
    const lib = !cat && String(id).startsWith('i.');
    let kind = String(it.type || 'songs').replace('library-', '');
    if (!kind.endsWith('s')) kind += 's'; // song -> songs, musicVideo -> musicVideos
    if (kind === 'musicVideos') kind = 'music-videos';
    return { path: `/v1/me/ratings/${lib ? 'library-' : ''}${kind}/${id}`, key: String(id), title: it.title || it.attributes?.name || '' };
  }
  async function readRating(path) {
    try {
      const r = await mk().api.music(path);
      const v = r && r.data && r.data.data && r.data.data[0] && r.data.data[0].attributes && r.data.data[0].attributes.value;
      return v === 1 ? 'like' : v === -1 ? 'dislike' : 'none';
    } catch { return 'none'; }
  }
  async function refresh(force) {
    const i = item(); if (!i) return;
    if (!force && cache.key === i.key && Date.now() - cache.checked < 15000) return;
    cache.key = i.key; cache.checked = Date.now();
    cache.state = await readRating(i.path);
  }
  // Kurzer Hinweis unten rechts im Tab (blockiert keine Klicks)
  function toast(text, color) {
    try {
      let el = document.getElementById('ipl-toast');
      if (!el) {
        el = document.createElement('div'); el.id = 'ipl-toast';
        el.style.cssText = 'position:fixed;right:24px;bottom:96px;z-index:2147483647;pointer-events:none;padding:10px 16px;border-radius:10px;' +
          'background:rgba(20,20,20,.92);color:#fff;font:600 14px -apple-system,system-ui,sans-serif;box-shadow:0 4px 18px rgba(0,0,0,.35);' +
          'opacity:0;transition:opacity .25s ease;border-left:4px solid #4ade80';
        document.documentElement.appendChild(el);
      }
      el.textContent = text; el.style.borderLeftColor = color; el.style.opacity = '1';
      clearTimeout(el._t); el._t = setTimeout(() => { el.style.opacity = '0'; }, 3000);
    } catch { }
  }
  async function rate(cmd) {
    const i = item(); if (!i) return;
    const value = cmd === 'like' ? 1 : -1;
    try {
      // MusicKit v3: Optionen direkt als { method, headers, body }
      await mk().api.music(i.path, {}, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ type: 'rating', attributes: { value } }) });
    } catch { }
    cache.key = i.key; cache.checked = Date.now();
    cache.state = await readRating(i.path); // nur bestätigten Status anzeigen
    if (cache.state === cmd) toast(cmd === 'like' ? `★ Als Favorit gespeichert: ${i.title}` : `Weniger vorschlagen gespeichert: ${i.title}`, cmd === 'like' ? '#4ade80' : '#f87171');
    else toast('Bewertung nicht übernommen – bitte nochmal tippen', '#fbbf24');
  }
  window.addEventListener('message', e => {
    if (e.source !== window || !e.data) return;
    if (e.data.__ipl === 'poll') {
      const m = mk(); const i = item();
      const playing = !!(m && m.isPlaying && i);
      if (i) refresh(false);
      window.postMessage({ __ipl: 'state', state: { site: 'applemusic', playing, state: i && cache.key === i.key ? cache.state : 'none', canDislike: true, title: i ? i.title : '' } }, location.origin);
    } else if (e.data.__ipl === 'cmd') rate(e.data.cmd);
  });
})();
