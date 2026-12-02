/* MIT License — bencho.dev/licence */

<script setup lang="ts">

/**
 * ══ Compact heat control ═══════════════════════════════════
 *   A small interactive label or button that stays crisp and
 *   readable at rest — neutral slate / white in dark mode — and
 *   melts into a Bencho thermal field around the pointer on hover,
 *   stopping the RAF immediately when the pointer is still so
 *   idle sidebar items and buttons consume 0% CPU.
 *
 *   This shares the same 256-entry LUT engine, FLOOR = 34,
 *   off-canvas shadowBlur field, multiply cooling + smoothstep
 *   soft-disc reveal, and self-stopping run loop (s.raf = still
 *   ? 0 : requestAnimationFrame(step)) as HeatMap.vue.
 *
 *   ── WHY A SEPARATE, LIGHTWEIGHT CONTROL ─────────────────
 *   Sidebar labels, login role pills and switching buttons are
 *   tiny targets. A full word-mode field would be heavy and
 *   would fight the text for readability. This control renders
 *   the thermal field on a sibling canvas sized exactly to the
 *   button/label, keeps the text on top in a crisp neutral tone,
 *   and lets the field reveal only in a band around the cursor.
 */

import { onBeforeUnmount, onMounted, ref } from 'vue'

import type { HeatColors } from './HeatMap.vue'

export type HeatSurfaceColors = HeatColors
export type HeatSurfaceShape = 'Dots' | 'Asterisk'

const PALETTES: Record<HeatColors, [number, number, number][]> = {
  Neon: [
    [8, 48, 92],
    [28, 92, 184],
    [48, 184, 224],
    [232, 224, 68],
    [240, 152, 40],
    [232, 64, 64],
    [240, 96, 144],
  ],
  Fire: [
    [60, 12, 12],
    [120, 28, 12],
    [200, 72, 20],
    [240, 152, 40],
    [248, 200, 80],
    [252, 236, 152],
    [255, 250, 220],
  ],
  Sea: [
    [6, 20, 52],
    [12, 60, 120],
    [32, 120, 180],
    [80, 196, 220],
    [152, 232, 244],
    [212, 244, 252],
    [240, 250, 255],
  ],
  Pop: [
    [120, 60, 180],
    [240, 80, 120],
    [255, 180, 60],
    [255, 240, 80],
    [80, 220, 120],
    [60, 180, 220],
    [200, 120, 240],
  ],
}

/* ── FLOOR = 34 (same reasoning as HeatMap) ──────────────── */
const FLOOR = 34
const GREY: [number, number, number] = [150, 150, 154]
const GREY_A: [number, number, number] = [110, 110, 114]

function table(colors: [number, number, number][]): [number, number, number][] {
  const lut: [number, number, number][] = new Array(256)
  for (let i = 0; i < 256; i += 1) {
    const t = i / 255
    const from = colors[0]
    const to = colors[colors.length - 1]
    lut[i] = [
      Math.round(from[0] + (to[0] - from[0]) * t),
      Math.round(from[1] + (to[1] - from[1]) * t),
      Math.round(from[2] + (to[2] - from[2]) * t),
    ]
  }
  return lut
}

