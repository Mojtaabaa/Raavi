#!/usr/bin/env node
/**
 * Phase 1 MCP verification (protocol, security against mock Raavi, optional live backend).
 * Writes mcp/verification-results.json — no secrets in output.
 */
import { spawn } from 'node:child_process'
import http from 'node:http'
import { readFileSync, writeFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { dirname, join } from 'node:path'
import { Client } from '@modelcontextprotocol/sdk/client/index.js'
import { StdioClientTransport } from '@modelcontextprotocol/sdk/client/stdio.js'
import { StreamableHTTPClientTransport } from '@modelcontextprotocol/sdk/client/streamableHttp.js'

const __dir = dirname(fileURLToPath(import.meta.url))
const mcpRoot = join(__dir, '..')
const sdkPkg = JSON.parse(readFileSync(join(mcpRoot, 'node_modules/@modelcontextprotocol/sdk/package.json'), 'utf8'))

const VALID_PAT = 'verify-valid-pat-do-not-log'
const EXPIRED_PAT = 'verify-expired-pat'
const REVOKED_PAT = 'verify-revoked-pat'
const PRIVATE_PAGE = '11111111-1111-1111-1111-111111111111'
const CROSS_TENANT_PAGE = '22222222-2222-2222-2222-222222222222'
const PUBLIC_SPACE = 'DEMO'
const PRIVATE_SPACE = 'NOVIEW'
const SAMPLE_PAGE = '33333333-3333-3333-3333-333333333333'

const LIVE_BASE = process.env.RAAVI_VERIFY_BASE_URL?.trim() ?? ''
const LIVE_PAT = process.env.RAAVI_VERIFY_PAT?.trim() ?? ''

const STARTUP_MS = 20_000
const SHUTDOWN_MS = 5_000

const results = {
  runAt: new Date().toISOString(),
  sdkVersion: sdkPkg.version,
  verificationModes: {
    mockIntegration: true,
    localHttpIntegration: true,
    liveTenant: LIVE_BASE && LIVE_PAT ? 'configured' : 'not_tested',
  },
  protocolNote: 'MCP SDK — JSON-RPC over stdio or Streamable HTTP (stateless POST /mcp in Raavi host)',
  sections: {},
}

function record(section, name, ok, detail = '') {
  results.sections[section] ??= []
  results.sections[section].push({ name, ok, detail: detail.slice(0, 500) })
}

function mockRaaviServer() {
  const revoked = new Set([REVOKED_PAT])
  const expired = new Set([EXPIRED_PAT])

  const server = http.createServer((req, res) => {
    const auth = req.headers.authorization ?? ''
    const token = auth.startsWith('Bearer ') ? auth.slice(7).trim() : ''
    if (!token) {
      res.writeHead(401, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'auth.required', title: 'Unauthorized' }))
      return
    }
    if (revoked.has(token)) {
      res.writeHead(401, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'auth.invalid', title: 'Invalid or expired token.' }))
      return
    }
    if (expired.has(token)) {
      res.writeHead(401, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'auth.invalid', title: 'Invalid or expired token.' }))
      return
    }
    if (token !== VALID_PAT) {
      res.writeHead(401, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'auth.invalid', title: 'Invalid or expired token.' }))
      return
    }

    const url = new URL(req.url ?? '/', 'http://127.0.0.1')
    const p = url.pathname

    if (p.match(/\/api\/v1\/content\/[^/]+$/) && req.method === 'GET') {
      const id = p.split('/').pop()
      if (id === PRIVATE_PAGE || id === CROSS_TENANT_PAGE) {
        res.writeHead(404, { 'Content-Type': 'application/json' })
        res.end(JSON.stringify({ code: 'content.not_found', title: 'Not found' }))
        return
      }
      if (id === SAMPLE_PAGE) {
        res.writeHead(200, { 'Content-Type': 'application/json' })
        res.end(
          JSON.stringify({
            id: SAMPLE_PAGE,
            title: 'Sample',
            spaceKey: PUBLIC_SPACE,
            version: 1,
            body: { schema: 'raavi.doc', schemaVersion: 2, doc: { type: 'doc', content: [] } },
          }),
        )
        return
      }
    }

    if (p === `/api/v1/spaces/${PRIVATE_SPACE}`) {
      res.writeHead(404, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify({ code: 'space.not_found', title: 'Not found' }))
      return
    }

    const routes = {
      'GET /api/v1/ai/search': { items: [{ pageId: SAMPLE_PAGE, title: 'Sample', snippet: '…' }] },
      'POST /api/v1/ai/ask': { answer: 'mock', sources: [] },
      [`POST /api/v1/ai/pages/${SAMPLE_PAGE}/summary`]: { summary: 'mock summary' },
      [`GET /api/v1/spaces/${PUBLIC_SPACE}`]: { key: PUBLIC_SPACE, name: 'Demo', rights: { canView: true } },
      [`GET /api/v1/spaces/${PUBLIC_SPACE}/tree`]: [{ id: SAMPLE_PAGE, title: 'Sample', hasChildren: false }],
      [`GET /api/v1/content/${SAMPLE_PAGE}/relationships`]: [],
      [`GET /api/v1/content/${SAMPLE_PAGE}/versions`]: [{ version: 1 }],
      [`GET /api/v1/content/${SAMPLE_PAGE}/diff`]: { changes: [] },
    }

    const key = `${req.method} ${p.split('?')[0]}`
    if (routes[key]) {
      res.writeHead(200, { 'Content-Type': 'application/json' })
      res.end(JSON.stringify(routes[key]))
      return
    }

    res.writeHead(404, { 'Content-Type': 'application/json' })
    res.end(JSON.stringify({ code: 'not_found', title: 'Not found' }))
  })

  return new Promise((resolve) => {
    server.listen(0, '127.0.0.1', () => {
      const port = server.address().port
      resolve({ server, baseUrl: `http://127.0.0.1:${port}` })
    })
  })
}

