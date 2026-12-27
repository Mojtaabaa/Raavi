export type AttachmentPreviewKind = 'image' | 'svg' | 'pdf' | 'audio' | 'video' | 'text' | 'office' | null

const TEXT_EXTENSIONS = new Set([
  '.txt',
  '.log',
  '.ini',
  '.cfg',
  '.md',
  '.markdown',
  '.csv',
  '.json',
  '.xml',
  '.xsl',
  '.sql',
  '.cs',
  '.py',
  '.js',
  '.ts',
])

const AUDIO_EXTENSIONS = new Set(['.mp3', '.wav', '.ogg', '.oga', '.m4a'])
const VIDEO_EXTENSIONS = new Set(['.webm', '.mp4', '.m4v', '.mov'])
const OFFICE_EXTENSIONS = new Set(['.docx', '.xlsx', '.pptx'])

const OFFICE_MEDIA = new Set([
  'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
  'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
  'application/vnd.openxmlformats-officedocument.presentationml.presentation',
])

function isLikelyTextFile(fileName: string): boolean {
  return TEXT_EXTENSIONS.has(ext(fileName))
}

function ext(fileName: string): string {
  const i = fileName.lastIndexOf('.')
  if (i < 0) return ''
  return fileName.slice(i).toLowerCase()
}

/** How to preview a stored attachment in the UI (preview URL is same-origin, authenticated). */
export function attachmentPreviewKind(mediaType: string, fileName: string): AttachmentPreviewKind {
  const mt = (mediaType || '').toLowerCase()
  if (mt === 'image/svg+xml') return 'svg'
  if (mt.startsWith('image/')) return 'image'
  if (mt === 'application/pdf') return 'pdf'
  if (mt.startsWith('audio/')) return 'audio'
  if (isTextMediaType(mt)) return 'text'
  if (mt.startsWith('video/') && !isLikelyTextFile(fileName)) return 'video'
  if (OFFICE_MEDIA.has(mt)) return 'office'

  const e = ext(fileName)
  if (OFFICE_EXTENSIONS.has(e)) return 'office'
  if (e === '.svg') return 'svg'
  if (e === '.pdf') return 'pdf'
  if (AUDIO_EXTENSIONS.has(e)) return 'audio'
  if (VIDEO_EXTENSIONS.has(e)) return 'video'
  if (TEXT_EXTENSIONS.has(e)) return 'text'
  return null
}

export function isTextMediaType(mediaType: string): boolean {
  const mt = mediaType.toLowerCase()
  if (mt.startsWith('text/')) return true
  return mt === 'application/json' || mt === 'application/xml'
}

export const attachmentTextPreviewMaxBytes = 256_000