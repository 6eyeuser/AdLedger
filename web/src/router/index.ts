import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../stores/auth'

declare module 'vue-router' {
  interface RouteMeta {
    public?: boolean
    title?: string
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
      meta: { title: 'Overview' },
    },
    {
      path: '/campaigns',
      name: 'campaigns',
      component: () => import('../pages/CampaignsPage.vue'),
      meta: { title: 'Campaigns' },
    },
    {
      path: '/campaigns/:id(\\d+)',
      name: 'campaign-detail',
      component: () => import('../pages/CampaignDetailPage.vue'),
      meta: { title: 'Campaign' },
    },
    {
      path: '/attribution',
      name: 'attribution',
      component: () => import('../pages/AttributionPage.vue'),
      meta: { title: 'Attribution' },
    },
    {
      path: '/anomalies',
      name: 'anomalies',
      component: () => import('../pages/AnomaliesPage.vue'),
      meta: { title: 'Anomalies' },
    },
    {
      path: '/sources',
      name: 'sources',
      component: () => import('../pages/SourcesPage.vue'),
      meta: { title: 'Data sources' },
    },
    {
      path: '/assistant',
      name: 'assistant',
      component: () => import('../pages/AssistantPage.vue'),
      meta: { title: 'Assistant' },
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
  return true
})

export default router
