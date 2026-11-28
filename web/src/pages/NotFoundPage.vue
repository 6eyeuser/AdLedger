<script setup lang="ts">
import StateBlock from '../components/StateBlock.vue'
</script>

<template>
  <div class="al-card">
    <StateBlock
      variant="not-found"
      title="Page not found"
      message="The page you asked for does not exist or is not visible to your account."
    />
    <div class="not-found__action">
      <el-button type="primary" @click="$router.push('/overview')">Back to overview</el-button>
    </div>
  </div>
</template>

<style scoped>
.not-found__action {
  display: flex;
  justify-content: center;
  padding-bottom: 24px;
}
</style>
