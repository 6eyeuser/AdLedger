import { computed, ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import { ApiError } from '../lib/errors'
import type { AppUser } from '../api/types'

export const useAuthStore = defineStore('auth', () => {
  const user = ref<AppUser | null>(null)
  const loading = ref(false)
  const error = ref<string | null>(null)
  const sessionChecked = ref(false)

  const isAuthenticated = computed(() => user.value !== null)
  const role = computed(() => user.value?.role ?? null)
  const tenantName = computed(() => user.value?.tenantName ?? '')
  const can = computed(() => ({
    exportCsv: role.value === 'Admin' || role.value === 'Analyst',
    sync: role.value === 'Admin',
    assistant: role.value === 'Admin' || role.value === 'Analyst',
  }))

  async function login(email: string, password: string): Promise<boolean> {
    loading.value = true
    error.value = null
    try {
      user.value = await endpoints.login(email, password)
      sessionChecked.value = true
      return true
    } catch (e) {
      error.value =
        e instanceof ApiError && e.status === 401
          ? 'Email or password is incorrect.'
          : 'Sign-in failed. Check that the API is running.'
      return false
    } finally {
      loading.value = false
    }
  }

  /** Router guard and shell call this; a 401 means "not signed in", not an error. */
  async function loadMe(): Promise<boolean> {
    try {
      user.value = await endpoints.me()
      return true
    } catch {
      user.value = null
      return false
    } finally {
      sessionChecked.value = true
    }
  }

  async function logout(): Promise<void> {
    try {
      await endpoints.logout()
    } finally {
      user.value = null
      sessionChecked.value = true
    }
  }

  function clear(): void {
    user.value = null
    error.value = null
  }

  return { user, loading, error, sessionChecked, isAuthenticated, role, tenantName, can, login, loadMe, logout, clear }
})
