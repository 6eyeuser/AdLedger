<script setup lang="ts">
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const router = useRouter()
const route = useRoute()

const email = ref('admin@northwind.test')
const password = ref('AdLedger!2026')
const fieldError = ref('')
const mockMode = import.meta.env.VITE_USE_MOCKS === 'true'

async function submit(): Promise<void> {
  fieldError.value = ''
  if (!email.value.trim()) {
    fieldError.value = 'Enter your email address.'
    return
  }
  if (!password.value) {
    fieldError.value = 'Enter your password.'
    return
  }
  const ok = await auth.login(email.value.trim(), password.value)
  if (!ok) return
  const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/overview'
  await router.push(redirect)
}
</script>

<template>
  <main class="login">
    <form class="login__box" novalidate @submit.prevent="submit">
      <div class="login__header">
        <span class="login__brand">AdLedger</span>
        <h1 class="login__title">Sign in</h1>
        <p class="login__hint">Work account credentials required.</p>
      </div>

      <div class="login__field">
        <label class="login__label" for="email">Email</label>
        <el-input
          id="email"
          v-model="email"
          type="email"
          autocomplete="username"
          size="large"
          placeholder="name@company.com"
        />
      </div>

      <div class="login__field">
        <label class="login__label" for="password">Password</label>
        <el-input
          id="password"
          v-model="password"
          type="password"
          show-password
          autocomplete="current-password"
          size="large"
          placeholder="Password"
          @keyup.enter="submit"
        />
      </div>

      <p v-if="fieldError || auth.error" class="login__error" role="alert">
        {{ fieldError || auth.error }}
      </p>

      <el-button
        type="primary"
        size="large"
        native-type="submit"
        :loading="auth.loading"
        class="login__submit"
      >
        Continue
      </el-button>

      <p v-if="mockMode" class="login__meta">
        Mock mode enabled · accounts: admin@, analyst@, viewer@northwind.test · AdLedger!2026
      </p>
    </form>
  </main>
</template>

<style scoped>
.login {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: 24px;
  background: var(--al-page);
}

.login__box {
  width: 100%;
  max-width: 360px;
  padding: 28px;
  background: var(--al-surface);
  border: 1px solid var(--al-border);
  border-radius: var(--al-radius-card);
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.login__header {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding-bottom: 8px;
  border-bottom: 1px solid var(--al-border);
}

.login__brand {
  font-size: 11px;
  font-weight: 600;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--al-muted);
}

.login__title {
  font-size: 20px;
  line-height: 28px;
  font-weight: 600;
  letter-spacing: -0.015em;
  color: var(--al-text);
}

.login__hint {
  font-size: 13px;
  line-height: 18px;
  color: var(--al-muted);
}

.login__field {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.login__label {
  font-size: 12px;
  font-weight: 500;
  color: var(--al-text);
}

.login__error {
  font-size: 12px;
  line-height: 18px;
  color: var(--al-danger);
}

.login__submit {
  width: 100%;
  margin-top: 4px;
}

.login__meta {
  font-size: 12px;
  line-height: 16px;
  color: var(--al-muted);
  padding-top: 8px;
  border-top: 1px solid var(--al-border);
}
</style>
