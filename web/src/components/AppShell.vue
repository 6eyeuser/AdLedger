<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import {
  ChatDotRound,
  Coin,
  DataLine,
  Menu,
  Setting,
  Share,
  SwitchButton,
  TrendCharts,
  Warning,
} from '@element-plus/icons-vue'
import { useAuthStore } from '../stores/auth'
import { useLiveStore } from '../stores/live'
import type { AppUser } from '../api/types'
import LiveBadge from './LiveBadge.vue'
import Galaxy from './Galaxy.vue'

type Role = AppUser['role']
type NavItem = { to: string; label: string; icon: unknown; roles: Role[] }

const route = useRoute()
const router = useRouter()
const auth = useAuthStore()
const live = useLiveStore()
const drawerOpen = ref(false)

const groups: Array<{ label: string; items: NavItem[] }> = [
  {
    label: 'Analytics',
    items: [
      { to: '/overview', label: 'Overview', icon: TrendCharts, roles: ['Admin', 'Analyst', 'Viewer'] },
      { to: '/campaigns', label: 'Campaigns', icon: DataLine, roles: ['Admin', 'Analyst', 'Viewer'] },
    ],
  },
  {
    label: 'Intelligence',
    items: [
      { to: '/attribution', label: 'Attribution', icon: Share, roles: ['Admin', 'Analyst', 'Viewer'] },
      { to: '/anomalies', label: 'Anomalies', icon: Warning, roles: ['Admin', 'Analyst'] },
      { to: '/assistant', label: 'Assistant', icon: ChatDotRound, roles: ['Admin', 'Analyst'] },
    ],
  },
  {
    label: 'Administration',
    items: [
      { to: '/sources', label: 'Data sources', icon: Coin, roles: ['Admin'] },
      { to: '/settings', label: 'Settings', icon: Setting, roles: ['Admin'] },
    ],
  },
]

const visibleGroups = computed(() =>
  groups
    .map((group) => ({
      label: group.label,
      items: group.items.filter((item) => auth.role !== null && item.roles.includes(auth.role)),
    }))
    .filter((group) => group.items.length > 0),
)

const pageTitle = computed(() => (route.meta.title as string | undefined) ?? 'AdNexus')
const simulated = import.meta.env.VITE_USE_MOCKS === 'true'
const tenant = computed(() => auth.tenantName || 'Northwind Media')
const initial = computed(() => (auth.user?.email ?? '?').charAt(0).toUpperCase())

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

    <!-- Galaxy background behind the authenticated app -->
    <div class="shell__bg" aria-hidden="true">
      <Galaxy
        :density="0.25"
        :glow-intensity="0.3"
        :flare-intensity="1"
        :star-speed="0.25"
        :mouse-repulsion="true"
        :click-warp="true"
      />
    </div>

    <aside class="sidebar" :class="{ 'sidebar--open': drawerOpen }" aria-label="Main navigation">
      <div class="sidebar__brand">
        <span class="brand__mark" aria-hidden="true">
          <svg viewBox="0 0 32 32" width="30" height="30" role="presentation">
            <defs>
              <linearGradient id="adnexus-mark" x1="0" y1="0" x2="1" y2="1">
                <stop offset="0%" stop-color="#66b2ff" />
                <stop offset="100%" stop-color="#007fff" />
              </linearGradient>
            </defs>
            <rect x="1" y="1" width="30" height="30" rx="9" fill="url(#adnexus-mark)" />
            <path d="M10 22.5 16 9l6 13.5" fill="none" stroke="#fff" stroke-width="2.1" stroke-linecap="round" stroke-linejoin="round" />
            <path d="M12.8 18h6.4" stroke="#fff" stroke-width="2.1" stroke-linecap="round" opacity="0.85" />
          </svg>
        </span>
        <div class="brand__text">
          <div class="brand__name-row">
            <span class="brand__name">AdNexus</span>
            <span class="brand__version">v1</span>
          </div>
          <span class="brand__tenant">{{ tenant }}</span>
        </div>
      </div>

      <nav class="sidebar__nav" v-specular>
        <div v-for="(group, gi) in visibleGroups" :key="group.label" class="nav-group">
          <!-- section header -->
          <div class="nav-group__header">
            <p class="nav-group__label">{{ group.label }}</p>
            <div v-if="gi > 0" class="nav-group__divider" aria-hidden="true" />
          </div>

          <div class="nav-group__items">
            <RouterLink
              v-for="item in group.items"
              :key="item.to"
              :to="item.to"
              class="sidebar__link glass-card"
              :class="{ 'sidebar__link--active': isActive(item.to) }"
              :aria-current="isActive(item.to) ? 'page' : undefined"
            >
              <span class="sidebar__link-icon" aria-hidden="true">
                <el-icon :size="15"><component :is="item.icon" /></el-icon>
              </span>
              <span class="sidebar__link-label">{{ item.label }}</span>
            </RouterLink>
          </div>
        </div>
      </nav>

      <div class="sidebar__footer glass-card">
        <span class="sidebar__status" aria-hidden="true" />
        <span>SQL · RLS Active</span>
      </div>
    </aside>

    <div v-if="drawerOpen" class="backdrop" @click="drawerOpen = false" />

    <div class="main">
      <header class="topbar glass-card">
        <div class="topbar__left">
          <el-button class="topbar__menu" text aria-label="Open navigation" @click="drawerOpen = true">
            <el-icon :size="18"><Menu /></el-icon>
          </el-button>
          <p class="crumbs">
            <span class="crumbs__root">Pages</span>
            <span class="crumbs__sep" aria-hidden="true">/</span>
            <span class="crumbs__current">{{ pageTitle }}</span>
          </p>
        </div>

        <div class="topbar__right">
          <span v-if="simulated" class="pill pill--muted">Simulated</span>
          <span v-if="auth.role" class="pill pill--role">{{ auth.role }}</span>
          <LiveBadge />
          <span class="user-chip" :title="auth.user?.email">
            <span class="user-chip__avatar" aria-hidden="true">{{ initial }}</span>
            <span class="user-chip__email">{{ auth.user?.email }}</span>
          </span>
          <el-button class="topbar__logout" size="small" :icon="SwitchButton" @click="signOut">Logout</el-button>
        </div>
      </header>

      <main id="main-content" class="content" v-specular>
        <slot />
      </main>
    </div>
  </div>
