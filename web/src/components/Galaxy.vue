<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'

interface Props {
  /** Scales the star count (800 * density). */
  density?: number
  /** Core nebular dust opacity. */
  glowIntensity?: number
  /** Alpha multiplier for bright star flares. */
  flareIntensity?: number
  /** Base angular velocity and drift. */
  starSpeed?: number
  /** Deflect stars away from the cursor. */
  mouseRepulsion?: boolean
  /** Hyperdrive streak burst on pointerdown. */
  clickWarp?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  density: 1,
  glowIntensity: 0.3,
  flareIntensity: 1,
  starSpeed: 0.5,
  mouseRepulsion: true,
  clickWarp: true,
})

interface Star {
  x: number
  y: number
  z: number
  size: number
  alpha: number
  color: string
  twinkle: number
  phase: number
  vx: number
  vy: number
}

const canvasRef = ref<HTMLCanvasElement | null>(null)

const TAU = Math.PI * 2
const TILT = 0.62
const REPULSION_RADIUS = 140
const STAR_COLORS = ['#ffffff', '#dbeafe', '#bfdbfe', '#a5b4fc', '#7dd3fc', '#e0e7ff', '#fde68a']

let ctx: CanvasRenderingContext2D | null = null
let frame = 0
let width = 0
let height = 0
let dpr = 1
let stars: Star[] = []
let spin = 0
let velocity = props.starSpeed
let previousTime = 0
let observer: ResizeObserver | null = null

const pointer = { x: -9999, y: -9999, active: false }
const reducedMotion =
  typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

function gaussian(): number {
  return (Math.random() + Math.random() + Math.random() - 1.5) / 1.5
}

function buildStars(): void {
  const count = Math.max(140, Math.floor(800 * props.density))
  const maxRadius = Math.max(120, Math.min(width, height) * 0.52)
  stars = []

  for (let i = 0; i < count; i += 1) {
    let x: number
    let y: number
    let z: number
    const halo = i % 5 === 0

    if (halo) {
      // Spherical halo: sparse, faint, no obvious arm structure.
      const rr = maxRadius * (0.2 + Math.random() * 0.8)
      const theta = Math.random() * TAU
      const phi = Math.acos(2 * Math.random() - 1)
      x = rr * Math.sin(phi) * Math.cos(theta)
      y = rr * Math.cos(phi) * 0.5
      z = rr * Math.sin(phi) * Math.sin(theta)
    } else {
      // Logarithmic spiral arms with a dense core.
      const t = Math.pow(Math.random(), 0.62)
      const radius = maxRadius * (0.04 + t * 0.96)
      const arm = i % 3
      const theta =
        (arm * TAU) / 3 + (radius / maxRadius) * 5.2 + gaussian() * (0.4 + 0.85 * (1 - t))
      x = Math.cos(theta) * radius
      z = Math.sin(theta) * radius
      y = gaussian() * (maxRadius * 0.015 + maxRadius * 0.05 * (1 - t))
    }

    stars.push({
      x,
      y,
      z,
      size: 0.6 + Math.random() * 1.5,
      alpha: (halo ? 0.22 : 0.35) + Math.random() * (halo ? 0.35 : 0.65),
      color: STAR_COLORS[Math.floor(Math.random() * STAR_COLORS.length)],
      twinkle: 0.4 + Math.random() * 1.8,
      phase: Math.random() * TAU,
      vx: 0,
      vy: 0,
    })
  }
}

function resize(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx) return

  const rect = canvas.getBoundingClientRect()
  width = Math.max(1, Math.round(rect.width || window.innerWidth))
  height = Math.max(1, Math.round(rect.height || window.innerHeight))
  dpr = Math.min(2, window.devicePixelRatio || 1)

  canvas.width = Math.round(width * dpr)
  canvas.height = Math.round(height * dpr)
  canvas.style.width = `${width}px`
  canvas.style.height = `${height}px`
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)

  buildStars()
  if (reducedMotion) drawScene(0)
}

function drawGlow(cx: number, cy: number, radius: number): void {
  if (!ctx) return
  const glow = Math.max(0, props.glowIntensity)

  const outer = ctx.createRadialGradient(cx, cy, 0, cx, cy, radius)
  outer.addColorStop(0, `rgba(79, 70, 229, ${0.55 * glow})`)
  outer.addColorStop(0.32, `rgba(2, 132, 199, ${0.24 * glow})`)
  outer.addColorStop(0.66, `rgba(30, 27, 75, ${0.18 * glow})`)
  outer.addColorStop(1, 'rgba(8, 11, 17, 0)')
  ctx.fillStyle = outer
  ctx.fillRect(0, 0, width, height)

  const core = ctx.createRadialGradient(cx, cy, 0, cx, cy, Math.max(12, radius * 0.34))
  core.addColorStop(0, `rgba(226, 232, 240, ${0.16 * glow})`)
  core.addColorStop(0.4, `rgba(129, 140, 248, ${0.14 * glow})`)
  core.addColorStop(1, 'rgba(79, 70, 229, 0)')
  ctx.fillStyle = core
  ctx.fillRect(0, 0, width, height)
}

function drawFlare(x: number, y: number, len: number, alpha: number, color: string): void {
  if (!ctx) return
  ctx.globalAlpha = alpha
  ctx.strokeStyle = color
  ctx.lineWidth = 0.6
  ctx.beginPath()
  ctx.moveTo(x - len, y)
  ctx.lineTo(x + len, y)
  ctx.moveTo(x, y - len)
  ctx.lineTo(x, y + len)
  ctx.stroke()
}

