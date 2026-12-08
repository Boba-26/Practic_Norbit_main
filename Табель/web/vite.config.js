import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  plugins: [vue()],
  server: {
    proxy: { '/api': 'http://localhost:5187', '/swagger': 'http://localhost:5187' },
  },
  build: {
    outDir: '../src/TimeTracker.Api/wwwroot',
    emptyOutDir: true,
  },
})
