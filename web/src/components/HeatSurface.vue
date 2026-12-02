<script setup lang="ts">
/* Thermal hover bloom — MIT-licensed palette idea from bencho.dev/licence.
 *
 * The cursor warms a lattice of dots/asterisks inside the control. The canvas
 * is a transparent overlay (pointer-events: none), so the real HTML label on
 * top stays perfectly crisp and the control's own styling is untouched.
 * The RAF loop stops as soon as the bloom has fully cooled: idle CPU is 0%.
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

const TAU = Math.PI * 2

function table(stops: [number, number, number][]): [number, number, number][] {
  const lut: [number, number, number][] = new Array(256)
  const segments = stops.length - 1
  for (let i = 0; i < 256; i += 1) {
    const pos = (i / 255) * segments
    const from = Math.min(segments, Math.floor(pos))
    const to = Math.min(segments, from + 1)
    const t = pos - from
    const a = stops[from]
    const b = stops[to]
    lut[i] = [
      Math.round(a[0] + (b[0] - a[0]) * t),
      Math.round(a[1] + (b[1] - a[1]) * t),
      Math.round(a[2] + (b[2] - a[2]) * t),
    ]
  }
  return lut
}

/** Soft lattice built once per resize at device resolution. */
function buildField(
  w: number,
  h: number,
  shape: HeatSurfaceShape,
  scale: number,
): Float32Array | null {
  const off = document.createElement('canvas')
  off.width = w
  off.height = h
  const octx = off.getContext('2d')
  if (!octx) return null

  const step = Math.max(9, 11 * scale)
  const arm = 3.4 * scale

  octx.clearRect(0, 0, w, h)
  octx.fillStyle = '#ffffff'
  octx.strokeStyle = '#ffffff'
  octx.shadowColor = 'rgba(255, 255, 255, 0.9)'
  octx.shadowBlur = 6 * scale
  octx.lineCap = 'round'
  octx.lineWidth = 1.1 * scale

  for (let y = step * 0.6; y < h; y += step) {
    for (let x = step * 0.6; x < w; x += step) {
      if (shape === 'Dots') {
        octx.beginPath()
        octx.arc(x, y, 1.5 * scale, 0, TAU)
        octx.fill()
      } else {
        octx.beginPath()
        octx.moveTo(x - arm, y)
        octx.lineTo(x + arm, y)
        octx.moveTo(x, y - arm)
        octx.lineTo(x, y + arm)
        octx.stroke()
      }
    }
  }

  const image = octx.getImageData(0, 0, w, h)
  const field = new Float32Array(w * h)
  for (let i = 0; i < field.length; i += 1) field[i] = image.data[i * 4] / 255
  return field
}

export interface HeatSurfaceProps {
  label?: string
  colors?: HeatColors
  shape?: HeatSurfaceShape
  active?: boolean
}

const props = withDefaults(defineProps<HeatSurfaceProps>(), {
  colors: 'Neon',
  shape: 'Dots',
  active: false,
})

const rootRef = ref<HTMLElement | null>(null)
const canvasRef = ref<HTMLCanvasElement | null>(null)

let ctx: CanvasRenderingContext2D | null = null
let frame = 0
let observer: ResizeObserver | null = null
let scale = 1
let lut: [number, number, number][] = []
let field: Float32Array | null = null
let image: ImageData | null = null
let power = 0
let hovering = false
let cursor = { x: -9999, y: -9999 }

const reducedMotion =
  typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

function resize(): void {
  const canvas = canvasRef.value
  const root = rootRef.value
  if (!canvas || !root || !ctx) return

  const rect = root.getBoundingClientRect()
  const cssWidth = Math.max(12, Math.round(rect.width))
  const cssHeight = Math.max(12, Math.round(rect.height))
  scale = Math.min(2, window.devicePixelRatio || 1)

  canvas.width = Math.round(cssWidth * scale)
  canvas.height = Math.round(cssHeight * scale)
  canvas.style.width = `${cssWidth}px`
  canvas.style.height = `${cssHeight}px`

  lut = table(PALETTES[props.colors])
  field = buildField(canvas.width, canvas.height, props.shape, scale)
  image = null

  if (power > 0) render()
}

