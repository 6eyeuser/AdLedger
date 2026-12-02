import { defineConfig, loadEnv } from 'vite'
import vue from '@vitejs/plugin-vue'
import AutoImport from 'unplugin-auto-import/vite'
import Components from 'unplugin-vue-components/vite'
import { ElementPlusResolver } from 'unplugin-vue-components/resolvers'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  // `element-plus/dist/index.css` is imported once in main.ts, so the resolvers
  // must not emit per-component styles again.
  const elementPlus = { importStyle: false } as const
  return {
    plugins: [
      vue(),
      AutoImport({ resolvers: [ElementPlusResolver(elementPlus)], dts: 'src/auto-imports.d.ts' }),
      Components({
        resolvers: [ElementPlusResolver(elementPlus)],
        dts: 'src/components.d.ts',
        dirs: ['src/components'],
        extensions: ['.vue'],
        deep: true,
        include: [/src\/components\/.*\.vue$/, /src\/pages\/.*\.vue$/],
      }),
    ],
    server: {
      host: '127.0.0.1',
      port: 5173,
      strictPort: true,
      proxy: {
        '/api': {
          target: env.API_URL ?? 'http://localhost:8080',
          changeOrigin: true,
        },
      },
      fs: { allow: ['..'] },
    },
    build: {
      outDir: 'dist',
      sourcemap: false,
      rolldownOptions: {
        output: {
          // ECharts and zrender change far less often than app code, so each
          // gets its own long-lived cache entry instead of one 590 kB chunk.
          manualChunks(id: string) {
            if (id.includes('node_modules/zrender')) return 'zrender'
            if (id.includes('node_modules/echarts')) return 'echarts'
            return undefined
          },
        },
      },
    },
  }
})
