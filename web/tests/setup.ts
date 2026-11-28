// Shared test setup. No network: tests exercise pure helpers and components.
import { config } from '@vue/test-utils'

config.global.stubs = {
  'el-icon': { template: '<span><slot /></span>' },
  'el-tag': { template: '<span><slot /></span>' },
  'el-button': { template: '<button><slot /></button>' },
}
