
import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { Agent } from 'node:https'

// ========================================
// 1. HTTPS DEVELOPMENT CERTIFICATES
// ========================================

const certPath = resolve(
  process.cwd(),
  'certs/localhost.pem'
)

const keyPath = resolve(
  process.cwd(),
  'certs/localhost.key'
)

const certificate = readFileSync(certPath)

// ========================================
// 2. VITE CONFIGURATION
// ========================================

export default defineConfig({
  plugins: [
    react(),

    // IMPORTANT: Restore Tailwind CSS styling
    tailwindcss(),
  ],

  // ======================================
  // 3. DEVELOPMENT SERVER
  // ======================================

  server: {
    host: 'localhost',
    port: 5173,
    strictPort: true,

    https: {
      key: readFileSync(keyPath),
      cert: certificate,
    },

    // ====================================
    // 4. ASP.NET CORE API PROXY
    // ====================================

    proxy: {
      '/api': {
        target: 'https://localhost:7080',
        changeOrigin: true,
        secure: true,

        agent: new Agent({
          ca: certificate,
        }),
      },
    },
  },
})