function allocPort() {
  return new Promise((resolve, reject) => {
    const s = http.createServer()
    s.listen(0, '127.0.0.1', () => {
      const port = s.address().port
      s.close((err) => (err ? reject(err) : resolve(port)))
    })
    s.on('error', reject)
  })
}

async function waitForHealth(port, timeoutMs = STARTUP_MS) {
  const deadline = Date.now() + timeoutMs
  let last = 'no response'
  while (Date.now() < deadline) {
    try {
      const health = await fetch(`http://127.0.0.1:${port}/health`, { signal: AbortSignal.timeout(2_000) })
      if (health.ok) return
      last = `status=${health.status}`
    } catch (e) {
      last = String(e)
    }
    await new Promise((r) => setTimeout(r, 150))
  }
  throw new Error(`HTTP host not ready within ${timeoutMs}ms (${last})`)
}

function stopChild(child) {
  return new Promise((resolve) => {
    if (child.killed || child.exitCode !== null) {
      resolve(child.exitCode)
      return
    }
    const timer = setTimeout(() => {
      try {
        child.kill('SIGKILL')
      } catch {
        /* ignore */
      }
    }, SHUTDOWN_MS)
    child.once('exit', (code) => {
      clearTimeout(timer)
      resolve(code)
    })
    try {
      child.kill('SIGTERM')
    } catch {
      clearTimeout(timer)
      resolve(-1)
    }
  })
}

async function runStdioClient(envExtra) {
  const transport = new StdioClientTransport({
    command: 'node',
    args: [join(mcpRoot, 'dist/stdio.js')],
    env: { ...process.env, ...envExtra },
    stderr: 'pipe',
  })
  const stderrChunks = []
  transport.stderr?.on('data', (c) => stderrChunks.push(c.toString()))
  const client = new Client({ name: 'phase1-verify', version: '1.0.0' })
  await client.connect(transport)
  return { client, transport, stderr: () => stderrChunks.join('') }
}

