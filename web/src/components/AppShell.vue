<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ChatDotRound, Coin, DataLine, Menu, Share, TrendCharts, Warning } from '@element-plus/icons-vue'
import { useAuthStore } from '../stores/auth'
import { useLiveStore } from '../stores/live'
import type { AppUser } from '../api/types'
import LiveBadge from './LiveBadge.vue'

type Role = AppUser['role']

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const live = useLiveStore()
const drawerOpen = ref(false)

const nav: Array<{ to: string; label: string; icon: unknown; roles: Role[] }> = [
  { to: '/overview', label: 'Overview', icon: TrendCharts, roles: ['Admin', 'Analyst', 'Viewer'] },
  { to: '/campaigns', label: 'Campaigns', icon: DataLine, roles: ['Admin', 'Analyst', 'Viewer'] },
  { to: '/attribution', label: 'Attribution', icon: Share, roles: ['Admin', 'Analyst', 'Viewer'] },
  { to: '/anomalies', label: 'Anomalies', icon: Warning, roles: ['Admin', 'Analyst'] },
  { to: '/sources', label: 'Data sources', icon: Coin, roles: ['Admin'] },
  { to: '/assistant', label: 'Assistant', icon: ChatDotRound, roles: ['Admin', 'Analyst'] },
]

const visibleNav = computed(() =>
  nav.filter((item) => auth.role !== null && item.roles.includes(auth.role)),
)

const roleBadge = computed<{ label: string; type: 'primary' | 'success' | 'info' } | null>(() => {
  if (auth.role === 'Admin') return { label: 'Admin · Ops', type: 'primary' }
  if (auth.role === 'Analyst') return { label: 'Analyst', type: 'success' }
  if (auth.role === 'Viewer') return { label: 'Executive Read-Only', type: 'info' }
  return null
})

const pageTitle = computed(() => (route.meta.title as string | undefined) ?? 'AdLedger')
const simulated = import.meta.env.VITE_USE_MOCKS === 'true'
const initial = computed(() => (auth.user?.email ?? '?').charAt(0).toUpperCase())
const footerLabel = computed(() =>
  simulated ? 'Mock mode · fixture data' : `Live SQL · v${live.dataVersion ?? 0}`,
)

onMounted(() => {
  live.start()
  document.addEventListener('visibilitychange', onVisibility)
})

onBeforeUnmount(() => {
  live.stop()
  document.removeEventListener('visibilitychange', onVisibility)
})

function onVisibility(): void {
  if (document.hidden) live.pause()
  else live.resume()
}

function isActive(path: string): boolean {
  return route.path === path || route.path.startsWith(`${path}/`)
}

watch(
  () => route.fullPath,
  () => {
    drawerOpen.value = false
  },
)

async function signOut(): Promise<void> {
  await auth.logout()
  await router.push('/login')
}
</script>

<template>
  <div class="shell">
    <a class="al-skip-link" href="#main-content">Skip to content</a>

    <aside class="sidebar" :class="{ 'sidebar--open': drawerOpen }" aria-label="Main navigation">
      <div class="sidebar__brand">
        <span class="sidebar__mark" aria-hidden="true">AL</span>
        <div>
          <p class="sidebar__name">AdLedger</p>
          <p class="sidebar__tagline">Media analytics</p>
        </div>
      </div>

      <nav class="sidebar__nav">
        <RouterLink
          v-for="item in visibleNav"
          :key="item.to"
          :to="item.to"
          class="sidebar__link"
          :class="{ 'sidebar__link--active': isActive(item.to) }"
          :aria-current="isActive(item.to) ? 'page' : undefined"
        >
          <el-icon :size="16"><component :is="item.icon" /></el-icon>
          <span>{{ item.label }}</span>
        </RouterLink>
      </nav>

      <p class="sidebar__footer al-caption">{{ footerLabel }}</p>
    </aside>

    <div v-if="drawerOpen" class="backdrop" @click="drawerOpen = false" />

    <div class="main">
      <header class="topbar">
        <div class="topbar__left">
          <el-button class="topbar__menu" text aria-label="Open navigation" @click="drawerOpen = true">
            <el-icon :size="20"><Menu /></el-icon>
          </el-button>
          <h2 class="topbar__title">{{ pageTitle }}</h2>
        </div>

        <div class="topbar__right">
          <span v-if="simulated" class="topbar__sim">
            <el-tag size="small" type="info" effect="plain" round>Simulated data</el-tag>
          </span>
          <span v-if="roleBadge" class="topbar__role">
            <el-tag size="small" :type="roleBadge.type" effect="light" round>{{ roleBadge.label }}</el-tag>
          </span>
          <LiveBadge />
          <span class="topbar__tenant al-caption">{{ auth.tenantName }}</span>
          <el-dropdown trigger="click">
            <button type="button" class="topbar__user" aria-label="User menu">
              <span class="topbar__avatar" aria-hidden="true">{{ initial }}</span>
              <span class="topbar__email">{{ auth.user?.email }}</span>
            </button>
            <template #dropdown>
              <el-dropdown-menu>
                <el-dropdown-item disabled>{{ auth.user?.role }} · {{ auth.tenantName }}</el-dropdown-item>
                <el-dropdown-item divided @click="signOut">Sign out</el-dropdown-item>
              </el-dropdown-menu>
            </template>
          </el-dropdown>
        </div>
      </header>

      <main id="main-content" class="content">
        <slot />
      </main>
    </div>
  </div>
