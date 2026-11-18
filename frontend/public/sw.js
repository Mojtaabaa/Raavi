// Raavi service worker: offline shell caching + Web Push notifications.
const CACHE = 'raavi-shell-v1'

// App-shell assets to pre-cache on install. Vite hashes most assets, but the
// entry point and manifest are stable. Everything else uses a stale-while-
// revalidate strategy so pages stay readable when offline.
const PRECACHE = ['/', '/site.webmanifest', '/favicon.svg']

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE).then((c) => c.addAll(PRECACHE)).then(() => self.skipWaiting())
  )
})

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((k) => k !== CACHE).map((k) => caches.delete(k)))
    ).then(() => self.clients.claim())
  )
})

self.addEventListener('fetch', (event) => {
  const { request } = event
  const url = new URL(request.url)

  // Only intercept same-origin GET requests (not API calls under /api/).
  if (request.method !== 'GET' || url.pathname.startsWith('/api/')) return

  event.respondWith(
    caches.match(request).then((cached) => {
      const networkFetch = fetch(request).then((response) => {
        if (response.ok && !url.pathname.startsWith('/api/')) {
          const clone = response.clone()
          caches.open(CACHE).then((c) => c.put(request, clone))
        }
        return response
      })
      // Stale-while-revalidate: return cached immediately, update in background.
      return cached ?? networkFetch
    })
  )
})

// ── Web Push ─────────────────────────────────────────────────────────────────
self.addEventListener('push', (event) => {
  if (!event.data) return
  let payload
  try { payload = event.data.json() } catch { payload = { title: 'Raavi', body: event.data.text(), url: '/' } }

  const title = payload.title || 'Raavi'
  const options = {
    body: payload.body || '',
    icon: payload.icon || '/favicon.svg',
    badge: '/favicon.svg',
    data: { url: payload.url || '/' },
  }
  event.waitUntil(self.registration.showNotification(title, options))
})

self.addEventListener('notificationclick', (event) => {
  event.notification.close()
  const url = event.notification.data?.url || '/'
  event.waitUntil(
    clients.matchAll({ type: 'window', includeUncontrolled: true }).then((windowClients) => {
      for (const client of windowClients) {
        if (client.url.includes(self.location.origin) && 'focus' in client) {
          client.navigate(url)
          return client.focus()
        }
      }
      if (clients.openWindow) return clients.openWindow(url)
    })
  )
})