async function protocolStdio(baseUrl, pat, profile = 'KnowledgeReader') {
  const env = {
    RAAVI_BASE_URL: baseUrl,
    RAAVI_PAT: pat,
    RAAVI_MCP_PROFILE: profile,
  }
  let client
  let transport
  let stderr = () => ''
  try {
    ;({ client, transport, stderr } = await runStdioClient(env))
  } catch (e) {
    record('protocol_stdio', 'connect', false, String(e))
    return
  }
  try {
    const init = client.getServerVersion()
    record('protocol_stdio', 'initialize/serverVersion', !!init?.name, JSON.stringify(init ?? {}))

    let tools
    try {
      tools = await client.listTools()
      const count = tools.tools?.length ?? 0
      const expectedCount = profile === 'ProjectManager' ? 21 : 9
      record('protocol_stdio', 'tools/list', Array.isArray(tools.tools) && count === expectedCount, `count=${count} profile=${profile}`)
    } catch (e) {
      record('protocol_stdio', 'tools/list', false, String(e).slice(0, 200))
      return
    }

    try {
      const resources = await client.listResources()
      const n = resources.resources?.length ?? 0
      record('protocol_stdio', 'resources/list', Array.isArray(resources.resources) && n === 0, `count=${n}`)
    } catch (e) {
      record('protocol_stdio', 'resources/list', false, String(e).slice(0, 200))
    }

    try {
      const templates = await client.listResourceTemplates()
      const n = templates.resourceTemplates?.length ?? 0
      record('protocol_stdio', 'resources/templates', Array.isArray(templates.resourceTemplates) && n === 2, `count=${n}`)
    } catch (e) {
      record('protocol_stdio', 'resources/templates', false, String(e).slice(0, 200))
    }

    try {
      const read = await client.readResource({ uri: `raavi://spaces/${PUBLIC_SPACE}` })
      record('protocol_stdio', 'resources/read_valid_space', (read.contents?.length ?? 0) > 0, 'space resource')
    } catch (e) {
      record('protocol_stdio', 'resources/read_valid_space', false, String(e).slice(0, 200))
    }

    for (const [label, uri] of [
      ['resources/read_private_space', `raavi://spaces/${PRIVATE_SPACE}`],
      ['resources/read_invalid_space_uri', 'raavi://spaces/1BAD'],
      ['resources/read_private_page_text', `raavi://pages/${PRIVATE_PAGE}/text`],
      ['resources/read_malformed_page_uri', 'raavi://pages/not-uuid/text'],
    ]) {
      try {
        await client.readResource({ uri })
        record('protocol_stdio', label, false, 'expected failure')
      } catch {
        record('protocol_stdio', label, true, 'rejected')
      }
    }

    let promptsUnsupported = false
    try {
      await client.listPrompts()
      record('protocol_stdio', 'prompts/list', false, 'unexpected success — capability should be omitted')
    } catch (e) {
      promptsUnsupported = true
      record('protocol_stdio', 'prompts/list', promptsUnsupported, 'unsupported (deferred Prompt Hub)')
    }

    if (profile === 'ProjectManager') {
      const names = new Set((tools.tools ?? []).map((t) => t.name))
      record('protocol_stdio', 'project_manager_has_search_tasks', names.has('search_tasks'), '')
      record('protocol_stdio', 'project_manager_no_get_page', !names.has('get_page'), '')
    } else {
      for (const toolName of [
        'search_pages',
        'ask_raavi',
        'get_page',
        'get_page_summary',
        'get_space_info',
        'get_page_tree',
        'get_related_pages',
        'get_page_history',
        'compare_page_versions',
      ]) {
        const args = toolArgs(toolName)
        try {
          const out = await client.callTool({ name: toolName, arguments: args })
          const text = out.content?.[0]?.text ?? ''
          const isErr = out.isError === true
          record('tools_stdio', toolName, !isErr && text.includes('success'), isErr ? text.slice(0, 200) : `len=${text.length}`)
        } catch (e) {
          record('tools_stdio', toolName, false, String(e))
        }
      }
    }

    const leak = stderr()
    const tokenLeaked = leak.includes(VALID_PAT) || leak.includes('Bearer ')
    record('security', 'token_not_in_stdio_stderr', !tokenLeaked, tokenLeaked ? 'PAT found in stderr' : 'ok')

    await client.close()
  } catch (e) {
    record('protocol_stdio', 'fatal', false, String(e).slice(0, 300))
  } finally {
    await transport.close()
  }
}