</template>

<style scoped>
.shell {
  min-height: 100vh;
  background: var(--al-page);
  position: relative;
}

.shell__bg {
  position: fixed;
  inset: 0;
  z-index: 0;
  pointer-events: none;
  overflow: hidden;
}

/* ------------------------------------------------------------------ sidebar */
.sidebar {
  position: fixed;
  inset: 0 auto 0 0;
  width: var(--al-sidebar-width);
  background: rgba(11, 15, 22, 0.72);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
  border-right: 1px solid rgba(194, 224, 255, 0.08);
  display: flex;
  flex-direction: column;
  padding: 14px 12px 12px;
  z-index: 30;
}

.sidebar__brand {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 2px 6px 14px;
  border-bottom: 1px solid rgba(194, 224, 255, 0.08);
}

.brand__mark {
  display: grid;
  place-items: center;
  width: 30px;
  height: 30px;
  flex: 0 0 auto;
  filter: drop-shadow(0 0 12px rgba(51, 153, 255, 0.28));
}

.brand__text {
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 1px;
}

.brand__name-row {
  display: flex;
  align-items: center;
  gap: 6px;
}

.brand__name {
  color: #fff;
  font-weight: 700;
  font-size: 15px;
  letter-spacing: -0.025em;
}

.brand__version {
  font-size: 10px;
  line-height: 14px;
  font-weight: 600;
  color: var(--al-muted-dim);
  padding: 0 5px;
  border: 1px solid var(--al-border-strong);
  border-radius: 999px;
}

