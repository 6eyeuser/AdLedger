<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import PageHeader from '../components/PageHeader.vue'
import DataTable, { type Column } from '../components/DataTable.vue'
import StateBlock from '../components/StateBlock.vue'
import { useUsersStore } from '../stores/users'

const users = useUsersStore()

const email = ref('')
const password = ref('')
const role = ref<'Analyst' | 'Viewer'>('Analyst')
const fieldError = ref('')
const success = ref('')

const columns: Column[] = [
  { key: 'email', label: 'Email' },
  { key: 'role', label: 'Role', width: '120px' },
]

const rows = computed(() =>
  users.items.map((user) => ({ id: user.userId, email: user.email, role: user.role })),
)

const roleSummary = computed(() => {
  const analysts = users.items.filter((user) => user.role === 'Analyst').length
  const viewers = users.items.filter((user) => user.role === 'Viewer').length
  return `${analysts} analyst${analysts === 1 ? '' : 's'} · ${viewers} viewer${viewers === 1 ? '' : 's'}`
})

onMounted(() => {
  void users.load()
})

async function submit(): Promise<void> {
  fieldError.value = ''
  success.value = ''
  users.clearCreateError()

  const address = email.value.trim()
  if (!address) {
    fieldError.value = 'Enter an email address.'
    return
  }
  if (password.value.length < 8) {
    fieldError.value = 'Password must be at least 8 characters.'
    return
  }

  const created = await users.create({ email: address, password: password.value, role: role.value })
  if (!created) return

  success.value = `${created.email} can now sign in as ${created.role}.`
  email.value = ''
  password.value = ''
  role.value = 'Analyst'
}
</script>

<template>
  <PageHeader title="Settings" subtitle="Manage who can access this workspace">
    <template #actions>
      <span class="admin-pill">Admin only</span>
    </template>
  </PageHeader>

  <div class="settings">
    <div class="al-card settings__form">
      <div class="settings__heading">
        <h2 class="settings__title">Add a team member</h2>
        <p class="settings__caption">
          Analysts explore reports, anomalies and the assistant. Viewers get read-only reporting access.
        </p>
      </div>

      <form class="settings__fields" novalidate @submit.prevent="submit">
        <label class="settings__field">
          <span class="settings__label">Email</span>
          <el-input v-model="email" type="email" autocomplete="off" placeholder="name@company.com" />
        </label>

        <label class="settings__field">
          <span class="settings__label">Password</span>
          <el-input
            v-model="password"
            type="password"
            show-password
            autocomplete="new-password"
            placeholder="At least 8 characters"
          />
        </label>

        <div class="settings__field">
          <span class="settings__label">Role</span>
          <div class="role-toggle" role="group" aria-label="Role">
            <button
              v-for="option in ['Analyst', 'Viewer'] as const"
              :key="option"
              type="button"
              class="role-toggle__option"
              :class="{ 'role-toggle__option--active': role === option }"
              :aria-pressed="role === option"
              @click="role = option"
            >
              {{ option }}
            </button>
          </div>
        </div>

        <div class="settings__actions">
          <el-button type="primary" native-type="submit" :loading="users.creating">Create account</el-button>
        </div>
      </form>

      <p v-if="fieldError || users.createError" class="settings__error" role="alert">
        {{ fieldError || users.createError }}
      </p>
      <p v-else-if="success" class="settings__success" role="status">{{ success }}</p>

      <div class="settings__note">
        <span class="settings__note-icon" aria-hidden="true">i</span>
        <span>Accounts are created inside this tenant only, without email verification.</span>
      </div>
    </div>

    <div class="al-card settings__table">
      <div class="settings__table-head">
        <div>
          <h2 class="settings__title">People in this workspace</h2>
          <p class="settings__caption">{{ users.items.length }} account{{ users.items.length === 1 ? '' : 's' }} · {{ roleSummary }}</p>
        </div>
      </div>

      <StateBlock v-if="users.loading" variant="loading" />
      <StateBlock
        v-else-if="users.error"
        variant="error"
        title="Could not load the team"
        :message="users.error"
        @retry="users.load()"
      />
      <DataTable
        v-else
        :columns="columns"
        :rows="rows"
        caption="Accounts in this tenant"
        row-key="id"
        empty-text="No accounts yet"
      >
        <template #cell-email="{ value }">
          <span class="settings__email">{{ value }}</span>
        </template>
        <template #cell-role="{ value }">
          <span class="role-chip" :class="`role-chip--${String(value).toLowerCase()}`">{{ value }}</span>
        </template>
      </DataTable>
    </div>
  </div>
