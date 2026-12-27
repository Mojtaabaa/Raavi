#!/usr/bin/env node
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js'
import { assertConfigReady, loadConfig } from './config.js'
import { createMcpServer } from './create-server.js'
import { RaaviClient } from './raavi-client.js'

async function main(): Promise<void> {
  const config = loadConfig()
  assertConfigReady(config)

  const client = new RaaviClient({
    baseUrl: config.baseUrl,
    pat: config.pat,
    correlationId: `${config.correlationPrefix}-${crypto.randomUUID()}`,
  })

  const server = createMcpServer(config, client)
  const transport = new StdioServerTransport()
  await server.connect(transport)
  console.error(`raavi-mcp stdio ready (profile=${config.profile}, baseUrl=${config.baseUrl})`)
}

main().catch((err) => {
  console.error(err)
  process.exit(1)
})