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
const activeRole = ref('Admin')
const mockMode = import.meta.env.VITE_USE_MOCKS === 'true'

const demoRoles = [
  { role: 'Admin', email: 'admin@northwind.test', password: 'AdLedger!2026' },
  { role: 'Analyst', email: 'analyst@northwind.test', password: 'AdLedger!2026' },
  { role: 'Viewer', email: 'viewer@northwind.test', password: 'AdLedger!2026' },
]

function fill(option: (typeof demoRoles)[number]): void {
  email.value = option.email
  password.value = option.password
  activeRole.value = option.role
  fieldError.value = ''
}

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
        <span class="login__brand">AdNexus</span>
        <h1 class="login__title">Sign in</h1>
        <p class="login__hint">Work account credentials required.</p>
      </div>

      <div class="login__roles" role="group" aria-label="Fill demo credentials">
        <button
          v-for="option in demoRoles"
          :key="option.role"
          type="button"
          class="login__role"
          :class="{ 'login__role--active': activeRole === option.role }"
          :aria-pressed="activeRole === option.role"
          @click="fill(option)"
        >
          {{ option.role }}
        </button>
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
        Mock mode enabled · the three role buttons above fill the demo accounts.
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
  max-width: 368px;
  padding: 28px;
  background: var(--al-surface);
  border: 1px solid var(--al-border);
  border-radius: var(--al-radius-card);
  box-shadow: var(--al-shadow-hover);
  display: flex;
  flex-direction: column;
  gap: 16px;
  animation: login-enter 240ms ease-out both;
}

@keyframes login-enter {
  from {
    opacity: 0;
    transform: translateY(10px);
  }
  to {
    opacity: 1;
    transform: none;
  }
}

.login__roles {
  display: flex;
  gap: 8px;
}

.login__role {
  flex: 1;
  padding: 7px 8px;
  border: 1px solid var(--al-border);
  border-radius: var(--al-radius-control);
  background: var(--al-surface);
  color: var(--al-muted);
  font-size: 12px;
  font-weight: 500;
  cursor: pointer;
  transition: background-color var(--al-motion), border-color var(--al-motion), color var(--al-motion);
}

.login__role:hover {
  border-color: var(--al-border-strong);
  color: var(--al-text);
}

.login__role--active {
  background: var(--al-accent-soft);
  border-color: var(--al-accent);
  color: var(--al-accent-strong);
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
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--al-accent);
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