function render(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx || !field) return

  const w = canvas.width
  const h = canvas.height
  if (!image || image.width !== w || image.height !== h) image = ctx.createImageData(w, h)

  const data = image.data
  const radius = Math.max(28, Math.min(w, h) * 0.9)
  const cx = cursor.x
  const cy = cursor.y

  for (let py = 0; py < h; py += 1) {
    const dy = py - cy
    const rowBase = py * w
    for (let px = 0; px < w; px += 1) {
      const index = rowBase + px
      const strength = field[index]
      const offset = index * 4

      if (strength < 0.004) {
        data[offset + 3] = 0
        continue
      }

      const dx = px - cx
      const distance = Math.sqrt(dx * dx + dy * dy)
      const t = Math.min(1, distance / radius)
      const reveal = 1 - t * t * (3 - 2 * t)
      const heat = strength * reveal * power * 1.9

      if (heat < 0.01) {
        data[offset + 3] = 0
        continue
      }

      const cool = 1 - 0.4 * Math.max(0, 1 - distance / (radius * 0.7))
      const level = Math.max(0, Math.min(1, heat * cool))
      const color = lut[Math.round(level * 255)]
      data[offset] = color[0]
      data[offset + 1] = color[1]
      data[offset + 2] = color[2]
      data[offset + 3] = Math.round(Math.min(1, heat * 1.7) * 255)
    }
  }

  ctx.putImageData(image, 0, 0)
}

function step(): void {
  const target = hovering ? 1 : 0
  power += (target - power) * 0.18
  if (Math.abs(target - power) < 0.005) power = target

  render()

  if (power === 0 && target === 0) {
    frame = 0
    return
  }
  frame = window.requestAnimationFrame(step)
}

function wake(): void {
  if (frame) return
  if (reducedMotion) {
    power = hovering ? 1 : 0
    render()
    return
  }
  frame = window.requestAnimationFrame(step)
}

function track(event: PointerEvent): void {
  const root = rootRef.value
  if (!root) return
  const rect = root.getBoundingClientRect()
  cursor.x = (event.clientX - rect.left) * scale
  cursor.y = (event.clientY - rect.top) * scale
}

function onPointerEnter(event: PointerEvent): void {
  hovering = true
  track(event)
  wake()
}

function onPointerMove(event: PointerEvent): void {
  hovering = true
  track(event)
  wake()
}

function onPointerDown(event: PointerEvent): void {
  hovering = true
  track(event)
  wake()
}

function onPointerLeave(): void {
  hovering = false
  cursor.x = -9999
  cursor.y = -9999
  wake()
}

onMounted(() => {
  const canvas = canvasRef.value
  const root = rootRef.value
  if (!canvas || !root) return

  ctx = canvas.getContext('2d')
  if (!ctx) return

  resize()
  observer = new ResizeObserver(() => resize())
  observer.observe(root)

  root.addEventListener('pointerenter', onPointerEnter, { passive: true })
  root.addEventListener('pointermove', onPointerMove, { passive: true })
  root.addEventListener('pointerdown', onPointerDown, { passive: true })
  root.addEventListener('pointerleave', onPointerLeave)
})

onBeforeUnmount(() => {
  if (frame) {
    window.cancelAnimationFrame(frame)
    frame = 0
  }
  const root = rootRef.value
  if (root) {
    root.removeEventListener('pointerenter', onPointerEnter)
    root.removeEventListener('pointermove', onPointerMove)
    root.removeEventListener('pointerdown', onPointerDown)
    root.removeEventListener('pointerleave', onPointerLeave)
  }
  observer?.disconnect()
  observer = null
  ctx = null
  field = null
  image = null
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
  color: inherit;
  font-weight: inherit;
  pointer-events: none;
  white-space: nowrap;
}
</style>
