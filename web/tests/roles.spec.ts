import { beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { useAuthStore } from '../src/stores/auth'
import type { AppUser } from '../src/api/types'

function signInAs(role: AppUser['role']): ReturnType<typeof useAuthStore> {
  const auth = useAuthStore()
  auth.user = { email: `${role.toLowerCase()}@northwind.test`, role, tenantName: 'Northwind Media' }
  return auth
}

describe('role permissions', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
  })

  it('lets an Admin sync, export and ask the assistant', () => {
    const auth = signInAs('Admin')
    expect(auth.can.sync).toBe(true)
    expect(auth.can.exportCsv).toBe(true)
    expect(auth.can.assistant).toBe(true)
  })

  it('lets an Analyst export and ask, but not sync', () => {
    const auth = signInAs('Analyst')
    expect(auth.can.sync).toBe(false)
    expect(auth.can.exportCsv).toBe(true)
    expect(auth.can.assistant).toBe(true)
  })

  it('lets a Viewer only read reports', () => {
    const auth = signInAs('Viewer')
    expect(auth.can.sync).toBe(false)
    expect(auth.can.exportCsv).toBe(false)
    expect(auth.can.assistant).toBe(false)
  })

  it('reports signed-out state', () => {
    const auth = useAuthStore()
    expect(auth.isAuthenticated).toBe(false)
    expect(auth.can.exportCsv).toBe(false)
    expect(auth.tenantName).toBe('')
  })
})
