// A new version waits for open tabs to close. Never precache or evict user-selected databases.
const paths = __ASSETS__
const scope = self.registration.scope
const namespace = 'railwayatlas:' + scope + ':'
const current = namespace + '__VERSION__'
const files = new Set(paths.map(path => new URL(path,scope).href))
self.addEventListener('install', event => {
  event.waitUntil(caches.open(current).then(cache => cache.addAll(
    [...files].map(url => new Request(url,{cache:'reload'}))
  )))
})
self.addEventListener('activate', event => {
  event.waitUntil((async () => {
    for (const key of await caches.keys()) {
      if (key.startsWith(namespace) && key !== current) await caches.delete(key)
    }
    await self.clients.claim()
  })())
})
self.addEventListener('fetch', event => {
  const r = event.request
  if (r.method !== 'GET' || !r.url.startsWith(scope) || r.cache === 'no-store') return
  const url = new URL(r.url)
  url.search = ''
  if (url.href === scope) url.pathname += 'index.html'
  if (!files.has(url.href)) return
  event.respondWith(caches.open(current).then(async cache => (await cache.match(url.href)) || fetch(r)))
})
