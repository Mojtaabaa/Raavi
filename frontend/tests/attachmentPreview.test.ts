import { describe, expect, it } from 'vitest'
import { attachmentPreviewKind } from '@/core/media/attachmentPreview'

describe('attachmentPreviewKind', () => {
  it('classifies common media types', () => {
    expect(attachmentPreviewKind('image/png', 'a.bin')).toBe('image')
    expect(attachmentPreviewKind('image/svg+xml', 'x.svg')).toBe('svg')
    expect(attachmentPreviewKind('application/pdf', 'x.pdf')).toBe('pdf')
    expect(attachmentPreviewKind('audio/mpeg', 'x.mp3')).toBe('audio')
    expect(attachmentPreviewKind('video/mp4', 'x.mp4')).toBe('video')
    expect(attachmentPreviewKind('text/plain', 'x.bin')).toBe('text')
    expect(attachmentPreviewKind('application/json', 'x.bin')).toBe('text')
  })

  it('falls back to file extension when type is octet-stream', () => {
    expect(attachmentPreviewKind('application/octet-stream', 'notes.txt')).toBe('text')
    expect(attachmentPreviewKind('application/octet-stream', 'clip.mp4')).toBe('video')
    expect(attachmentPreviewKind('application/octet-stream', 'archive.zip')).toBeNull()
    expect(
      attachmentPreviewKind(
        'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
        'x.bin',
      ),
    ).toBe('office')
    expect(attachmentPreviewKind('application/octet-stream', 'report.xlsx')).toBe('office')
  })
})