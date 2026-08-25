import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://localhost:5080',
        changeOrigin: true,
        // Uzun Ollama stream'lerinin kesilmemesi için
        timeout: 0,
        proxyTimeout: 0,
      },
    },
  },
})
