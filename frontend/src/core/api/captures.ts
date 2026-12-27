import { api } from './http'
import type { CaptureKind, QuickCapture } from '@/modules/capture/quickCaptureStorage'

export interface QuickCaptureDto {
  id: string
  kind: CaptureKind
  title: string
  body: string
  spaceKey: string | null
  createdAt: string
}

export const capturesApi = {
  list: () => api<QuickCaptureDto[]>('GET', '/me/captures'),
  add: (body: { kind: CaptureKind; title: string; body: string; spaceKey?: string | null }) =>
    api<{ item: QuickCaptureDto; merged: boolean }>('POST', '/me/captures', body),
  remove: (id: string) => api<void>('DELETE', `/me/captures/${id}`),
  merge: (captures: QuickCapture[]) =>
    api<{ merged: number }>('PUT', '/me/captures/merge', {
      captures: captures.map((c) => ({
        id: c.id,
        kind: c.kind,
        title: c.title,
        body: c.body,
        spaceKey: c.spaceKey,
        createdAt: c.createdAt,
      })),
    }),
}