.brand__tenant {
  font-size: 11px;
  line-height: 15px;
  color: var(--al-muted-dim);
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.sidebar__nav {
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding-top: 14px;
  overflow-y: auto;
  flex: 1;
}

.nav-group {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.nav-group__header {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 0 2px;
}

.nav-group__label {
  font-size: 10px;
  line-height: 14px;
  font-weight: 700;
  letter-spacing: 0.12em;
  text-transform: uppercase;
  color: #55606e;
  padding: 0;
}

.nav-group__divider {
  flex: 1;
  height: 1px;
  background: rgba(194, 224, 255, 0.07);
}

.nav-group__items {
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding-left: 10px;
  border-left: 1px solid rgba(194, 224, 255, 0.08);
}

.sidebar__link {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 9px 12px;
  border-radius: 8px;
  border: 1px solid rgba(194, 224, 255, 0.08);
  background: rgba(17, 22, 29, 0.55);
  color: #c7d2e0;
  font-size: 13px;
  font-weight: 500;
  text-decoration: none;
  isolation: isolate;
  transition: background 180ms ease, border-color 180ms ease, box-shadow 180ms ease, color 180ms ease;
}

/* Liquid-glass specular sheen tracked through --mx / --my. */
.sidebar__link::after {
  content: '';
  position: absolute;
  inset: 0;
  border-radius: inherit;
  pointer-events: none;
  background: radial-gradient(
    140px circle at var(--mx, 50%) var(--my, 50%),
    rgba(255, 255, 255, 0.14),
    transparent 70%
  );
  opacity: 0;
  transition: opacity 180ms ease;
}

.sidebar__link:hover {
  background: linear-gradient(135deg, rgba(51, 153, 255, 0.16) 0%, rgba(255, 255, 255, 0.06) 100%);
  -webkit-backdrop-filter: blur(10px) saturate(140%);
  backdrop-filter: blur(10px) saturate(140%);
  border-color: rgba(51, 153, 255, 0.42);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.18),
    0 4px 16px rgba(0, 127, 255, 0.16);
  color: #ffffff;
}

.sidebar__link:hover::after {
  opacity: 1;
}

.sidebar__link--active {
  background: rgba(51, 153, 255, 0.14);
  color: #ffffff;
  font-weight: 600;
  border-color: rgba(51, 153, 255, 0.4);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 0 0 1px rgba(51, 153, 255, 0.4),
    0 0 22px rgba(51, 153, 255, 0.16);
}

.sidebar__link--active::before {
  content: '';
  position: absolute;
  left: -12px;
  top: 9px;
  bottom: 9px;
  width: 2px;
  border-radius: 2px;
  background: var(--al-accent);
  box-shadow: 0 0 10px rgba(51, 153, 255, 0.6);
}

.sidebar__link-icon {
  display: grid;
  place-items: center;
  width: 18px;
  height: 18px;
  flex: 0 0 auto;
  color: var(--al-muted-dim);
  transition: color var(--al-motion);
}

.sidebar__link--active .sidebar__link-icon {
  color: #66b2ff;
}

.sidebar__link-label {
  position: relative;
  z-index: 1;
  color: inherit;
  font-size: 13px;
  font-weight: 500;
}

.sidebar__link--active .sidebar__link-label {
  font-weight: 600;
}

.sidebar__footer {
  margin-top: auto;
  display: flex;
  align-items: center;
  gap: 7px;
  padding: 11px 8px 2px;
  border-top: 1px solid rgba(194, 224, 255, 0.08);
  font-size: 11px;
  color: var(--al-muted-dim);
  overflow: hidden;
}

.sidebar__status {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: var(--al-success);
  box-shadow: 0 0 8px rgba(52, 211, 153, 0.6);
  flex: 0 0 auto;
}

/* ------------------------------------------------------------------- topbar */
.main {
  margin-left: var(--al-sidebar-width);
  min-height: 100vh;
  display: flex;
  flex-direction: column;
  position: relative;
  z-index: 1;
}

.topbar {
  position: sticky;
  top: 0;
  z-index: 20;
  height: var(--al-topbar-height);
  padding: 0 22px;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  border-bottom: 1px solid rgba(194, 224, 255, 0.08);
  backdrop-filter: blur(12px) saturate(135%);
  -webkit-backdrop-filter: blur(12px) saturate(135%);
  background: rgba(13, 17, 23, 0.78);
}

.topbar__left,
.topbar__right {
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
}

.topbar__menu {
  display: none;
  border-radius: 8px;
}

.crumbs {
  display: flex;
  align-items: center;
  gap: 7px;
  font-size: 13px;
  min-width: 0;
  padding: 3px 6px;
  border-radius: 8px;
  background: rgba(255, 255, 255, 0.03);
  border: 1px solid rgba(194, 224, 255, 0.06);
}

.crumbs__root {
  color: var(--al-muted-dim);
  font-weight: 500;
}

.crumbs__sep {
  color: #3a4553;
}

.crumbs__current {
  color: var(--al-text);
  font-weight: 600;
  letter-spacing: -0.01em;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}

.pill {
  font-size: 11px;
  line-height: 20px;
  font-weight: 600;
  padding: 0 9px;
  border-radius: 999px;
  border: 1px solid var(--al-border-strong);
  color: var(--al-muted);
  background: var(--al-surface-raised);
  white-space: nowrap;
  height: 22px;
  display: inline-flex;
  align-items: center;
}

.pill--role {
  color: var(--al-accent);
  border-color: rgba(51, 153, 255, 0.34);
  background: var(--al-accent-soft);
}

.user-chip {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  padding: 3px 10px 3px 3px;
  border: 1px solid var(--al-border-solid);
  border-radius: 999px;
  background: var(--al-surface-raised);
  font-size: 12px;
  color: var(--al-muted);
  min-width: 0;
  height: 26px;
}

.user-chip__avatar {
  display: grid;
  place-items: center;
  width: 22px;
  height: 22px;
  border-radius: 50%;
  background: var(--al-accent-soft);
  color: var(--al-accent);
  font-size: 10px;
  font-weight: 700;
}

.user-chip__email {
  max-width: 210px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.topbar__logout {
  background: transparent;
  border-color: var(--al-border-solid);
  color: var(--al-muted);
  height: 26px;
  padding: 0 10px;
}

.topbar__logout:hover {
  color: var(--al-text);
  border-color: var(--al-border-strong);
  background: var(--al-surface-hover);
}

.topbar .glass-card::before {
  display: none;
}

/* ------------------------------------------------------------------ content */
.content {
  flex: 1;
  width: 100%;
  max-width: var(--al-content-max);
  padding: 22px;
  margin: 0 auto;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.backdrop {
  position: fixed;
  inset: 0;
  background: rgba(3, 6, 10, 0.6);
  z-index: 25;
}

@media (max-width: 1180px) {
  .user-chip__email,
  .pill--muted {
    display: none;
  }
}

@media (max-width: 767px) {
  .sidebar {
    transform: translateX(-100%);
    transition: transform var(--al-motion);
    box-shadow: 24px 0 60px rgba(0, 0, 0, 0.6);
  }

  .sidebar--open {
    transform: translateX(0);
  }

  .main {
    margin-left: 0;
  }

  .topbar {
    padding: 0 10px;
    gap: 8px;
  }

  .topbar__menu {
    display: inline-flex;
  }

  .topbar__logout {
    display: none;
  }

  .content {
    padding: 14px;
    gap: 12px;
  }
}
</style>
