import { ref } from 'vue'
import { defineStore } from 'pinia'
import { endpoints } from '../api/endpoints'
import type { AssistantResponse } from '../api/types'

export const useAssistantStore = defineStore('assistant', () => {
  const result = ref<AssistantResponse | null>(null)
  const question = ref('')
  const loading = ref(false)
  const error = ref<unknown>(null)

  async function ask(next: string): Promise<void> {
    const trimmed = next.trim()
    if (!trimmed) return
    question.value = trimmed
    loading.value = true
    error.value = null
    try {
      result.value = await endpoints.assistant(trimmed)
    } catch (e) {
      error.value = e
      result.value = null
    } finally {
      loading.value = false
    }
  }

  function reset(): void {
    result.value = null
    question.value = ''
    error.value = null
  }

  return { result, question, loading, error, ask, reset }
})
