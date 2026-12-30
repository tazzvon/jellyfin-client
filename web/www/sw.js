const CACHE='tazzfin-web-v8';
const ASSETS=['/TazzfinWeb/','/TazzfinWeb/app.js','/TazzfinWeb/app.css','/TazzfinWeb/hls.min.js','/TazzfinWeb/mpegts.min.js','/TazzfinWeb/manifest.webmanifest','/TazzfinWeb/logo.png','/TazzfinWeb/frog.png','/TazzfinWeb/icon-192.png','/TazzfinWeb/icon-512.png','/TazzfinWeb/bg/teal.png'];
self.addEventListener('install',e=>{e.waitUntil(caches.open(CACHE).then(c=>c.addAll(ASSETS)).then(()=>self.skipWaiting()))});
self.addEventListener('activate',e=>{e.waitUntil(caches.keys().then(ks=>Promise.all(ks.filter(k=>k!==CACHE).map(k=>caches.delete(k)))).then(()=>self.clients.claim()))});
self.addEventListener('fetch',e=>{const u=new URL(e.request.url);if(e.request.method!=='GET'||u.origin!==location.origin)return;
  if(u.pathname.startsWith('/TazzfinWeb/')&&!u.pathname.startsWith('/TazzfinWeb/bg/')){
    if(e.request.mode==='navigate'){e.respondWith(fetch(e.request).then(r=>{const c=r.clone();caches.open(CACHE).then(k=>k.put('/TazzfinWeb/',c));return r}).catch(()=>caches.match('/TazzfinWeb/')))}
    else e.respondWith(fetch(e.request).then(r=>{if(r&&r.ok){const c=r.clone();caches.open(CACHE).then(k=>k.put(e.request,c))}return r}).catch(()=>caches.match(e.request)))
  }});
