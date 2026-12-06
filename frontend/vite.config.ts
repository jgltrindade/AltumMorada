/// <reference types="vitest/config" />
import { existsSync, readFileSync } from 'node:fs'
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

/**
 * Cabeçalhos de segurança do Nginx de produção (infrastructure/nginx/security-headers.conf), aplicados também no
 * `npm run preview`: o build é conferido com a mesma CSP antes da implantação. HSTS fica de fora (preview é HTTP).
 */
function productionHeaders(): Record<string, string> {
  const file = path.resolve(import.meta.dirname, '../infrastructure/nginx/security-headers.conf')
  if (!existsSync(file)) return {} // build da imagem Docker: só a pasta frontend/ está no contexto
  const conf = readFileSync(file, 'utf8')
  const headers: Record<string, string> = {}
  for (const match of conf.matchAll(/^add_header\s+(\S+)\s+"([^"]*)"/gm)) {
    if (match[1] !== 'Strict-Transport-Security') headers[match[1]] = match[2]
  }
  return headers
}

// Em desenvolvimento a API roda em http://localhost:5004; o proxy mantém a mesma origem
// (cookies SameSite=Strict e sem CORS), igual ao Nginx em produção.
export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: {
    alias: { '@': path.resolve(import.meta.dirname, './src') },
  },
  server: {
    port: 5173,
    strictPort: true,
    proxy: {
      '/api': { target: 'http://localhost:5004', changeOrigin: false },
    },
  },
  preview: {
    port: 4173,
    strictPort: true,
    headers: productionHeaders(),
    proxy: {
      '/api': { target: 'http://localhost:5004', changeOrigin: false },
    },
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['./src/test/setup.ts'],
    css: false,
  },
})
