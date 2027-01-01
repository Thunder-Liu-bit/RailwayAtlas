import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  base: './',
  plugins: [vue()],
  // The worker first imports sql.js on pack selection. Avoid a cold dev-server reload mid-import.
  optimizeDeps: { include: ['sql.js'] },
  worker: { format: 'es' },
  // offline.mjs copies only the two current snapshots and the named shell assets.
  build: { target: ['es2022', 'safari16'], copyPublicDir: false },
})
