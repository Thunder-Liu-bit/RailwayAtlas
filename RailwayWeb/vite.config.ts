import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  base: './',
  plugins: [vue()],
  worker: { format: 'es' },
  // offline.mjs copies only the two current snapshots and the named shell assets.
  build: { target: ['es2022', 'safari16'], copyPublicDir: false },
})
