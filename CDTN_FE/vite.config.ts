import { fileURLToPath, URL } from 'node:url'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// Backend ASP.NET Core khi chạy dev (profile "http" trong launchSettings.json).
const apiTarget = process.env.VITE_DEV_API_TARGET ?? 'http://localhost:5150'

export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  server: {
    // Cố định cổng 5173 vì Backend chỉ cho phép origin này (Cors:AllowedOrigins).
    port: 5173,
    strictPort: true,
    // Proxy /api sang Backend => trình duyệt coi là cùng origin, cookie refresh token (SameSite=Strict) hoạt động.
    proxy: {
      '/api': { target: apiTarget, changeOrigin: false },
    },
  },
})
