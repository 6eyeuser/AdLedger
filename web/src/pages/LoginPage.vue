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
  <div class="login">
    <section class="login__panel" aria-label="About AdLedger">
      <div class="login__panel-inner">
        <p class="login__mark">AdLedger</p>
        <h1 class="login__headline">Every campaign rupee,<br />accounted for.</h1>
        <p class="login__sentence">
          Import publisher data, trust it after corrections, and analyse it without ever seeing another
          agency's numbers.
        </p>
        <ul class="login__points">
          <li>Google and Meta publisher data in one ledger</li>
          <li>Tenant-scoped data model</li>
          <li>Attribution across five journey models</li>
        </ul>
      </div>
    </section>

    <section class="login__form-wrap">
      <form class="login__card al-card" novalidate @submit.prevent="submit">
        <h2 class="al-title">Sign in</h2>
        <p class="al-caption">Use your AdLedger work account.</p>

        <label class="login__label" for="email">Email</label>
        <el-input
          id="email"
          v-model="email"
          type="email"
          autocomplete="username"
          size="large"
          placeholder="you@agency.test"
        />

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

        <p v-if="fieldError || auth.error" class="login__error" role="alert">
          {{ fieldError || auth.error }}
        </p>

        <el-button type="primary" size="large" native-type="submit" :loading="auth.loading" class="login__submit">
          Sign in
        </el-button>

        <p v-if="mockMode" class="login__demo al-caption">
          Preview build · simulated fixture data, no live API. Demo accounts: admin@, analyst@ or
          viewer@northwind.test · password AdLedger!2026
        </p>
      </form>
    </section>
  </div>
</template>

<style scoped>
.login {
  min-height: 100vh;
  display: grid;
  grid-template-columns: minmax(360px, 46%) 1fr;
  background: var(--al-page);
}

.login__panel {
  background: var(--al-sidebar);
  color: #e2e8f0;
  display: flex;
  align-items: center;
  padding: 64px;
}

.login__panel-inner {
  max-width: 460px;
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.login__mark {
  font-size: 15px;
  font-weight: 700;
  letter-spacing: 0.02em;
  color: #ffffff;
}

.login__headline {
  font-size: 32px;
  line-height: 40px;
  font-weight: 600;
  letter-spacing: -0.02em;
  color: #ffffff;
}

.login__sentence {
  color: #cbd5e1;
  font-size: 15px;
  line-height: 24px;
}

.login__points {
  margin: 8px 0 0;
  padding: 0;
  list-style: none;
  display: flex;
  flex-direction: column;
  gap: 10px;
  color: #cbd5e1;
  font-size: 13px;
}

.login__points li {
  padding-left: 18px;
  position: relative;
}

.login__points li::before {
  content: '';
  position: absolute;
  left: 0;
  top: 7px;
  width: 7px;
  height: 7px;
  border-radius: 2px;
  background: var(--al-primary);
}

.login__form-wrap {
  display: grid;
  place-items: center;
  padding: 32px;
}

.login__card {
  width: 400px;
  max-width: 100%;
  padding: 32px;
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.login__label {
  font-size: 13px;
  font-weight: 500;
  color: var(--al-text);
  margin-top: 8px;
}

.login__submit {
  margin-top: 12px;
  width: 100%;
}

.login__error {
  color: var(--al-danger);
  font-size: 13px;
}

.login__demo {
  margin-top: 8px;
  line-height: 18px;
}

@media (max-width: 767px) {
  .login {
    grid-template-columns: 1fr;
  }

  .login__panel {
    display: none;
  }

  .login__form-wrap {
    padding: 16px;
  }

  .login__card {
    padding: 24px;
  }
}
</style>
