import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { readFileSync } from 'node:fs'
import { fileURLToPath, URL } from 'node:url'
import { defineConfig, type Plugin } from 'vite'

const api = process.env.VITE_PROXY_TARGET ?? 'http://localhost:5100'

// Sürümün tek kaynağı package.json; yayın tarihi sürüm geçmişindeki (releases.json) aynı sürümün kaydından gelir.
const { version } = JSON.parse(readFileSync(new URL('./package.json', import.meta.url), 'utf8')) as { version: string }
const releases = JSON.parse(readFileSync(new URL('./src/releases/releases.json', import.meta.url), 'utf8')) as { releases: { version: string; date: string }[] }
const versionInfo = JSON.stringify({ version, releasedAt: releases.releases.find((r) => r.version === version)?.date })

/** Yayımlanmış sürümü /version.json olarak üretir (istemci yeni sürümü buradan anlar); geliştirme sunucusunda da aynı yanıtı verir. */
function versionFile(): Plugin {
  return {
    name: 'stajdesk-version-file',
    generateBundle() { this.emitFile({ type: 'asset', fileName: 'version.json', source: versionInfo }) },
    configureServer(server) {
      server.middlewares.use('/version.json', (_req, res) => {
        res.setHeader('content-type', 'application/json')
        res.setHeader('cache-control', 'no-store')
        res.end(versionInfo)
      })
    },
  }
}

export default defineConfig({
  plugins: [react(), tailwindcss(), versionFile()],
  define: { __APP_VERSION__: JSON.stringify(version) },
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  server: {
    port: 5173,
    // Geliştirmede API aynı köken üzerinden: refresh çerezi (SameSite=Strict) ve CORS sorunsuz çalışır.
    proxy: { '/api': { target: api, changeOrigin: true }, '/swagger': api, '/openapi': api, '/health': api, '/hubs': { target: api, ws: true } },
  },
  build: {
    chunkSizeWarningLimit: 1200,
    rollupOptions: {
      output: {
        manualChunks: (id: string) =>
          !id.includes('node_modules') ? undefined
            : /recharts|d3-|victory/.test(id) ? 'charts'
            : /lucide-react/.test(id) ? 'icons'
            : /react-markdown|remark|micromark|mdast|unified|hast/.test(id) ? 'markdown'
            : /react|scheduler|@tanstack|axios|zustand|zod|date-fns|sonner/.test(id) ? 'vendor'
            : undefined,
      },
    },
  },
})
