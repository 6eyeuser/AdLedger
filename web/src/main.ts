import { createApp } from 'vue'
import { createPinia } from 'pinia'
import 'element-plus/dist/index.css'
import 'element-plus/theme-chalk/dark/css-vars.css'
import './styles/base.css'
import App from './App.vue'
import router from './router'
import { vSpecular } from './directives/specular'

async function bootstrap(): Promise<void> {
  if (import.meta.env.VITE_USE_MOCKS === 'true') {
    const { startMockWorker } = await import('./mocks/browser')
    await startMockWorker()
  }

  const app = createApp(App)
  app.use(createPinia())
  app.use(router)
  app.directive('specular', vSpecular)
  app.mount('#app')
}

void bootstrap()
