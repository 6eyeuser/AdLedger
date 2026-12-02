<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'

interface Props {
  shape?: 'square' | 'circle'
  direction?: 'diagonal'
  lineColor?: string
  hoverColor?: string
  hoverFillColor?: string
  fillOpacity?: number
  cellSize?: number
  speed?: number
  tiltX?: number
  tiltY?: number
  rainbow?: boolean
}

const props = withDefaults(
  defineProps<Props>(),
  {
    shape: 'square',
    direction: 'diagonal',
    lineColor: '#2a2734',
    hoverColor: '#ffffff',
    hoverFillColor: '#ffffff',
    fillOpacity: 0.15,
    cellSize: 40,
    speed: 0.5,
    tiltX: 0,
    tiltY: 0,
    rainbow: false,
  },
)

const canvasRef = ref<HTMLCanvasElement | null>(null)

let ctx: CanvasRenderingContext2D | null = null
let frame = 0
let observer: ResizeObserver | null = null
let dpr = 1
let cols = 0
let rows = 0
let canvasWidth = 0
let canvasHeight = 0
let cellSize = props.cellSize
let cells: Array<{
  x: number
  y: number
  baseX: number
  baseY: number
  level: number
  hue: number
}> = []

const reducedMotion =
  typeof window !== 'undefined' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches

const pointer = { x: 0, y: 0, active: false }
let elapsed = 0
let previousTime = 0

function resize(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx) return

  const rect = canvas.getBoundingClientRect()
  canvasWidth = rect.width
  canvasHeight = rect.height
  if (canvasWidth === 0 || canvasHeight === 0) return

  dpr = Math.min(2, window.devicePixelRatio || 1)
  canvas.width = Math.round(canvasWidth * dpr)
  canvas.height = Math.round(canvasHeight * dpr)
  canvas.style.width = `${canvasWidth}px`
  canvas.style.height = `${canvasHeight}px`
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)

  cellSize = props.cellSize
  cols = Math.max(2, Math.floor(canvasWidth / cellSize))
  rows = Math.max(2, Math.floor(canvasHeight / cellSize))

  const totalWidth = (cols - 1) * cellSize
  const totalHeight = (rows - 1) * cellSize
  const originX = (canvasWidth - totalWidth) / 2
  const originY = (canvasHeight - totalHeight) / 2

  cells = []
  let hue = 0
  for (let row = 0; row < rows; row += 1) {
    for (let col = 0; col < cols; col += 1) {
      const x = originX + col * cellSize
      const y = originY + row * cellSize
      cells.push({
        x,
        y,
        baseX: x,
        baseY: y,
        level: 0,
        hue: props.rainbow ? (hue % 360) : 0,
      })
      hue += 18
    }
  }

  if (reducedMotion) frame = requestAnimationFrame(draw)
}

