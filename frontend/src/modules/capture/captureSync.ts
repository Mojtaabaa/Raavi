import { capturesApi, type QuickCaptureDto } from '@/core/api/captures'
import {
  addCapture,
  listCaptures,
  removeCapture,
  replaceAllCaptures,
  type AddCaptureResult,
  type QuickCapture,
} from './quickCaptureStorage'

const migratedKey = (tenantSlug: string | undefined, userId: string | undefined) =>
  tenantSlug && userId ? `raavi.capture.migrated.${tenantSlug}.${userId}` : null

function fromDto(d: QuickCaptureDto): QuickCapture {
  return {
    id: d.id,
    kind: d.kind,
    title: d.title,
    body: d.body,
    spaceKey: d.spaceKey,
    createdAt: d.createdAt,
  }
}

export type CaptureSyncResult = { items: QuickCapture[]; usedLocalFallback: boolean }

async function fetchFromServer(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<CaptureSyncResult> {
  const local = listCaptures(tenantSlug, userId)
  const mKey = migratedKey(tenantSlug, userId)
  try {
    if (mKey && typeof localStorage !== 'undefined' && !localStorage.getItem(mKey) && local.length > 0) {
      await capturesApi.merge(local)
      localStorage.setItem(mKey, new Date().toISOString())
    }
    const server = await capturesApi.list()
    const items = server.map(fromDto)
    replaceAllCaptures(tenantSlug, userId, items)
    return { items, usedLocalFallback: false }
  } catch {
    return { items: local, usedLocalFallback: true }
  }
}

export async function syncCaptures(
  tenantSlug: string | undefined,
  userId: string | undefined,
): Promise<CaptureSyncResult> {
  return fetchFromServer(tenantSlug, userId)
}

export async function addCaptureRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  input: Omit<QuickCapture, 'id' | 'createdAt'>,
): Promise<AddCaptureResult> {
  try {
    const res = await capturesApi.add({
      kind: input.kind,
      title: input.title,
      body: input.body,
      spaceKey: input.spaceKey,
    })
    const { items: list } = await fetchFromServer(tenantSlug, userId)
    const item = list.find((c) => c.id === res.item.id) ?? fromDto(res.item)
    return { item, merged: res.merged }
  } catch {
    return addCapture(tenantSlug, userId, input)
  }
}

export async function removeCaptureRemote(
  tenantSlug: string | undefined,
  userId: string | undefined,
  id: string,
) {
  try {
    await capturesApi.remove(id)
  } catch {
    /* local fallback */
  }
  removeCapture(tenantSlug, userId, id)
}