function field(canvas: HTMLCanvasElement, shape: HeatSurfaceShape, size: number, _colors: [number, number, number][]): ImageData {
  const ctx = canvas.getContext('2d')
  if (!ctx) throw new Error('HeatSurface: no 2d context')
  const w = canvas.width
  const h = canvas.height
  ctx.clearRect(0, 0, w, h)

  /* off-canvas shadowBlur double-pass: draw the shape far off,
     throw the blur back, so only the blurred shadow lands. */
  ctx.save()
  ctx.translate(-w, -h)
  ctx.shadowColor = 'rgba(0,0,0,0)'
  ctx.shadowBlur = size * 1.6
  ctx.fillStyle = '#c7d2e0'
  if (shape === 'Dots') {
    const spacing = size * 1.8
    for (let yy = spacing; yy < h + spacing; yy += spacing) {
      for (let xx = spacing; xx < w + spacing; xx += spacing) {
        ctx.beginPath()
        ctx.arc(xx, yy, size * 0.32, 0, Math.PI * 2)
        ctx.fill()
      }
    }
  } else {
    const spacing = size * 1.8
    const bars = 7
    for (let yy = spacing; yy < h + spacing; yy += spacing) {
      for (let xx = spacing; xx < w + spacing; xx += spacing) {
        ctx.translate(xx, yy)
        for (let i = 0; i < bars; i += 1) {
          const angle = ((Math.PI * 2) / bars) * i
          ctx.beginPath()
          ctx.moveTo(0, 0)
          ctx.lineTo(Math.cos(angle) * size * 0.9, Math.sin(angle) * size * 0.9)
          ctx.lineWidth = size * 0.18
          ctx.lineCap = 'round'
          ctx.strokeStyle = '#c7d2e0'
          ctx.stroke()
        }
        ctx.setTransform(1, 0, 0, 1, 0, 0)
      }
    }
  }
  ctx.restore()

  ctx.save()
  ctx.translate(-w, -h)
  ctx.shadowColor = 'rgba(0,0,0,0)'
  ctx.shadowBlur = size * 0.5
  ctx.fillStyle = '#f3f6f9'
  if (shape === 'Dots') {
    const spacing = size * 1.8
    for (let yy = spacing; yy < h + spacing; yy += spacing) {
      for (let xx = spacing; xx < w + spacing; xx += spacing) {
        ctx.beginPath()
        ctx.arc(xx, yy, size * 0.18, 0, Math.PI * 2)
        ctx.fill()
      }
    }
  } else {
    const spacing = size * 1.8
    const bars = 7
    for (let yy = spacing; yy < h + spacing; yy += spacing) {
      for (let xx = spacing; xx < w + spacing; xx += spacing) {
        ctx.translate(xx, yy)
        for (let i = 0; i < bars; i += 1) {
          const angle = ((Math.PI * 2) / bars) * i
          ctx.beginPath()
          ctx.moveTo(0, 0)
          ctx.lineTo(Math.cos(angle) * size * 0.9, Math.sin(angle) * size * 0.9)
          ctx.lineWidth = size * 0.12
          ctx.lineCap = 'round'
          ctx.strokeStyle = '#f3f6f9'
          ctx.stroke()
        }
        ctx.setTransform(1, 0, 0, 1, 0, 0)
      }
    }
  }
  ctx.restore()
  return ctx.getImageData(0, 0, w, h)
}

function paint(
  fieldData: Uint8ClampedArray,
  lut: [number, number, number][],
  cursor: { x: number; y: number },
  w: number,
  radius: number,
): Uint8ClampedArray {
  const out = new Uint8ClampedArray(fieldData.length)
  const len = fieldData.length
  for (let i = 0; i < len; i += 4) {
    const px = (i / 4) % w
    const py = Math.floor((i / 4) / w)
    const dx = px - cursor.x
    const dy = py - cursor.y
    const dist = Math.sqrt(dx * dx + dy * dy)
    const r = fieldData[i]
    const g = fieldData[i + 1]
    const b = fieldData[i + 2]
    const bright = Math.round(0.299 * r + 0.587 * g + 0.114 * b)
    const t = Math.min(1, dist / radius)
    const reveal = t * t * (3 - 2 * t)
    const cool = 1 - 0.45 * Math.max(0, 1 - dist / (radius * 0.7))
    const cooled = Math.round(bright * cool)
    const mapped = Math.max(FLOOR, cooled)
    const idx = Math.min(255, Math.max(0, Math.round((mapped / 255) * 255)))
    const c = lut[idx]
    const rest: [number, number, number] = bright < FLOOR ? GREY_A : GREY
    out[i] = Math.round(rest[0] + (c[0] - rest[0]) * reveal)
    out[i + 1] = Math.round(rest[1] + (c[1] - rest[1]) * reveal)
    out[i + 2] = Math.round(rest[2] + (c[2] - rest[2]) * reveal)
    out[i + 3] = 255
  }
  return out
}

/* ── self-stopping run loop — idle items consume 0% CPU ───── */

export interface HeatSurfaceProps {
  label?: string
  colors?: HeatColors
  shape?: HeatSurfaceShape
  active?: boolean
  class?: string
}

const props = withDefaults(
  defineProps<HeatSurfaceProps>(),
  {
    colors: 'Neon',
    shape: 'Dots',
    active: false,
  },
)

const rootRef = ref<HTMLElement | null>(null)
const canvasRef = ref<HTMLCanvasElement | null>(null)

let ctx: CanvasRenderingContext2D | null = null
let frame: number = 0
let dpr = 1
let cursor = { x: 0, y: 0 }
let hovering = false
let currentShape: HeatSurfaceShape = props.shape
let fieldCache: { data: Uint8ClampedArray; w: number; h: number } | null = null
let lut: [number, number, number][] = []

const reducedMotion =
  typeof window !== 'undefined' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches

function resize(): void {
  const canvas = canvasRef.value
  const root = rootRef.value
  if (!canvas || !root || !ctx) return

  const rect = root.getBoundingClientRect()
  const w = Math.max(12, Math.round(rect.width))
  const h = Math.max(12, Math.round(rect.height))
  dpr = Math.min(2, window.devicePixelRatio || 1)
  canvas.width = w * dpr
  canvas.height = h * dpr
  canvas.style.width = `${w}px`
  canvas.style.height = `${h}px`
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)

  const colors = PALETTES[props.colors]
  lut = table(colors)
  const size = Math.min(w, h) * 0.5
  const off = document.createElement('canvas')
  off.width = w
  off.height = h
  const fieldImage = field(off, currentShape, size, colors)
  fieldCache = { data: fieldImage.data, w, h }
}

function drawStatic(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx || !fieldCache) return
  ctx.clearRect(0, 0, canvas.width, canvas.height)
  const painted = paint(
    fieldCache.data,
    lut,
    { x: -1000, y: -1000 },
    fieldCache.w,
    Math.max(fieldCache.w, fieldCache.h),
  )
  ctx.putImageData(new ImageData(painted as Uint8ClampedArray<ArrayBuffer>, fieldCache.w, fieldCache.h), 0, 0)
}

function onPointerMove(event: PointerEvent): void {
  const root = rootRef.value
  if (!root) return
  const rect = root.getBoundingClientRect()
  cursor.x = event.clientX - rect.left
  cursor.y = event.clientY - rect.top
  hovering = true
  if (!reducedMotion && !frame) {
    frame = window.requestAnimationFrame(renderFrame)
  }
}

function onPointerLeave(): void {
  hovering = false
  cursor.x = -1000
  cursor.y = -1000
  if (!reducedMotion) {
    if (frame) {
      window.cancelAnimationFrame(frame)
      frame = 0
    }
    drawStatic()
  }
}

function renderFrame(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx || !fieldCache) {
    frame = 0
    return
  }
  const radius = Math.min(fieldCache.w, fieldCache.h) * 0.5
  const painted = paint(
    fieldCache.data,
    lut,
    cursor,
    fieldCache.w,
    radius,
  )
  ctx.putImageData(new ImageData(painted as Uint8ClampedArray<ArrayBuffer>, fieldCache.w, fieldCache.h), 0, 0)
  if (hovering) {
    frame = window.requestAnimationFrame(renderFrame)
  } else {
    frame = 0
    drawStatic()
  }
}

onMounted(() => {
  const canvas = canvasRef.value
  const root = rootRef.value
  if (!canvas || !root) return
  ctx = canvas.getContext('2d')
  if (!ctx) return

  resize()
  const ro = new ResizeObserver(() => resize())
  ro.observe(root)

  root.addEventListener('pointermove', onPointerMove, { passive: true })
  root.addEventListener('pointerleave', onPointerLeave)
  root.addEventListener('pointerdown', () => {
    hovering = true
  })

  if (reducedMotion) {
    drawStatic()
  } else {
    drawStatic()
  }

  // store observer so we can disconnect on unmount
  ;(root as any).__heatRo = ro
})

onBeforeUnmount(() => {
  if (frame) {
    window.cancelAnimationFrame(frame)
    frame = 0
  }
  const root = rootRef.value
  if (root) {
    root.removeEventListener('pointermove', onPointerMove)
    root.removeEventListener('pointerleave', onPointerLeave)
    const ro = (root as any).__heatRo
    if (ro) ro.disconnect()
  }
  ctx = null
  fieldCache = null
  lut = []
})
</script>

<template>
  <span
    ref="rootRef"
    class="heat-surface"
    :class="active ? 'heat-surface--active' : ''"
    :aria-label="label"
  >
    <canvas ref="canvasRef" class="heat-surface__field" aria-hidden="true" />
    <span class="heat-surface__label"><slot>{{ label }}</slot></span>
  </span>
</template>

<style scoped>
.heat-surface {
  position: relative;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 0;
  cursor: pointer;
  touch-action: manipulation;
  -webkit-tap-highlight-color: transparent;
  user-select: none;
  -webkit-user-select: none;
  overflow: hidden;
  border-radius: inherit;
}

.heat-surface__field {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  display: block;
  pointer-events: none;
}

.heat-surface__label {
  position: relative;
  z-index: 1;
  display: inline-block;
  color: var(--al-text);
  font-weight: 600;
  pointer-events: none;
  white-space: nowrap;
}

.heat-surface--active .heat-surface__label {
  color: var(--al-accent);
}
</style>
