export interface GraphLayoutNode {
  nodeKey: string
  x: number
  y: number
  vx: number
  vy: number
  fixed?: boolean
}

export function layoutKnowledgeGraph(
  nodeKeys: readonly string[],
  edges: readonly { sourceNodeKey: string; targetNodeKey: string }[],
  rootKey: string,
  width: number,
  height: number,
  labelHalfWidth?: ReadonlyMap<string, number>,
): Map<string, GraphLayoutNode> {
  const marginX = 72
  const marginY = 56
  const cx = width / 2
  const cy = height / 2
  const nodes = new Map<string, GraphLayoutNode>()
  const n = nodeKeys.length
  const spread = Math.min(width, height) * (n <= 5 ? 0.28 : n <= 10 ? 0.32 : 0.36)
  nodeKeys.forEach((key, i) => {
    const angle = (i / Math.max(n, 1)) * Math.PI * 2
    const r = spread
    nodes.set(key, {
      nodeKey: key,
      x: cx + Math.cos(angle) * r,
      y: cy + Math.sin(angle) * r,
      vx: 0,
      vy: 0,
      fixed: key === rootKey,
    })
  })
  const root = nodes.get(rootKey)
  if (root) {
    root.x = cx
    root.y = cy
    root.fixed = true
  }

  const iterations = 160
  const repulse = 9000
  const attract = 0.035
  const damp = 0.86
  const idealLink = n <= 6 ? 150 : 130

  const bubble = (key: string) => 18 + (labelHalfWidth?.get(key) ?? 48)

  for (let step = 0; step < iterations; step++) {
    for (const a of nodes.values()) {
      for (const b of nodes.values()) {
        if (a.nodeKey === b.nodeKey) continue
        let dx = a.x - b.x
        let dy = a.y - b.y
        let dist = Math.hypot(dx, dy)
        if (dist < 1) dist = 1
        const minSep = bubble(a.nodeKey) + bubble(b.nodeKey)
        let force = repulse / (dist * dist)
        if (dist < minSep) {
          force += ((minSep - dist) * minSep) / 2
        }
        dx = (dx / dist) * force
        dy = (dy / dist) * force
        if (!a.fixed) {
          a.vx += dx
          a.vy += dy
        }
        if (!b.fixed) {
          b.vx -= dx
          b.vy -= dy
        }
      }
    }

    for (const e of edges) {
      const s = nodes.get(e.sourceNodeKey)
      const t = nodes.get(e.targetNodeKey)
      if (!s || !t) continue
      const dx = t.x - s.x
      const dy = t.y - s.y
      const dist = Math.hypot(dx, dy) || 1
      const pull = (dist - idealLink) * attract
      const fx = (dx / dist) * pull
      const fy = (dy / dist) * pull
      if (!s.fixed) {
        s.vx += fx
        s.vy += fy
      }
      if (!t.fixed) {
        t.vx -= fx
        t.vy -= fy
      }
    }

    for (const node of nodes.values()) {
      if (node.fixed) continue
      node.vx *= damp
      node.vy *= damp
      node.x += node.vx * 0.02
      node.y += node.vy * 0.02
      node.x = Math.max(marginX, Math.min(width - marginX, node.x))
      node.y = Math.max(marginY, Math.min(height - marginY, node.y))
    }
  }

  return nodes
}