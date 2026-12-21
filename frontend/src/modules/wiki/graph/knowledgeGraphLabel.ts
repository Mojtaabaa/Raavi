/** Truncate long titles for the SVG canvas (list below keeps full text). */
export function truncateGraphLabel(title: string, maxChars = 26): string {
  const trimmed = title.trim()
  if (trimmed.length <= maxChars) return trimmed
  return `${trimmed.slice(0, Math.max(1, maxChars - 1)).trimEnd()}…`
}

/** Rough half-width in px for layout repulsion (Latin + Persian mixed). */
export function estimateLabelHalfWidth(title: string, maxChars = 26): number {
  const shown = truncateGraphLabel(title, maxChars)
  const wide = [...shown].filter((ch) => ch.charCodeAt(0) > 0x5ff).length
  const narrow = shown.length - wide
  return narrow * 4.2 + wide * 7.5 + 8
}

export type GraphLabelPlacement = {
  x: number
  y: number
  textAnchor: 'start' | 'middle' | 'end'
}

/** Place label outside the node along the ray from graph centre (reduces centre pile-ups). */
export function placeNodeLabel(
  nx: number,
  ny: number,
  cx: number,
  cy: number,
  nodeRadius: number,
  isRoot: boolean,
): GraphLabelPlacement {
  if (isRoot) {
    return { x: nx, y: ny - nodeRadius - 8, textAnchor: 'middle' }
  }

  let dx = nx - cx
  let dy = ny - cy
  const len = Math.hypot(dx, dy)
  if (len < 1) {
    dx = 0
    dy = 1
  } else {
    dx /= len
    dy /= len
  }

  const pad = nodeRadius + 14
  const lx = nx + dx * pad
  const ly = ny + dy * pad + (dy > 0.25 ? 4 : 0)
  let textAnchor: GraphLabelPlacement['textAnchor'] = 'middle'
  if (dx > 0.35) textAnchor = 'start'
  else if (dx < -0.35) textAnchor = 'end'
  return { x: lx, y: ly, textAnchor }
}

export type EdgeLabelPlacement = { x: number; y: number } | null

export function placeEdgeLabel(
  sx: number,
  sy: number,
  tx: number,
  ty: number,
  minLength = 96,
): EdgeLabelPlacement {
  const dx = tx - sx
  const dy = ty - sy
  const len = Math.hypot(dx, dy)
  if (len < minLength) return null
  const mx = (sx + tx) / 2
  const my = (sy + ty) / 2
  const nx = -dy / len
  const ny = dx / len
  return { x: mx + nx * 12, y: my + ny * 12 }
}