import { createApp } from 'vue'
import { createPinia } from 'pinia'
import {
  ElAlert,
  ElBreadcrumb,
  ElBreadcrumbItem,
  ElButton,
  ElDatePicker,
  ElIcon,
  ElInput,
  ElOption,
  ElPagination,
  ElRadioButton,
  ElRadioGroup,
  ElSelect,
  ElSkeleton,
} from 'element-plus'
import 'element-plus/dist/index.css'
import 'element-plus/theme-chalk/dark/css-vars.css'
import './styles/base.css'
import App from './App.vue'
import router from './router'
import { vSpecular } from './directives/specular'

/**
 * Element Plus components are registered explicitly so a Rolldown production
 * build can never leave a template tag as an unresolved `resolveComponent()`
 * call (which renders an empty custom element: 0px inputs, unstyled button).
 * The resolver plugins still tree-shake per-component JS during the build;
 * this registration guarantees the compiled fallback always resolves.
 */
function registerElementPlus(app: ReturnType<typeof createApp>): void {
  app.component('ElAlert', ElAlert)
  app.component('ElBreadcrumb', ElBreadcrumb)
  app.component('ElBreadcrumbItem', ElBreadcrumbItem)
  app.component('ElButton', ElButton)
  app.component('ElDatePicker', ElDatePicker)
  app.component('ElIcon', ElIcon)
  app.component('ElInput', ElInput)
  app.component('ElOption', ElOption)
  app.component('ElPagination', ElPagination)
  app.component('ElRadioButton', ElRadioButton)
  app.component('ElRadioGroup', ElRadioGroup)
  app.component('ElSelect', ElSelect)
  app.component('ElSkeleton', ElSkeleton)
}

async function bootstrap(): Promise<void> {
  if (import.meta.env.VITE_USE_MOCKS === 'true') {
    const { startMockWorker } = await import('./mocks/browser')
    await startMockWorker()
  }

  const app = createApp(App)
  app.use(createPinia())
  app.use(router)
  app.directive('specular', vSpecular)
  registerElementPlus(app)
  app.mount('#app')
}

void bootstrap()
