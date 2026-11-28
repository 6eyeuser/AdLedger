import { test, expect, type Page } from '@playwright/test'

const PASSWORD = process.env.SEED_PASSWORD ?? 'AdLedger!2026'

async function signIn(page: Page, email = 'admin@northwind.test'): Promise<void> {
  await page.goto('/login')
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Password').fill(PASSWORD)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('heading', { name: 'Overview', level: 1 })).toBeVisible()
}

async function capture(page: Page, name: string, project: string): Promise<void> {
  // Charts animate in; let them settle so the capture shows the full series.
  await page.waitForTimeout(1200)
  await page.screenshot({ path: `screenshots/${project}/${name}.png`, fullPage: true })
}

test('login, filter, campaign detail and role check', async ({ page }, testInfo) => {
  const project = testInfo.project.name

  await page.goto('/login')
  await capture(page, '01-login', project)

  await signIn(page)
  await capture(page, '02-overview', project)

  await page.getByText('7 days', { exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Spend and revenue' })).toBeVisible()
  await capture(page, '03-overview-7-days', project)

  await page.goto('/campaigns')
  await page.getByRole('link', { name: 'Diwali Search' }).first().click()
  await expect(page.getByRole('heading', { name: 'Diwali Search' })).toBeVisible()
  await capture(page, '04-campaign-detail', project)

  // Sign out and confirm a Viewer does not see privileged actions.
  await page.getByRole('button', { name: 'User menu' }).click()
  await page.getByText('Sign out').click()
  await signIn(page, 'viewer@northwind.test')
  await expect(page.getByRole('button', { name: 'Export CSV' })).toHaveCount(0)

  await page.goto('/sources')
  await expect(page.getByRole('button', { name: /Sync last 7 days/ })).toHaveCount(0)
})

test('every page renders and is captured', async ({ page }, testInfo) => {
  const project = testInfo.project.name
  await signIn(page)

  const pages: { path: string; name: string; heading: string }[] = [
    { path: '/overview', name: '05-overview', heading: 'Overview' },
    { path: '/campaigns', name: '06-campaigns', heading: 'Campaigns' },
    { path: '/attribution', name: '07-attribution', heading: 'Attribution' },
    { path: '/anomalies', name: '08-anomalies', heading: 'Anomalies' },
    { path: '/sources', name: '09-sources', heading: 'Data sources' },
    { path: '/assistant', name: '10-assistant', heading: 'Assistant' },
  ]

  for (const entry of pages) {
    await page.goto(entry.path)
    await expect(page.getByRole('heading', { name: entry.heading, level: 1 })).toBeVisible()
    await capture(page, entry.name, project)
  }

  // No page-level horizontal scroll at 390 px.
  const overflow = await page.evaluate(
    () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
  )
  expect(overflow).toBeLessThanOrEqual(1)
})