function toolArgs(name) {
  switch (name) {
    case 'search_pages':
      return { q: 'test', take: 5 }
    case 'ask_raavi':
      return { question: 'What is documented?' }
    case 'get_page':
      return { pageId: SAMPLE_PAGE }
    case 'get_page_summary':
      return { pageId: SAMPLE_PAGE }
    case 'get_space_info':
      return { spaceKey: PUBLIC_SPACE }
    case 'get_page_tree':
      return { spaceKey: PUBLIC_SPACE }
    case 'get_related_pages':
      return { pageId: SAMPLE_PAGE }
    case 'get_page_history':
      return { pageId: SAMPLE_PAGE }
    case 'compare_page_versions':
      return { pageId: SAMPLE_PAGE, from: 1, to: 1 }
    default:
      return {}
  }
}

async function securityTools(baseUrl) {
  for (const [label, pat] of [
    ['invalid_pat', 'totally-wrong'],
    ['expired_pat', EXPIRED_PAT],
    ['revoked_pat', REVOKED_PAT],
  ]) {
    try {
      const { client, transport } = await runStdioClient({
        RAAVI_BASE_URL: baseUrl,
        RAAVI_PAT: pat,
      })
      const out = await client.callTool({ name: 'get_space_info', arguments: { spaceKey: PUBLIC_SPACE } })
      const failed = out.isError === true || (out.content?.[0]?.text ?? '').includes('AUTHENTICATION')
      record('security', label, failed, out.content?.[0]?.text?.slice(0, 120) ?? '')
      await client.close()
      await transport.close()
    } catch (e) {
      record('security', label, true, 'transport error ok: ' + String(e).slice(0, 80))
    }
  }

  const { client, transport } = await runStdioClient({
    RAAVI_BASE_URL: baseUrl,
    RAAVI_PAT: VALID_PAT,
  })
  const priv = await client.callTool({ name: 'get_page', arguments: { pageId: PRIVATE_PAGE } })
  record('security', 'private_page_404', priv.isError === true, priv.content?.[0]?.text?.slice(0, 120) ?? '')
  const cross = await client.callTool({ name: 'get_page', arguments: { pageId: CROSS_TENANT_PAGE } })
  record('security', 'cross_tenant_page_404', cross.isError === true, cross.content?.[0]?.text?.slice(0, 120) ?? '')
  await client.close()
  await transport.close()

  const { client: p2, transport: t2 } = await runStdioClient({
    RAAVI_BASE_URL: baseUrl,
    RAAVI_PAT: VALID_PAT,
    RAAVI_MCP_PROFILE: 'ProjectManager',
  })
  const tools = await p2.listTools()
  record('security', 'project_manager_profile_tools', (tools.tools?.length ?? 0) === 21, `count=${tools.tools?.length ?? 0}`)
  const bypass = await p2.callTool({ name: 'get_page', arguments: { pageId: SAMPLE_PAGE } })
  record('security', 'profile_cannot_invoke_unregistered_tool', bypass.isError === true, bypass.content?.[0]?.text?.slice(0, 80) ?? '')
  const ghost = await p2.callTool({ name: 'nonexistent_tool', arguments: {} })
  record('security', 'nonexistent_tool', ghost.isError === true, ghost.content?.[0]?.text?.slice(0, 80) ?? '')
  await p2.close()
  await t2.close()
}