function draw(now: number): void {
  if (!ctx || canvasWidth === 0) return

  const delta = previousTime ? Math.min(now - previousTime, 48) : 16
  previousTime = now
  elapsed += delta

  // Diagonal drift: smooth continuous movement along the diagonal axis
  // const drift = elapsed * 0.00015 * props.speed
  const cx = canvasWidth / 2 + (pointer.active ? pointer.x : canvasWidth / 2) - canvasWidth / 2
  const cy = canvasHeight / 2 + (pointer.active ? pointer.y : canvasHeight / 2) - canvasHeight / 2

  ctx.clearRect(0, 0, canvasWidth, canvasHeight)

  // Update each cell's hover level with smooth decay so the trail fades as the cursor moves.
  for (const cell of cells) {
    const dx = pointer.active ? pointer.x - cell.x : cx - cell.x
    const dy = pointer.active ? pointer.y - cell.y : cy - cell.y
    const distance = Math.sqrt(dx * dx + dy * dy)
    const radius = Math.max(cellSize, 120)
    const influence = Math.max(0, 1 - distance / radius)
    cell.level += (influence - cell.level) * 0.14
  }

  // Draw cells.
  const last = cells.length - 1
  for (let i = 0; i <= last; i += 1) {
    const cell = cells[i]
    const level = cell.level

    if (props.shape === 'circle') {
      if (level > 0.02) {
        const r = cellSize * 0.5 + 6 * level
        const color =
          props.rainbow && cell.hue
            ? `hsla(${cell.hue}, 70%, 60%, ${Math.min(0.9, level)})`
            : `${props.hoverColor}`
        ctx.fillStyle = color.replace(')', `, ${Math.min(props.fillOpacity + level * 0.5, 0.6)})`).replace('hsla', 'hsla')
        if (!props.rainbow) {
          ctx.fillStyle = `rgba(${hexToRgb(props.hoverFillColor)}, ${props.fillOpacity + level * 0.4})`
        }
        ctx.beginPath()
        ctx.arc(cell.x, cell.y, r, 0, Math.PI * 2)
        ctx.fill()
      }
      ctx.strokeStyle = level > 0.02 ? props.hoverColor : props.lineColor
      ctx.lineWidth = level > 0.02 ? Math.max(1.4, 1.4 + level * 2) : 1
      ctx.globalAlpha = level > 0.02 ? Math.min(1, 0.3 + level) : 0.35
      ctx.beginPath()
      ctx.arc(cell.x, cell.y, cellSize * 0.5 - 1, 0, Math.PI * 2)
      ctx.stroke()
      ctx.globalAlpha = 1
    } else {
      // Square cells.
      const half = cellSize * 0.5
// const levelBright = Math.min(1, level)
      if (level > 0.02) {
        ctx.fillStyle = !props.rainbow
          ? `rgba(${hexToRgb(props.hoverFillColor)}, ${props.fillOpacity + level * 0.4})`
          : `hsla(${cell.hue}, 70%, 60%, ${props.fillOpacity + level * 0.4})`
        ctx.fillRect(cell.x - half, cell.y - half, cellSize, cellSize)
      }
      ctx.strokeStyle = level > 0.02 ? props.hoverColor : props.lineColor
      ctx.lineWidth = level > 0.02 ? Math.max(1.4, 1.4 + level * 2) : 1
      ctx.globalAlpha = level > 0.02 ? Math.min(1, 0.3 + level) : 0.35
      ctx.strokeRect(cell.x - half, cell.y - half, cellSize, cellSize)
      ctx.globalAlpha = 1
    }
  }

  if (!reducedMotion) frame = requestAnimationFrame(draw)
}

function hexToRgb(hex: string): string {
  const value = hex.replace('#', '')
  const r = parseInt(value.slice(0, 2), 16)
  const g = parseInt(value.slice(2, 4), 16)
  const b = parseInt(value.slice(4, 6), 16)
  return `${r}, ${g}, ${b}`
}

function onPointerMove(event: PointerEvent): void {
  const canvas = canvasRef.value
  if (!canvas) return
  const rect = canvas.getBoundingClientRect()
  pointer.x = event.clientX - rect.left
  pointer.y = event.clientY - rect.top
  pointer.active = true
}

function onPointerLeave(): void {
  pointer.active = false
}

onMounted(() => {
  const canvas = canvasRef.value
  if (!canvas) return

  ctx = canvas.getContext('2d')
  if (!ctx) return

  resize()
  observer = new ResizeObserver(() => resize())
  observer.observe(canvas)

  window.addEventListener('pointermove', onPointerMove, { passive: true })
  window.addEventListener('blur', onPointerLeave)
  canvas.addEventListener('pointerdown', () => {
    pointer.active = true
  })

  // Paint a single static frame; the loop stops itself under reduced motion.
  frame = requestAnimationFrame(draw)
})

onBeforeUnmount(() => {
  cancelAnimationFrame(frame)
  frame = 0
  window.removeEventListener('pointermove', onPointerMove)
  window.removeEventListener('blur', onPointerLeave)
  observer?.disconnect()
  observer = null
  ctx = null
  cells = []
})
</script>

<template>
  <canvas ref="canvasRef" class="shape-grid" aria-hidden="true" />
</template>

<style scoped>
.shape-grid {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  display: block;
  pointer-events: none;
}
</style>