</template>

<style scoped>
.shell {
  min-height: 100vh;
  background: var(--al-page);
}

.sidebar {
  position: fixed;
  inset: 0 auto 0 0;
  width: var(--al-sidebar-width);
  background: var(--al-sidebar);
  color: var(--al-sidebar-text);
  display: flex;
  flex-direction: column;
  padding: 20px 12px;
  z-index: 30;
}

.sidebar__brand {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 4px 8px 20px;
}

.sidebar__mark {
  display: grid;
  place-items: center;
  width: 34px;
  height: 34px;
  border-radius: 9px;
  background: var(--al-sidebar-active);
  color: #ffffff;
  font-size: 13px;
  font-weight: 700;
  letter-spacing: 0.02em;
}

.sidebar__name {
  color: #ffffff;
  font-weight: 600;
  font-size: 15px;
  letter-spacing: -0.01em;
}

.sidebar__tagline {
  font-size: 11px;
  line-height: 16px;
  color: #94a3b8;
}

.sidebar__nav {
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.sidebar__link {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 9px 12px;
  border-radius: 8px;
  color: var(--al-sidebar-text);
  font-size: 14px;
  transition: background-color var(--al-motion), color var(--al-motion);
}

.sidebar__link:hover {
  background: rgba(255, 255, 255, 0.06);
  color: #ffffff;
  text-decoration: none;
}

.sidebar__link--active {
  background: var(--al-sidebar-active);
  color: #ffffff;
}

.sidebar__footer {
  margin-top: auto;
  padding: 12px 12px 4px;
  color: #64748b;
}

.main {
  margin-left: var(--al-sidebar-width);
  min-height: 100vh;
  display: flex;
  flex-direction: column;
}

.topbar {
  position: sticky;
  top: 0;
  z-index: 20;
  height: var(--al-topbar-height);
  padding: 0 24px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  background: var(--al-surface);
  border-bottom: 1px solid var(--al-border);
  overflow: hidden;
}

.topbar__left,
.topbar__right {
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
}

.topbar__menu {
  display: none;
}

.topbar__title {
  font-size: 14px;
  font-weight: 600;
  color: var(--al-text);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
  min-width: 0;
}

.topbar__tenant {
  max-width: 180px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.topbar__user {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 4px 8px 4px 4px;
  border: 1px solid var(--al-border);
  border-radius: 999px;
  background: var(--al-surface);
  cursor: pointer;
  color: var(--al-text);
  font-size: 13px;
}

.topbar__avatar {
  display: grid;
  place-items: center;
  width: 24px;
  height: 24px;
  border-radius: 50%;
  background: var(--al-tint);
  color: var(--al-primary);
  font-size: 11px;
  font-weight: 700;
}

.topbar__email {
  max-width: 180px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.content {
  flex: 1;
  width: 100%;
  max-width: var(--al-content-max);
  padding: 24px;
  margin: 0 auto;
  display: flex;
  flex-direction: column;
  gap: 24px;
}

.backdrop {
  position: fixed;
  inset: 0;
  background: rgba(15, 23, 42, 0.4);
  z-index: 25;
}

@media (max-width: 1023px) {
  .topbar__email,
  .topbar__tenant,
  .topbar__role {
    display: none;
  }
}

@media (max-width: 767px) {
  .sidebar {
    transform: translateX(-100%);
    transition: transform var(--al-motion);
  }

  .sidebar--open {
    transform: translateX(0);
  }

  .main {
    margin-left: 0;
  }

  .topbar {
    padding: 0 8px;
    gap: 6px;
  }

  .topbar__left {
    flex: 1;
    min-width: 0;
    gap: 6px;
  }

  .topbar__right {
    gap: 6px;
    flex: 0 0 auto;
  }

  .topbar__sim {
    display: none;
  }

  .topbar__menu {
    display: inline-flex;
  }

  .topbar__user {
    padding: 4px;
    border-color: transparent;
  }

  .content {
    padding: 16px;
    gap: 16px;
  }
}
</style>
