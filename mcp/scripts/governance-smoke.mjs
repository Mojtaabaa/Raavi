#!/usr/bin/env node
/**
 * Read-only MCP smoke for GovernanceAgent against a live tenant (production or staging).
 * Requires: npm run build in mcp/
 *
 * Env (preferred names match phase1-verify):
 *   RAAVI_VERIFY_BASE_URL or RAAVI_BASE_URL — tenant API origin (e.g. https://acme.example)
 *   RAAVI_VERIFY_PAT or RAAVI_PAT — personal access token (never commit)
 * Optional:
 *   RAAVI_VERIFY_PAGE_ID — uuid for page_knowledge_quality (else first review-due id)
 *
 * Writes mcp/governance-smoke-results.json (no secrets).
 */
import { readFileSync, writeFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { dirname, join } from 'node:path'
import { Client } from '@modelcontextprotocol/sdk/client/index.js'
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js'

const __dir = dirname(fileURLToPath(import.meta.url))
const mcpRoot = join(__dir, '..')

const BASE = (process.env.RAAVI_VERIFY_BASE_URL ?? process.env.RAAVI_BASE_URL ?? '').trim()
const PAT = (process.env.RAAVI_VERIFY_PAT ?? process.env.RAAVI_PAT ?? '').trim()
const SAMPLE_PAGE = (process.env.RAAVI_VERIFY_PAGE_ID ?? '').trim()

const results = {
  runAt: new Date().toISOString(),
  profile: 'GovernanceAgent',
  configured: !!(BASE && PAT),
  sections: [],
}

function record(name, ok, detail = '') {
  results.sections.push({ name, ok, detail: detail.slice(0, 500) })
}

function parseToolJson(out) {
  const block = out.content?.find((c) => c.type === 'text')
  if (!block || block.type !== 'text') return null
  try {
    return JSON.parse(block.text)
  } catch {
    return null
  }
}

async function runClient() {
  const transport = new StdioClientTransport({
    command: 'node',
    args: [join(mcpRoot, 'dist/stdio.js')],
    env: {
      ...process.env,
      RAAVI_BASE_URL: BASE,
      RAAVI_PAT: PAT,
      RAAVI_MCP_PROFILE: 'GovernanceAgent',
    },
    stderr: 'pipe',
  })
  const client = new Client({ name: 'governance-smoke', version: '1.0.0' })
  await client.connect(transport)
  return { client, transport }
}

const GOVERNANCE_READ_SMOKES = [
  ['get_knowledge_maintenance', { take: 5 }],
  ['get_content_review_due', { take: 5 }],
  ['review_knowledge_quality', { maintenanceTake: 10, reviewDueTake: 10 }],
  ['missing_knowledge_links', { maintenanceTake: 15, maxRelationshipLookups: 5 }],
  ['batch_review_due_knowledge_quality', { reviewDueTake: 10, maxPageDetails: 5 }],
]

async function main() {
  if (!readFileSync(join(mcpRoot, 'dist/stdio.js'), 'utf8').length) {
    throw new Error('Run npm run build in mcp/ first')
  }

  if (!BASE || !PAT) {
    record('config', true, 'Not Tested — set RAAVI_VERIFY_BASE_URL and RAAVI_VERIFY_PAT (or RAAVI_BASE_URL / RAAVI_PAT)')
    writeFileSync(join(mcpRoot, 'governance-smoke-results.json'), JSON.stringify(results, null, 2))
    console.error('Governance smoke: skipped (no live env)')
    process.exit(0)
  }

  const { client, transport } = await runClient()
  try {
    const tools = await client.listTools()
    const names = new Set((tools.tools ?? []).map((t) => t.name))
    record('tools/list', names.size > 0, `count=${names.size}`)

    for (const t of [
      'review_knowledge_quality',
      'batch_review_due_knowledge_quality',
      'missing_knowledge_links',
      'get_knowledge_maintenance',
    ]) {
      record(`profile_has_${t}`, names.has(t), names.has(t) ? 'ok' : 'missing from profile')
    }

    let firstDuePageId = SAMPLE_PAGE

    for (const [toolName, args] of GOVERNANCE_READ_SMOKES) {
      try {
        const out = await client.callTool({ name: toolName, arguments: args })
        const ok = out.isError !== true
        let detail = ok ? 'ok' : 'tool returned isError'
        if (ok && toolName === 'batch_review_due_knowledge_quality') {
          const body = parseToolJson(out)
          const pages = body?.data?.reviewDuePages
          if (Array.isArray(pages) && pages[0]?.id && !firstDuePageId) firstDuePageId = pages[0].id
          detail = `dueCount=${body?.data?.reviewDueCount ?? '?'} details=${body?.data?.pageDetailsFetched ?? '?'}`
        }
        if (ok && toolName === 'get_content_review_due' && !firstDuePageId) {
          const body = parseToolJson(out)
          if (Array.isArray(body?.data) && body.data[0]?.id) firstDuePageId = body.data[0].id
        }
        record(toolName, ok, detail)
      } catch (e) {
        record(toolName, false, String(e).slice(0, 120))
      }
    }

    if (firstDuePageId) {
      try {
        const out = await client.callTool({
          name: 'page_knowledge_quality',
          arguments: { pageId: firstDuePageId },
        })
        record('page_knowledge_quality', out.isError !== true, `pageId=${firstDuePageId.slice(0, 8)}…`)
      } catch (e) {
        record('page_knowledge_quality', false, String(e).slice(0, 120))
      }
    } else {
      record('page_knowledge_quality', true, 'skipped — no review-due page and no RAAVI_VERIFY_PAGE_ID')
    }

    try {
      const bad = await client.callTool({ name: 'search_pages', arguments: { q: 'smoke', take: 1 } })
      record('search_pages', bad.isError !== true, 'knowledge read sanity')
    } catch (e) {
      record('search_pages', false, String(e).slice(0, 120))
    }
  } finally {
    await client.close()
    await transport.close()
  }

  const outPath = join(mcpRoot, 'governance-smoke-results.json')
  writeFileSync(outPath, JSON.stringify(results, null, 2))
  console.error('Wrote', outPath)
  const failed = results.sections.filter((x) => !x.ok)
  console.error(`Governance smoke: ${failed.length} failed / ${results.sections.length} checks`)
  process.exit(failed.length ? 1 : 0)
}

main().catch((e) => {
  record('fatal', false, String(e).slice(0, 300))
  try {
    writeFileSync(join(mcpRoot, 'governance-smoke-results.json'), JSON.stringify(results, null, 2))
  } catch {
    /* ignore */
  }
  console.error(e)
  process.exit(1)
})