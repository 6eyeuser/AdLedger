import { ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import { ApiError } from '../lib/errors'
import type { CreateUserRequest, UserListItem } from '../api/types'

export const useUsersStore = defineStore('users', () => {
  const items = ref<UserListItem[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const creating = ref(false)
  const createError = ref<string | null>(null)

  async function load(): Promise<void> {
    loading.value = true
    error.value = null
    try {
      items.value = (await endpoints.users()).items
    } catch (e) {
      error.value = e instanceof ApiError ? e.message : 'Could not load the team.'
    } finally {
      loading.value = false
    }
  }

  async function create(body: CreateUserRequest): Promise<UserListItem | null> {
    creating.value = true
    createError.value = null
    try {
      const created = await endpoints.createUser(body)
      items.value = [...items.value, created].sort((a, b) => a.email.localeCompare(b.email))
      return created
    } catch (e) {
      createError.value = e instanceof ApiError ? e.message : 'Could not create the account.'
      return null
    } finally {
      creating.value = false
    }
  }

  function clearCreateError(): void {
    createError.value = null
  }

  return { items, loading, error, creating, createError, load, create, clearCreateError }
})
