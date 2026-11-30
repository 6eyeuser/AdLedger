<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { ChatDotRound, Coin, DataLine, Menu, Setting, Share, TrendCharts, Warning } from '@element-plus/icons-vue'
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
  { to: '/settings', label: 'Settings', icon: Setting, roles: ['Admin'] },
]

const visibleNav = computed(() =>
  nav.filter((item) => auth.role !== null && item.roles.includes(auth.role)),
)

const pageTitle = computed(() => (route.meta.title as string | undefined) ?? 'AdNexus')
const simulated = import.meta.env.VITE_USE_MOCKS === 'true'
const footerLabel = computed(() =>
  simulated ? 'Mock mode · fixture data' : `SQL · v${live.dataVersion ?? 0}`,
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
        <span class="sidebar__name">AdNexus</span>
        <span class="sidebar__tagline">{{ auth.tenantName || 'Workspace' }}</span>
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
          <el-icon :size="15"><component :is="item.icon" /></el-icon>
          <span>{{ item.label }}</span>
        </RouterLink>
      </nav>

      <p class="sidebar__footer">{{ footerLabel }}</p>
    </aside>

    <div v-if="drawerOpen" class="backdrop" @click="drawerOpen = false" />

    <div class="main">
      <header class="topbar">
        <div class="topbar__left">
          <el-button class="topbar__menu" text aria-label="Open navigation" @click="drawerOpen = true">
            <el-icon :size="18"><Menu /></el-icon>
          </el-button>
          <h1 class="topbar__title">{{ pageTitle }}</h1>
        </div>

        <div class="topbar__right">
          <span v-if="simulated" class="topbar__tag">Simulated</span>
          <span v-if="auth.role" class="topbar__tag">{{ auth.role }}</span>
          <LiveBadge />
          <el-dropdown trigger="click">
            <button type="button" class="topbar__user" aria-label="User menu">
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
  background: var(--al-surface);
  color: var(--al-muted);
  border-right: 1px solid var(--al-border);
  display: flex;
  flex-direction: column;
  padding: 16px 10px;
  z-index: 30;
}

.sidebar__brand {
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 4px 10px 16px;
  margin-bottom: 8px;
  border-bottom: 1px solid var(--al-border);
}

.sidebar__name {
  color: var(--al-text);
  font-weight: 650;
  font-size: 15px;
  letter-spacing: -0.02em;
}

.sidebar__tagline {
  font-size: 11px;
  line-height: 16px;
  color: var(--al-muted);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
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
  padding: 8px 10px;
  border-radius: 8px;
  color: var(--al-muted);
  font-size: 13px;
  font-weight: 500;
  text-decoration: none;
  transition: background-color var(--al-motion), color var(--al-motion);
}

.sidebar__link:hover {
  background: var(--al-tint);
  color: var(--al-text);
}

.sidebar__link--active {
  background: var(--al-accent-soft);
  color: var(--al-accent-strong);
  font-weight: 600;
}

.sidebar__footer {
  margin-top: auto;
  padding: 12px 10px 4px;
  border-top: 1px solid var(--al-border);
  font-size: 11px;
  color: var(--al-muted);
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
  letter-spacing: -0.01em;
  color: var(--al-text);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.topbar__tag {
  font-size: 11px;
  color: var(--al-muted);
  padding: 2px 6px;
  border: 1px solid var(--al-border);
  border-radius: 999px;
  background: var(--al-page);
}

.topbar__user {
  display: inline-flex;
  align-items: center;
  padding: 4px 8px;
  border: 1px solid var(--al-border);
  border-radius: 999px;
  background: var(--al-surface);
  cursor: pointer;
  color: var(--al-text);
  font-size: 12px;
}

.topbar__user:hover {
  border-color: var(--al-border-strong);
  background: var(--al-tint);
}

.topbar__email {
  max-width: 200px;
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
  gap: 20px;
}

.backdrop {
  position: fixed;
  inset: 0;
  background: rgba(17, 17, 17, 0.35);
  z-index: 25;
}

@media (max-width: 1023px) {
  .topbar__email,
  .topbar__tag {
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
    padding: 0 12px;
    gap: 8px;
  }

  .topbar__menu {
    display: inline-flex;
  }

  .content {
    padding: 16px;
    gap: 16px;
  }
}
</style>
