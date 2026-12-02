import type { ObjectDirective } from 'vue'

declare global {
  interface HTMLElement {
    _specularContainer?: HTMLElement
  }
}

const CARD_SELECTOR =
  '.glass-card, .al-card, .table-card, .chart-card, .kpi, .panel, .source-card, .ask-card, .result-card, .settings__form, .settings__table, .login__showcase .showcase__card, .sidebar__link, .login__role, .login__submit, .filter-bar__range'

/**
 * v-specular — lightweight delegated cursor tracker that updates
 * --mx / --my on the card under the pointer so the liquid-glass
 * radial specular sheen (::before) follows the cursor.
 *
 * Attach once to the main content container; the directive uses
 * event delegation so a single pointermove handler covers every
 * card on the page without per-card listeners.
 */
export const vSpecular: ObjectDirective<HTMLElement, void> = {
  mounted(el) {
    el._specularContainer = el
    el.addEventListener('pointermove', onPointerMove, { passive: true })
    el.addEventListener('pointerleave', onPointerLeave, { passive: true })
  },
  unmounted(el) {
    el.removeEventListener('pointermove', onPointerMove)
    el.removeEventListener('pointerleave', onPointerLeave)
    el._specularContainer = undefined
  },
}

function onPointerMove(event: PointerEvent): void {
  const card = (event.target ?? document.body) as HTMLElement
  const el = card.closest(CARD_SELECTOR) as HTMLElement | null
  if (!el) return

  const rect = el.getBoundingClientRect()
  if (rect.width === 0 || rect.height === 0) return

  const x = ((event.clientX - rect.left) / rect.width) * 100
  const y = ((event.clientY - rect.top) / rect.height) * 100
  el.style.setProperty('--mx', `${Math.max(0, Math.min(100, x))}%`)
  el.style.setProperty('--my', `${Math.max(0, Math.min(100, y))}%`)
}

function onPointerLeave(_event: PointerEvent): void {
  const card = (_event.target ?? document.body) as HTMLElement
  const el = card.closest(CARD_SELECTOR) as HTMLElement | null
  if (!el) return
  el.style.setProperty('--mx', '50%')
  el.style.setProperty('--my', '50%')
}
