/// <reference types="vitest/config" />
import { fileURLToPath, URL } from 'node:url'
import type { Plugin } from 'vite'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import viteCompression from 'vite-plugin-compression'

/** Document navigations to /docs/{space}/{slug} are SSR’d from the API (dev parity with production reverse proxy). */
function publicDocsSsrProxy(): Plugin {
  return {
    name: 'raavi-public-docs-ssr',
    configureServer(server) {
      server.middlewares.use((req, res, next) => {
        if (req.method !== 'GET' && req.method !== 'HEAD') return next()
        const raw = req.url ?? ''
        if (raw.includes('previewToken=')) return next()
        const pathOnly = raw.split('?')[0] ?? ''
        const docMatch = pathOnly.match(/^\/docs\/([^/]+)\/([^/]+)\/?$/)
        const shortMatch = pathOnly.match(/^\/p\/([^/]+)\/([^/]+)\/?$/)
        if (!docMatch && !shortMatch) return next()
        const target = `http://localhost:5180${raw}`
        void fetch(target, { headers: { host: req.headers.host ?? 'localhost:5173' } })
          .then(async (r) => {
            const body = await r.text()
            res.statusCode = r.status
            const ct = r.headers.get('content-type')
            if (ct) res.setHeader('content-type', ct)
            res.end(body)
          })
          .catch(() => next())
      })
    },
  }
}

// The SPA is served same-origin with the API (reverse proxy in production, Vite proxy in development)
// so session cookies stay host-only per tenant domain (ADR-004, ADR-006).
export default defineConfig({
  plugins: [
    vue(),
    publicDocsSsrProxy(),
    // Sidecar .gz for static hosts; IIS also compresses via web.config urlCompression.
    viteCompression({ algorithm: 'gzip', ext: '.gz', threshold: 2048, deleteOriginFile: false }),
  ],
  build: {
    modulePreload: { polyfill: false },
    cssCodeSplit: true,
    rolldownOptions: {
      output: {
        codeSplitting: {
          groups: [
            { name: 'vendor-vue', test: /[\\/]node_modules[\\/](vue|vue-router|pinia|vue-i18n|@vue[\\/])/ },
            { name: 'vendor-prime', test: /[\\/]node_modules[\\/](primevue|primeicons|@primeuix)[\\/]/ },
            { name: 'vendor-editor', test: /[\\/]node_modules[\\/](@tiptap|prosemirror|yjs|y-prosemirror|y-indexeddb)[\\/]/ },
            { name: 'vendor-mermaid', test: /[\\/]node_modules[\\/](mermaid|@mermaid-js|dagre|cytoscape|d3-)[\\/]/ },
            { name: 'vendor-math', test: /[\\/]node_modules[\\/]katex[\\/]/ },
            { name: 'vendor-collab', test: /[\\/]node_modules[\\/](@hocuspocus|@microsoft\/signalr)[\\/]/ },
          ],
        },
      },
    },
    chunkSizeWarningLimit: 720,
  },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
      // Shared editor contract (manifests + fixtures) at the repository root, also read by the backend (ADR-010).
      '@schema': fileURLToPath(new URL('../schema', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    fs: { allow: ['..'] },
    // *.raavi.localhost resolves to loopback in modern browsers, which lets developers test subdomain tenants.
    allowedHosts: ['.raavi.localhost', 'localhost'],
    proxy: {
      '/api': { target: 'http://localhost:5180', changeOrigin: false },
      // Path-addressed workspaces (/t/<slug>/api, /t/<slug>/hubs) and the system area's API (/system/api), ADR-045.
      '^/t/[^/]+/(api|hubs|health)': { target: 'http://localhost:5180', changeOrigin: false, ws: true },
      '^/system/api': { target: 'http://localhost:5180', changeOrigin: false },
      '/health': { target: 'http://localhost:5180', changeOrigin: false },
      // In-app event channel (SignalR over WebSockets).
      '/hubs': { target: 'http://localhost:5180', changeOrigin: false, ws: true },
    },
  },
  test: {
    environment: 'jsdom',
    include: ['tests/**/*.test.ts'],
    setupFiles: ['tests/setup.ts'],
    // Several tests mount the whole app with a real editor; under parallel jsdom workers that can exceed the 5 s default.
    testTimeout: 20000,
  },
})