async function httpTransport(baseUrl) {
  const mcpPort = await allocPort()
  const child = spawn('node', [join(mcpRoot, 'dist/http.js')], {
    env: {
      ...process.env,
      RAAVI_BASE_URL: baseUrl,
      RAAVI_PAT: VALID_PAT,
      RAAVI_MCP_HTTP_PORT: String(mcpPort),
    },
    stdio: ['ignore', 'pipe', 'pipe'],
  })
  const err = []
  const out = []
  child.stderr.on('data', (d) => err.push(d.toString()))
  child.stdout.on('data', (d) => out.push(d.toString()))
  let exitCode = null
  child.on('exit', (code) => {
    exitCode = code
  })

  try {
    await waitForHealth(mcpPort)
    record('protocol_http', 'startup', true, `port=${mcpPort}`)

    const health = await fetch(`http://127.0.0.1:${mcpPort}/health`)
    record('protocol_http', 'health', health.ok, `status=${health.status}`)

    const client = new Client({ name: 'phase1-http', version: '1.0.0' })
    const transport = new StreamableHTTPClientTransport(new URL(`http://127.0.0.1:${mcpPort}/mcp`), {
      requestInit: { headers: { Authorization: `Bearer ${VALID_PAT}` } },
    })
    await client.connect(transport)
    const tools = await client.listTools()
    record('protocol_http', 'tools/list', (tools.tools?.length ?? 0) === 9, `count=${tools.tools?.length ?? 0}`)
    const call = await client.callTool({ name: 'get_space_info', arguments: { spaceKey: PUBLIC_SPACE } })
    record('protocol_http', 'tools/call', call.isError !== true, call.content?.[0]?.text?.slice(0, 80) ?? '')
    await client.close()
    await transport.close()

    const noAuthPort = await allocPort()
    const noAuthChild = spawn('node', [join(mcpRoot, 'dist/http.js')], {
      env: {
        ...process.env,
        RAAVI_BASE_URL: baseUrl,
        RAAVI_PAT: '',
        RAAVI_MCP_HTTP_PORT: String(noAuthPort),
      },
      stdio: ['ignore', 'pipe', 'pipe'],
    })
    try {
      await waitForHealth(noAuthPort)
      const noAuth = await fetch(`http://127.0.0.1:${noAuthPort}/mcp`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          Accept: 'application/json, text/event-stream',
        },
        body: JSON.stringify({
          jsonrpc: '2.0',
          method: 'initialize',
          params: {
            protocolVersion: '2024-11-05',
            capabilities: {},
            clientInfo: { name: 'verify', version: '1.0.0' },
          },
          id: 1,
        }),
      })
      record('security', 'http_mcp_no_bearer', noAuth.status === 401, `status=${noAuth.status}`)
    } finally {
      await stopChild(noAuthChild)
    }

    const leak = err.join('') + out.join('')
    record('security', 'token_not_in_http_stderr', !leak.includes(VALID_PAT), leak.includes(VALID_PAT) ? 'leak' : 'ok')
  } catch (e) {
    record('protocol_http', 'fatal', false, String(e).slice(0, 300))
    if (exitCode !== null) record('protocol_http', 'child_exit', false, `code=${exitCode}`)
  } finally {
    const code = await stopChild(child)
    record('protocol_http', 'shutdown', code === 0 || code === null || code === -1 || code === 143, `exit=${code}`)
  }
}

async function concurrentCalls(baseUrl) {
  const env = { RAAVI_BASE_URL: baseUrl, RAAVI_PAT: VALID_PAT }
  const runners = Array.from({ length: 5 }, async () => {
    const { client, transport } = await runStdioClient(env)
    const t0 = Date.now()
    await client.callTool({ name: 'search_pages', arguments: { q: 'x', take: 3 } })
    await client.close()
    await transport.close()
    return Date.now() - t0
  })
  const times = await Promise.all(runners)
  record('stability', 'concurrent_5_stdio', times.every((t) => t < 15_000), `ms=${times.join(',')}`)
}

