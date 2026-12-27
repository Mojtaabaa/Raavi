/** Client-side mirror of server <see cref="Raavi.Wiki.Editor.EmbedMedia"/> for editor previews. */

const YOUTUBE = /^[a-zA-Z0-9_-]{6,15}$/
const VIMEO = /^[0-9]{5,12}$/
const LATLON = /^-?\d+(\.\d+)?,-?\d+(\.\d+)?(,-?\d+(\.\d+)?)?$/

export function buildEmbedSrc(provider: string, reference: string): string | null {
  const p = (provider ?? '').trim().toLowerCase()
  const r = (reference ?? '').trim()
  if (!r || r.length > 500) return null
  switch (p) {
    case 'youtube':
      return YOUTUBE.test(r) ? `https://www.youtube-nocookie.com/embed/${r}` : null
    case 'vimeo':
      return VIMEO.test(r) ? `https://player.vimeo.com/video/${r}` : null
    case 'openstreetmap':
      return LATLON.test(r) ? buildOsm(r) : null
    case 'googlemaps':
      return r.toLowerCase().startsWith('https://www.google.com/maps/embed') ? r : null
    default:
      return null
  }
}

function buildOsm(reference: string): string {
  const parts = reference.split(',').map((x) => x.trim())
  const lat = Number.parseFloat(parts[0] ?? '')
  const lon = Number.parseFloat(parts[1] ?? '')
  if (!Number.isFinite(lat) || !Number.isFinite(lon)) return ''
  const delta = parts.length > 2 && Number.isFinite(Number.parseFloat(parts[2] ?? '')) ? Number.parseFloat(parts[2]!) : 0.05
  const minLon = lon - delta
  const maxLon = lon + delta
  const minLat = lat - delta
  const maxLat = lat + delta
  return `https://www.openstreetmap.org/export/embed.html?bbox=${minLon.toFixed(5)}%2C${minLat.toFixed(5)}%2C${maxLon.toFixed(5)}%2C${maxLat.toFixed(5)}&layer=mapnik&marker=${lat.toFixed(5)}%2C${lon.toFixed(5)}`
}