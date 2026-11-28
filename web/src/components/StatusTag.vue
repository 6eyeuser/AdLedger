<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{ status: string }>()

const type = computed(() => {
  switch (props.status) {
    case 'succeeded':
      return 'success'
    case 'running':
      return 'primary'
    case 'queued':
      return 'info'
    case 'failed':
      return 'danger'
    default:
      return 'info'
  }
})

const label = computed(() => {
  switch (props.status) {
    case 'succeeded':
      return 'Succeeded'
    case 'running':
      return 'Running'
    case 'queued':
      return 'Queued'
    case 'failed':
      return 'Failed'
    default:
      return props.status
  }
})
</script>

<template>
  <el-tag :type="type" size="small" effect="light" round>{{ label }}</el-tag>
</template>
