#!/usr/bin/env node
import type { Request, Response } from 'express'
import { createMcpExpressApp } from '@modelcontextprotocol/sdk/server/express.js'
import { StreamableHTTPServerTransport } from '@modelcontextprotocol/sdk/server/streamableHttp.js'
import { assertConfigReady, loadConfig } from './config.js'
import { createMcpServer } from './create-server.js'
import { RaaviClient, withPatFromHeader } from './raavi-client.js'

async function main(): Promise<void> {
  const config = loadConfig()
  assertConfigReady(config, { requirePat: false })

  const app = createMcpExpressApp()

  app.get('/health', (_req: Request, res: Response) => {
    res.json({ status: 'ok', product: 'raavi-mcp', version: '0.1.0' })
  })

  app.post('/mcp', async (req: Request, res: Response) => {
    let pat: string
    try {
      pat = withPatFromHeader(config.pat, req.headers.authorization)
    } catch (e) {
      res.status(401).json({ error: String(e) })
      return
    }

    const client = new RaaviClient({
      baseUrl: config.baseUrl,
      pat,
      correlationId: `${config.correlationPrefix}-${crypto.randomUUID()}`,
    })
    const server = createMcpServer(config, client)

    try {
      const transport = new StreamableHTTPServerTransport({ sessionIdGenerator: undefined })
      await server.connect(transport)
      await transport.handleRequest(req, res, req.body)
      res.on('close', () => {
        transport.close().catch(() => {})
        server.close().catch(() => {})
      })
    } catch (error) {
      console.error('MCP HTTP error:', error)
      if (!res.headersSent) {
        res.status(500).json({ jsonrpc: '2.0', error: { code: -32603, message: 'Internal error' }, id: null })
      }
    }
  })

  app.listen(config.httpPort, '127.0.0.1', () => {
    console.error(`raavi-mcp HTTP listening on 127.0.0.1:${config.httpPort} (POST /mcp, GET /health)`)
  })
}

main().catch((err) => {
  console.error(err)
  process.exit(1)
})