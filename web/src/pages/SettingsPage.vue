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
  { key: 'role', label: 'Role', width: '140px' },
]

const rows = computed(() =>
  users.items.map((user) => ({ id: user.userId, email: user.email, role: user.role })),
)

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
      <el-tag size="small" type="info" effect="plain" round>Admin only</el-tag>
    </template>
  </PageHeader>

  <div class="settings">
    <div class="al-card settings__form">
      <div class="settings__heading">
        <h2 class="al-section-title">Add a team member</h2>
        <p class="al-caption">
          Analysts can explore reports, anomalies and the assistant. Viewers have read-only reporting access.
        </p>
      </div>

      <form class="settings__grid" novalidate @submit.prevent="submit">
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

        <label class="settings__field">
          <span class="settings__label">Role</span>
          <el-select v-model="role" class="settings__select">
            <el-option label="Analyst" value="Analyst" />
            <el-option label="Viewer" value="Viewer" />
          </el-select>
        </label>

        <div class="settings__actions">
          <el-button type="primary" native-type="submit" :loading="users.creating">Create account</el-button>
        </div>
      </form>

      <p v-if="fieldError || users.createError" class="settings__error" role="alert">
        {{ fieldError || users.createError }}
      </p>
      <p v-else-if="success" class="settings__success" role="status">{{ success }}</p>
    </div>

    <div class="al-card settings__table">
      <div class="settings__heading">
        <h2 class="al-section-title">People in this workspace</h2>
        <p class="al-caption">{{ users.items.length }} account{{ users.items.length === 1 ? '' : 's' }}</p>
      </div>

      <StateBlock v-if="users.loading" variant="loading" />
      <StateBlock v-else-if="users.error" variant="error" :title="'Could not load the team'" :message="users.error" @retry="users.load()" />
      <DataTable
        v-else
        :columns="columns"
        :rows="rows"
        caption="Accounts in this tenant"
        row-key="id"
        empty-text="No accounts yet"
      />
    </div>
  </div>
</template>

<style scoped>
.settings {
  display: grid;
  gap: 20px;
}

.settings__form {
  padding: 20px;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.settings__heading {
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.settings__grid {
  display: grid;
  grid-template-columns: minmax(0, 1.4fr) minmax(0, 1fr) minmax(0, 0.8fr) auto;
  gap: 12px;
  align-items: end;
}

.settings__field {
  display: flex;
  flex-direction: column;
  gap: 6px;
  min-width: 0;
}

.settings__label {
  font-size: 12px;
  font-weight: 500;
  color: var(--al-text);
}

.settings__select {
  width: 100%;
}

.settings__actions {
  display: flex;
}

.settings__error {
  font-size: 12px;
  line-height: 18px;
  color: var(--al-danger);
}

.settings__success {
  font-size: 12px;
  line-height: 18px;
  color: var(--al-success);
}

.settings__table {
  padding: 8px 12px 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.settings__table .settings__heading {
  padding: 8px 8px 0;
}

@media (max-width: 1023px) {
  .settings__grid {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  }

  .settings__actions {
    grid-column: 1 / -1;
  }
}

@media (max-width: 600px) {
  .settings__grid {
    grid-template-columns: minmax(0, 1fr);
  }
}
</style>
