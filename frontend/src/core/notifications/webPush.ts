import { wikiApi } from '@/core/api/wiki'

let swRegistration: ServiceWorkerRegistration | null = null

export async function initServiceWorker(): Promise<void> {
  if (!('serviceWorker' in navigator) || !('PushManager' in window)) return
  try {
    swRegistration = await navigator.serviceWorker.register('/sw.js', { scope: '/' })
  } catch {
    // service worker unavailable — push stays off
  }
}

export async function subscribePush(): Promise<boolean> {
  if (!swRegistration) return false
  if (Notification.permission === 'denied') return false

  try {
    const { publicKey } = await wikiApi.pushKey()
    if (!publicKey) return false

    const perm = await Notification.requestPermission()
    if (perm !== 'granted') return false

    const sub = await swRegistration.pushManager.subscribe({
      userVisibleOnly: true,
      applicationServerKey: urlBase64ToUint8Array(publicKey),
    })

    const json = sub.toJSON()
    await wikiApi.pushSubscribe({
      endpoint: json.endpoint!,
      p256dh: json.keys!.p256dh ?? '',
      auth: json.keys!.auth ?? '',
    })
    return true
  } catch {
    return false
  }
}

export async function unsubscribePush(): Promise<void> {
  if (!swRegistration) return
  const sub = await swRegistration.pushManager.getSubscription()
  if (!sub) return
  const endpoint = sub.endpoint
  await sub.unsubscribe()
  try { await wikiApi.pushUnsubscribe({ endpoint }) } catch { /* best-effort */ }
}

export async function isPushSubscribed(): Promise<boolean> {
  if (!swRegistration) return false
  const sub = await swRegistration.pushManager.getSubscription()
  return sub !== null
}

function urlBase64ToUint8Array(base64String: string): Uint8Array<ArrayBuffer> {
  const padding = '='.repeat((4 - (base64String.length % 4)) % 4)
  const base64 = (base64String + padding).replace(/-/g, '+').replace(/_/g, '/')
  const raw = atob(base64)
  const bytes = new Uint8Array(raw.length)
  for (let i = 0; i < raw.length; i++) bytes[i] = raw.charCodeAt(i)
  return bytes as unknown as Uint8Array<ArrayBuffer>
}