function drawScene(now: number): void {
  if (!ctx) return

  const delta = previousTime ? Math.min(now - previousTime, 48) : 16
  previousTime = now

  const baseSpeed = Math.max(0.05, props.starSpeed)
  if (!reducedMotion) {
    velocity += (baseSpeed - velocity) * 0.05
    spin += delta * 0.00048 * velocity
  }

  const cx = width / 2
  const cy = height / 2
  const maxRadius = Math.max(120, Math.min(width, height) * 0.52)
  const focal = Math.max(600, maxRadius * 1.9)
  const warpFactor = Math.min(1, Math.max(0, (velocity - baseSpeed) / (baseSpeed * 5)))
  const cosSpin = Math.cos(spin)
  const sinSpin = Math.sin(spin)
  const cosTilt = Math.cos(TILT)
  const sinTilt = Math.sin(TILT)
  const time = now * 0.001

  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)
  ctx.fillStyle = '#080b11'
  ctx.fillRect(0, 0, width, height)
  drawGlow(cx, cy, maxRadius)

  for (const star of stars) {
    const rx = star.x * cosSpin - star.z * sinSpin
    const rz = star.x * sinSpin + star.z * cosSpin
    const ty = star.y * cosTilt - rz * sinTilt
    const tz = star.y * sinTilt + rz * cosTilt
    const persp = focal / Math.max(focal * 0.45, focal + tz)

    let sx = cx + rx * persp
    let sy = cy + ty * persp

    if (!reducedMotion && props.mouseRepulsion && pointer.active) {
      const dx = sx - pointer.x
      const dy = sy - pointer.y
      const dist2 = dx * dx + dy * dy
      if (dist2 > 0.01 && dist2 < REPULSION_RADIUS * REPULSION_RADIUS) {
        const dist = Math.sqrt(dist2)
        const force = 1 - dist / REPULSION_RADIUS
        star.vx += (dx / dist) * force * 2.6
        star.vy += (dy / dist) * force * 2.6
      }
    }

    if (!reducedMotion) {
      star.vx *= 0.9
      star.vy *= 0.9
      sx += star.vx
      sy += star.vy
    }

    if (sx < -60 || sx > width + 60 || sy < -60 || sy > height + 60) continue

    const twinkle = 0.72 + 0.28 * Math.sin(time * star.twinkle + star.phase)
    const alpha = Math.min(1, star.alpha * twinkle * persp)
    const size = Math.max(0.35, star.size * persp)

    if (warpFactor > 0.02) {
      ctx.globalAlpha = Math.min(0.8, warpFactor * 0.8) * alpha
      ctx.strokeStyle = star.color
      ctx.lineWidth = Math.max(0.5, size * 0.8)
      ctx.beginPath()
      ctx.moveTo(cx + (sx - cx) * (1 - 0.16 * warpFactor), cy + (sy - cy) * (1 - 0.16 * warpFactor))
      ctx.lineTo(sx, sy)
      ctx.stroke()
    }

    if (star.size > 1.7 && props.flareIntensity > 0) {
      drawFlare(
        sx,
        sy,
        size * 6 * props.flareIntensity,
        alpha * 0.32 * props.flareIntensity,
        star.color,
      )
    }

    ctx.globalAlpha = alpha
    ctx.fillStyle = star.color
    ctx.beginPath()
    ctx.arc(sx, sy, size, 0, TAU)
    ctx.fill()
  }

  ctx.globalAlpha = 1
}

function loop(now: number): void {
  drawScene(now)
  frame = requestAnimationFrame(loop)
}

function start(): void {
  if (reducedMotion) {
    drawScene(performance.now())
    return
  }
  if (!frame) frame = requestAnimationFrame(loop)
}

function stop(): void {
  if (frame) {
    cancelAnimationFrame(frame)
    frame = 0
  }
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
  pointer.x = -9999
  pointer.y = -9999
}

function onPointerDown(): void {
  if (!props.clickWarp) return
  velocity = 7 * Math.max(0.05, props.starSpeed)
}

function onVisibility(): void {
  if (reducedMotion) return
  if (document.hidden) stop()
  else if (!frame) frame = requestAnimationFrame(loop)
}

onMounted(() => {
  const canvas = canvasRef.value
  if (!canvas) return

  ctx = canvas.getContext('2d')
  if (!ctx) return

  velocity = props.starSpeed
  resize()

  // Paint one frame immediately: a tab that mounts while hidden otherwise
  // stays blank until it is first shown.
  drawScene(0)

  observer = new ResizeObserver(() => resize())
  observer.observe(canvas)

  window.addEventListener('pointermove', onPointerMove, { passive: true })
  window.addEventListener('pointerdown', onPointerDown, { passive: true })
  window.addEventListener('blur', onPointerLeave)
  document.addEventListener('visibilitychange', onVisibility)

  if (!document.hidden) start()
})

onBeforeUnmount(() => {
  stop()
  window.removeEventListener('pointermove', onPointerMove)
  window.removeEventListener('pointerdown', onPointerDown)
  window.removeEventListener('blur', onPointerLeave)
  document.removeEventListener('visibilitychange', onVisibility)
  observer?.disconnect()
  observer = null
  ctx = null
  stars = []
})
</script>

<template>
  <canvas ref="canvasRef" class="galaxy" aria-hidden="true" />
</template>

<style scoped>
.galaxy {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  display: block;
  pointer-events: none;
}
</style>
