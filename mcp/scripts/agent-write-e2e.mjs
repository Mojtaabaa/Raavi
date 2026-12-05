#!/usr/bin/env node
/**
 * Semi-automated live agent-write E2E: PAT prepare → human approve in browser → PAT commit.
 *
 * Env:
 *   RAAVI_E2E_BASE_URL  — API root (e.g. https://tenant.example.com or http://localhost:5180)
 *   RAAVI_E2E_PAT       — Personal access token (same user who will approve in the browser)
 *   RAAVI_E2E_SCENARIO  — task | calendar | wiki-label | all (default: task)
 *   RAAVI_E2E_SPACE_KEY — required for task/calendar (default: first space not attempted — must set)
 *   RAAVI_E2E_PAGE_ID   — required for wiki-label
 *   RAAVI_E2E_POLL_MS   — default 3000
 *   RAAVI_E2E_WAIT_MS   — default 900000 (15 min)
 *
 * Never log the PAT. Results → mcp/agent-write-e2e-results.json
 */
import { writeFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const __dir = dirname(fileURLToPath(import.meta.url))
const mcpRoot = join(__dir, '..')

const baseUrl = (process.env.RAAVI_E2E_BASE_URL ?? process.env.RAAVI_VERIFY_BASE_URL ?? '').trim().replace(/\/+$/, '')
const pat = (process.env.RAAVI_E2E_PAT ?? process.env.RAAVI_VERIFY_PAT ?? '').trim()
const scenario = (process.env.RAAVI_E2E_SCENARIO ?? 'task').trim().toLowerCase()
const spaceKey = (process.env.RAAVI_E2E_SPACE_KEY ?? '').trim()
const pageId = (process.env.RAAVI_E2E_PAGE_ID ?? '').trim()
const pollMs = Number(process.env.RAAVI_E2E_POLL_MS ?? '3000')
const waitMs = Number(process.env.RAAVI_E2E_WAIT_MS ?? '900000')

const results = {
  runAt: new Date().toISOString(),
  baseUrl: baseUrl || '(not set)',
  scenario,
  steps: [],
  ok: false,
}

function step(name, ok, detail = '') {
  results.steps.push({ name, ok, detail: String(detail).slice(0, 800) })
}

function fail(msg) {
  step('fatal', false, msg)
  results.ok = false
  writeFileSync(join(mcpRoot, 'agent-write-e2e-results.json'), JSON.stringify(results, null, 2))
  console.error(msg)
  process.exit(1)
}

if (!baseUrl || !pat) {
  fail('Set RAAVI_E2E_BASE_URL and RAAVI_E2E_PAT (or RAAVI_VERIFY_* aliases).')
}

async function api(method, path, body) {
  const url = `${baseUrl}${path.startsWith('/') ? path : `/${path}`}`
  const res = await fetch(url, {
    method,
    headers: {
      Authorization: `Bearer ${pat}`,
      Accept: 'application/json',
      'Content-Type': 'application/json',
      'X-Correlation-ID': crypto.randomUUID(),
    },
    body: body !== undefined ? JSON.stringify(body) : undefined,
  })
  const text = await res.text()
  let json
  try {
    json = text ? JSON.parse(text) : undefined
  } catch {
    json = { raw: text.slice(0, 200) }
  }
  if (!res.ok) {
    const code = json?.code ?? res.status
    const title = json?.detail ?? json?.title ?? text.slice(0, 120)
    throw new Error(`${method} ${path} → ${res.status} (${code}): ${title}`)
  }
  return json
}

async function prepare(operationType, arguments_) {
  return api('POST', '/api/v1/agent-operations/prepare', {
    operationType,
    channel: 'mcp',
    clientId: 'agent-write-e2e',
    arguments: arguments_,
  })
}

async function getOperation(operationId) {
  return api('GET', `/api/v1/agent-operations/${operationId}`)
}

async function commit(operationId) {
  return api('POST', `/api/v1/agent-operations/${operationId}/commit`, {})
}

function approvalUrl(operationId) {
  const app = (process.env.RAAVI_E2E_APP_URL ?? '').trim().replace(/\/+$/, '')
  if (app) {
    return `${app}/me/agent-approvals?highlight=${operationId}`
  }
  if (baseUrl.includes('localhost:5180')) {
    return `http://localhost:5173/me/agent-approvals?highlight=${operationId}`
  }
  return `${baseUrl}/me/agent-approvals?highlight=${operationId}`
}

async function waitApproved(operationId, summary) {
  const deadline = Date.now() + waitMs
  console.log('\n--- Approve in browser (interactive session, not PAT) ---')
  console.log(summary)
  console.log(`OperationId: ${operationId}`)
  console.log(`Approvals:   ${approvalUrl(operationId)}`)
  console.log('---------------------------------------------------------\n')

  while (Date.now() < deadline) {
    const op = await getOperation(operationId)
    const status = op.status ?? op.Status
    if (status === 'Approved') {
      return op
    }
    if (status === 'Rejected' || status === 'Cancelled' || status === 'Expired') {
      throw new Error(`Operation ${operationId} is ${status} before commit.`)
    }
    await new Promise((r) => setTimeout(r, pollMs))
  }
  throw new Error(`Timed out waiting for approval (${waitMs} ms).`)
}

async function runOne(label, operationType, arguments_) {
  const prepared = await prepare(operationType, arguments_)
  const operationId = prepared.operationId ?? prepared.OperationId
  if (!operationId) {
    throw new Error('prepare did not return operationId')
  }
  step(`${label}: prepare`, true, String(operationId))

  await waitApproved(operationId, prepared.summary ?? label)

  const committed = await commit(operationId)
  const status = committed.status ?? committed.Status ?? 'Committed'
  step(`${label}: commit`, status === 'Committed', status)
  return operationId
}

function buildScenarios() {
  const list = []
  const run = (name) => scenario === 'all' || scenario === name

  if (run('task')) {
    if (!spaceKey) fail('RAAVI_E2E_SPACE_KEY required for task scenario.')
    list.push({
      label: 'task',
      type: 'task.create',
      args: {
        spaceKey,
        title: `MCP E2E task ${new Date().toISOString()}`,
        notes: 'Created by mcp/scripts/agent-write-e2e.mjs',
      },
    })
  }

  if (run('calendar')) {
    if (!spaceKey) fail('RAAVI_E2E_SPACE_KEY required for calendar scenario.')
    const d = new Date()
    d.setUTCDate(d.getUTCDate() + 7)
    const startDate = d.toISOString().slice(0, 10)
    list.push({
      label: 'calendar',
      type: 'calendar.event.create',
      args: {
        spaceKey,
        title: `MCP E2E event ${startDate}`,
        allDay: true,
        startDate,
      },
    })
  }

  if (run('wiki-label')) {
    if (!pageId) fail('RAAVI_E2E_PAGE_ID required for wiki-label scenario.')
    list.push({
      label: 'wiki-label',
      type: 'wiki.page.label.add',
      args: {
        pageId,
        label: `mcp-e2e-${Date.now()}`,
      },
    })
  }

  if (list.length === 0) fail(`Unknown RAAVI_E2E_SCENARIO "${scenario}". Use task | calendar | wiki-label | all.`)
  return list
}

try {
  const scenarios = buildScenarios()
  for (const s of scenarios) {
    await runOne(s.label, s.type, s.args)
  }
  results.ok = true
  step('complete', true, `ran ${scenarios.length} scenario(s)`)
  writeFileSync(join(mcpRoot, 'agent-write-e2e-results.json'), JSON.stringify(results, null, 2))
  console.log('E2E complete. See mcp/agent-write-e2e-results.json')
} catch (e) {
  step('error', false, e instanceof Error ? e.message : String(e))
  results.ok = false
  writeFileSync(join(mcpRoot, 'agent-write-e2e-results.json'), JSON.stringify(results, null, 2))
  console.error(e instanceof Error ? e.message : e)
  process.exit(1)
}