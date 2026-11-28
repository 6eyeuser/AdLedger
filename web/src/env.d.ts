/// <reference types="vite/client" />

declare module '*.vue' {
  import type { DefineComponent } from 'vue'
  const component: DefineComponent<Record<string, unknown>, Record<string, unknown>, unknown>
  export default component
}

interface ImportMetaEnv {
  readonly VITE_USE_MOCKS?: string
  readonly VITE_DEMO_TODAY?: string
  readonly VITE_PARSER?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
