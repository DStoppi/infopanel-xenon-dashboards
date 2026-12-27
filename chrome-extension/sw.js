// Leitet den Status des Tabs an das InfoPanel-Plugin weiter (nur lokal) und gibt dessen Befehl zurück.
chrome.runtime.onMessage.addListener((msg, sender, sendResponse) => {
  fetch('http://127.0.0.1:52817/status', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(msg) })
    .then(r => r.json()).then(sendResponse).catch(() => sendResponse(null));
  return true;
});