async function optionalLive() {
  if (!LIVE_BASE || !LIVE_PAT) {
    record('live_tenant', 'status', true, 'Not Tested — set RAAVI_VERIFY_BASE_URL and RAAVI_VERIFY_PAT for live tenant verification')
    return
  }

  results.verificationModes.liveTenant = 'attempted'

  const { client, transport } = await runStdioClient({ RAAVI_BASE_URL: LIVE_BASE, RAAVI_PAT: LIVE_PAT })
  try {
    const tools = await client.listTools()
    record('live_tenant', 'tools/list', (tools.tools?.length ?? 0) > 0, `count=${tools.tools?.length ?? 0}`)

    for (const toolName of [
      'search_pages',
      'ask_raavi',
      'get_page',
      'get_page_summary',
      'get_space_info',
      'get_page_tree',
      'get_related_pages',
      'get_page_history',
      'compare_page_versions',
    ]) {
      try {
        const out = await client.callTool({ name: toolName, arguments: toolArgs(toolName) })
        record('live_tenant', toolName, out.isError !== true, out.isError ? 'error' : 'ok')
      } catch (e) {
        record('live_tenant', toolName, false, String(e).slice(0, 120))
      }
    }

    try {
      const templates = await client.listResourceTemplates()
      record('live_tenant', 'resource_templates', (templates.resourceTemplates?.length ?? 0) >= 2, `count=${templates.resourceTemplates?.length ?? 0}`)
    } catch (e) {
      record('live_tenant', 'resource_templates', false, String(e).slice(0, 120))
    }

    const invalid = await runStdioClient({ RAAVI_BASE_URL: LIVE_BASE, RAAVI_PAT: 'invalid-pat-for-live-test' })
    try {
      const bad = await invalid.client.callTool({ name: 'search_pages', arguments: { q: 'x', take: 1 } })
      record('live_tenant', 'invalid_pat', bad.isError === true, 'rejected')
    } finally {
      await invalid.client.close()
      await invalid.transport.close()
    }

    results.verificationModes.liveTenant = failedInSection('live_tenant') ? 'failed' : 'passed'
  } catch (e) {
    record('live_tenant', 'fatal', false, String(e).slice(0, 200))
    results.verificationModes.liveTenant = 'failed'
  } finally {
    await client.close()
    await transport.close()
  }
}

function failedInSection(section) {
  return (results.sections[section] ?? []).some((x) => !x.ok && x.name !== 'status')
}

async function main() {
  if (!readFileSync(join(mcpRoot, 'dist/stdio.js'), 'utf8').length) {
    throw new Error('Run npm run build in mcp/ before verification')
  }

  const { server, baseUrl } = await mockRaaviServer()
  try {
    await protocolStdio(baseUrl, VALID_PAT, 'KnowledgeReader')
    await protocolStdio(baseUrl, VALID_PAT, 'ProjectManager')
    await securityTools(baseUrl)
    await httpTransport(baseUrl)
    await concurrentCalls(baseUrl)
    await optionalLive()
  } finally {
    server.close()
  }
  const outPath = join(mcpRoot, 'verification-results.json')
  writeFileSync(outPath, JSON.stringify(results, null, 2))
  console.error('Wrote', outPath)
  console.error('Modes:', JSON.stringify(results.verificationModes))
  const failed = Object.values(results.sections).flat().filter((x) => !x.ok)
  console.error(`Verification done: ${failed.length} failed`)
  process.exit(failed.length ? 1 : 0)
}

process.on('unhandledRejection', (e) => {
  record('runner', 'unhandledRejection', false, String(e).slice(0, 300))
})

main().catch((e) => {
  record('runner', 'main', false, String(e).slice(0, 300))
  try {
    writeFileSync(join(mcpRoot, 'verification-results.json'), JSON.stringify(results, null, 2))
  } catch {
    /* ignore */
  }
  console.error(e)
  process.exit(1)
})