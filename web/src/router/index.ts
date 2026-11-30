import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import type { AppUser } from '../api/types'

declare module 'vue-router' {
  interface RouteMeta {
    public?: boolean
    title?: string
    roles?: AppUser['role'][]
  }
}

const router = createRouter({
  history: createWebHistory(),
  routes: [
    { path: '/', redirect: '/overview' },
    {
      path: '/login',
      name: 'login',
      component: () => import('../pages/LoginPage.vue'),
      meta: { public: true, title: 'Sign in' },
    },
    {
      path: '/overview',
      name: 'overview',
      component: () => import('../pages/OverviewPage.vue'),
      meta: { title: 'Overview', roles: ['Admin', 'Analyst', 'Viewer'] },
    },
    {
      path: '/campaigns',
      name: 'campaigns',
      component: () => import('../pages/CampaignsPage.vue'),
      meta: { title: 'Campaigns', roles: ['Admin', 'Analyst', 'Viewer'] },
    },
    {
      path: '/campaigns/:id(\\d+)',
      name: 'campaign-detail',
      component: () => import('../pages/CampaignDetailPage.vue'),
      meta: { title: 'Campaign', roles: ['Admin', 'Analyst', 'Viewer'] },
    },
    {
      path: '/attribution',
      name: 'attribution',
      component: () => import('../pages/AttributionPage.vue'),
      meta: { title: 'Attribution', roles: ['Admin', 'Analyst', 'Viewer'] },
    },
    {
      path: '/anomalies',
      name: 'anomalies',
      component: () => import('../pages/AnomaliesPage.vue'),
      meta: { title: 'Anomalies', roles: ['Admin', 'Analyst'] },
    },
    {
      path: '/sources',
      name: 'sources',
      component: () => import('../pages/SourcesPage.vue'),
      meta: { title: 'Data sources', roles: ['Admin'] },
    },
    {
      path: '/assistant',
      name: 'assistant',
      component: () => import('../pages/AssistantPage.vue'),
      meta: { title: 'Assistant', roles: ['Admin', 'Analyst'] },
    },
    {
      path: '/settings',
      name: 'settings',
      component: () => import('../pages/SettingsPage.vue'),
      meta: { title: 'Settings', roles: ['Admin'] },
    },
    {
      path: '/:pathMatch(.*)*',
      name: 'not-found',
      component: () => import('../pages/NotFoundPage.vue'),
      meta: { title: 'Not found' },
    },
  ],
  scrollBehavior: () => ({ top: 0 }),
})

/** A router guard calls /auth/me once per session (spec section 7). */
router.beforeEach(async (to) => {
  const auth = useAuthStore()
  if (!auth.sessionChecked) await auth.loadMe()

  if (to.meta.public) {
    if (auth.isAuthenticated && to.name === 'login') return { name: 'overview' }
    return true
  }

  if (!auth.isAuthenticated) {
    return { name: 'login', query: to.fullPath === '/' ? {} : { redirect: to.fullPath } }
  }

  if (to.meta.roles && (!auth.role || !to.meta.roles.includes(auth.role))) {
    return { name: 'overview' }
  }

  return true
})

export default router