</template>

<style scoped>
.admin-pill {
  font-size: 11px;
  font-weight: 600;
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border: 1px solid rgba(51, 153, 255, 0.3);
  padding: 4px 10px;
  border-radius: 999px;
}

.settings {
  display: grid;
  grid-template-columns: minmax(0, 360px) minmax(0, 1fr);
  gap: 12px;
  align-items: start;
}

.settings__form {
  padding: 16px;
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.settings__heading {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.settings__title {
  font-size: 13.5px;
  font-weight: 600;
  letter-spacing: -0.01em;
  color: var(--al-text);
}

.settings__caption {
  font-size: 11px;
  line-height: 16px;
  color: var(--al-muted-dim);
}

.settings__fields {
  display: flex;
  flex-direction: column;
  gap: 10px;
}

.settings__field {
  display: flex;
  flex-direction: column;
  gap: 5px;
  min-width: 0;
}

.settings__label {
  font-size: 11px;
  font-weight: 600;
  color: var(--al-muted);
}

.role-toggle {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 4px;
  padding: 3px;
  border-radius: 9px;
  border: 1px solid var(--al-border-solid);
  background: var(--al-page);
}

.role-toggle__option {
  padding: 6px 8px;
  border-radius: 6px;
  border: 1px solid transparent;
  background: transparent;
  color: var(--al-muted);
  font-size: 12px;
  font-weight: 600;
  cursor: pointer;
  transition: background-color var(--al-motion), border-color var(--al-motion), color var(--al-motion);
}

.role-toggle__option:hover {
  color: var(--al-text);
}

.role-toggle__option--active {
  background: var(--al-accent-soft);
  border-color: var(--al-accent);
  color: var(--al-accent);
}

.settings__actions {
  display: flex;
  margin-top: 4px;
}

.settings__actions :deep(.el-button) {
  width: 100%;
}

.settings__error {
  font-size: 11.5px;
  line-height: 17px;
  padding: 8px 10px;
  border-radius: 8px;
  color: var(--al-danger);
  background: var(--al-danger-soft);
  border: 1px solid rgba(248, 113, 113, 0.3);
}

.settings__success {
  font-size: 11.5px;
  line-height: 17px;
  padding: 8px 10px;
  border-radius: 8px;
  color: var(--al-success);
  background: var(--al-success-soft);
  border: 1px solid var(--al-success-line);
}

.settings__note {
  display: flex;
  align-items: flex-start;
  gap: 7px;
  font-size: 10.5px;
  line-height: 15px;
  color: var(--al-muted-dim);
  border-top: 1px solid var(--al-border-solid);
  padding-top: 12px;
}

.settings__note-icon {
  display: grid;
  place-items: center;
  width: 14px;
  height: 14px;
  flex: 0 0 auto;
  border-radius: 50%;
  border: 1px solid var(--al-border-strong);
  font-size: 9px;
  font-weight: 700;
}

.settings__table {
  padding: 14px 12px 8px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  overflow: hidden;
  min-width: 0;
}

.settings__table-head {
  padding: 0 4px 4px;
}

.settings__email {
  font-size: 12.5px;
}

.role-chip {
  display: inline-flex;
  align-items: center;
  height: 20px;
  padding: 0 9px;
  border-radius: 999px;
  font-size: 10.5px;
  font-weight: 600;
  border: 1px solid transparent;
}

.role-chip--admin {
  color: var(--al-accent);
  background: var(--al-accent-soft);
  border-color: rgba(51, 153, 255, 0.3);
}

.role-chip--analyst {
  color: var(--al-success);
  background: var(--al-success-soft);
  border-color: var(--al-success-line);
}

.role-chip--viewer {
  color: var(--al-muted);
  background: rgba(157, 168, 183, 0.1);
  border-color: rgba(157, 168, 183, 0.2);
}

@media (max-width: 1100px) {
  .settings {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
