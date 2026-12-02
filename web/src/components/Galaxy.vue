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
  /** Cosmic ripple bloom on pointerdown. */
  clickWarp?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  density: 0.25,
  glowIntensity: 0.3,
  flareIntensity: 1,
  starSpeed: 0.25,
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
  ox: number
  oy: number
  bloom: number
}

interface Ripple {
  x: number
  y: number
  radius: number
  maxRadius: number
  alpha: number
}

const canvasRef = ref<HTMLCanvasElement | null>(null)

const TAU = Math.PI * 2
const TILT = 0.62
const REPULSION_RADIUS = 140
const RIPPLE_MAX_RADIUS = 260
const RIPPLE_BAND = 28
const RIPPLE_LIMIT = 5
const STAR_COLORS = ['#ffffff', '#dbeafe', '#bfdbfe', '#a5b4fc', '#7dd3fc', '#e0e7ff', '#fde68a']

let ctx: CanvasRenderingContext2D | null = null
let frame = 0
let width = 0
let height = 0
let dpr = 1
let stars: Star[] = []
let spin = 0
let previousTime = 0
let observer: ResizeObserver | null = null
let glowLayer: HTMLCanvasElement | null = null
const ripples: Ripple[] = []

const pointer = { x: -9999, y: -9999, active: false, stamp: 0 }
const reducedMotion =
  typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

function gaussian(): number {
  return (Math.random() + Math.random() + Math.random() - 1.5) / 1.5
}

function buildStars(): void {
  const count = Math.max(90, Math.floor(800 * props.density))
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
      ox: 0,
      oy: 0,
      bloom: 0,
    })
  }
}

function resize(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx) return

  const rect = canvas.getBoundingClientRect()
  width = Math.max(1, Math.round(rect.width || window.innerWidth))
  height = Math.max(1, Math.round(rect.height || window.innerHeight))
  // Cap the backing store: uncapped 3x/4x DPR canvases redraw millions of
  // pixels every frame for detail the eye cannot resolve on a starfield.
  dpr = Math.min(window.devicePixelRatio || 1, 1.25)

  canvas.width = Math.round(width * dpr)
  canvas.height = Math.round(height * dpr)
  canvas.style.width = `${width}px`
  canvas.style.height = `${height}px`
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)

  buildStars()
  buildGlowLayer()
  if (reducedMotion) drawScene(0)
}

/**
 * The nebular dust only changes when the canvas is resized, so it is painted
 * once into an offscreen layer and blitted with a single drawImage per frame
 * instead of re-filling the whole canvas with two radial gradients 60x/s.
 */
function buildGlowLayer(): void {
  glowLayer = null
  if (typeof document === 'undefined') return
  const glow = Math.max(0, props.glowIntensity)
  if (glow <= 0) return

  const cx = width / 2
  const cy = height / 2
  const radius = Math.max(120, Math.min(width, height) * 0.52)

  const layer = document.createElement('canvas')
  layer.width = Math.max(1, Math.round(width * dpr))
  layer.height = Math.max(1, Math.round(height * dpr))
  const g = layer.getContext('2d')
  if (!g) return
  g.setTransform(dpr, 0, 0, dpr, 0, 0)

  const outer = g.createRadialGradient(cx, cy, 0, cx, cy, radius)
  outer.addColorStop(0, `rgba(79, 70, 229, ${0.55 * glow})`)
  outer.addColorStop(0.32, `rgba(2, 132, 199, ${0.24 * glow})`)
  outer.addColorStop(0.66, `rgba(30, 27, 75, ${0.18 * glow})`)
  outer.addColorStop(1, 'rgba(8, 11, 17, 0)')
  g.fillStyle = outer
  g.fillRect(0, 0, width, height)

  const core = g.createRadialGradient(cx, cy, 0, cx, cy, Math.max(12, radius * 0.34))
  core.addColorStop(0, `rgba(226, 232, 240, ${0.16 * glow})`)
  core.addColorStop(0.4, `rgba(129, 140, 248, ${0.14 * glow})`)
  core.addColorStop(1, 'rgba(79, 70, 229, 0)')
  g.fillStyle = core
  g.fillRect(0, 0, width, height)

  glowLayer = layer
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

/**
 * Concentric glass energy ring plus a soft inner bloom. Two strokes on the
 * same path: a fine edge with a radial cyan-to-blue gradient, then a wider,
 * fainter halo so the wavefront reads as glass instead of a hard outline.
 */
function drawRipple(ripple: Ripple): void {
  if (!ctx) return
  const alpha = Math.max(0, Math.min(1, ripple.alpha))
  if (alpha < 0.01) return

  const radius = Math.max(0.5, ripple.radius)
  const edge = ctx.createRadialGradient(
    ripple.x,
    ripple.y,
    Math.max(0, radius - 8),
    ripple.x,
    ripple.y,
    radius + 8,
  )
  edge.addColorStop(0, 'rgba(56, 189, 248, 0)')
  edge.addColorStop(0.8, `rgba(56, 189, 248, ${alpha})`)
  edge.addColorStop(1, `rgba(51, 153, 255, ${alpha * 0.85})`)

  ctx.beginPath()
  ctx.arc(ripple.x, ripple.y, radius, 0, TAU)

  ctx.strokeStyle = `rgba(51, 153, 255, ${alpha * 0.22})`
  ctx.lineWidth = 5
  ctx.stroke()

  ctx.strokeStyle = edge
  ctx.lineWidth = 1.5
  ctx.stroke()

  const inner = ctx.createRadialGradient(ripple.x, ripple.y, 0, ripple.x, ripple.y, radius)
  inner.addColorStop(0, 'rgba(56, 189, 248, 0)')
  inner.addColorStop(0.72, 'rgba(56, 189, 248, 0)')
  inner.addColorStop(0.92, `rgba(51, 153, 255, ${alpha * 0.1})`)
  inner.addColorStop(1, `rgba(51, 153, 255, ${alpha * 0.16})`)
  ctx.fillStyle = inner
  ctx.fill()
}

function drawScene(now: number): void {
  if (!ctx) return

  const delta = previousTime ? Math.min(now - previousTime, 48) : 16
  previousTime = now

  const baseSpeed = Math.max(0.05, props.starSpeed)
  if (!reducedMotion) {
    spin += delta * 0.00048 * baseSpeed

    for (let i = ripples.length - 1; i >= 0; i -= 1) {
      const ripple = ripples[i]
      ripple.radius += (ripple.maxRadius - ripple.radius) * 0.08 + 2.5
      ripple.alpha *= 0.94
      if (ripple.alpha < 0.01 || ripple.radius > ripple.maxRadius * 1.1) ripples.splice(i, 1)
    }
  }

  const cx = width / 2
  const cy = height / 2
  const maxRadius = Math.max(120, Math.min(width, height) * 0.52)
  const focal = Math.max(600, maxRadius * 1.9)
  const cosSpin = Math.cos(spin)
  const sinSpin = Math.sin(spin)
  const cosTilt = Math.cos(TILT)
  const sinTilt = Math.sin(TILT)
  const time = now * 0.001

  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)
  ctx.fillStyle = '#080b11'
  ctx.fillRect(0, 0, width, height)
  if (glowLayer) ctx.drawImage(glowLayer, 0, 0, width, height)

  for (const star of stars) {
    const rx = star.x * cosSpin - star.z * sinSpin
    const rz = star.x * sinSpin + star.z * cosSpin
    const ty = star.y * cosTilt - rz * sinTilt
    const tz = star.y * sinTilt + rz * cosTilt
    const persp = focal / Math.max(focal * 0.45, focal + tz)

    const baseX = cx + rx * persp
    const baseY = cy + ty * persp

    if (!reducedMotion && props.mouseRepulsion && pointer.active) {
      const dx = baseX - pointer.x
      const dy = baseY - pointer.y
      // Cheap box rejection in squared space before paying for the sqrt.
      if (dx > -REPULSION_RADIUS && dx < REPULSION_RADIUS && dy > -REPULSION_RADIUS && dy < REPULSION_RADIUS) {
        const dist2 = dx * dx + dy * dy
        if (dist2 > 0.01 && dist2 < REPULSION_RADIUS * REPULSION_RADIUS) {
          const dist = Math.sqrt(dist2)
          const force = 1 - dist / REPULSION_RADIUS
          star.vx += (dx / dist) * force * 2.6
          star.vy += (dy / dist) * force * 2.6
        }
      }
    }

    if (!reducedMotion) {
      star.vx *= 0.9
      star.vy *= 0.9
    }

    const sx = baseX + star.vx + star.ox
    const sy = baseY + star.vy + star.oy

    // Stars sitting on a ripple wavefront are nudged outward and glimmer
    // briefly, then glide back as the offset decays.
    for (const ripple of ripples) {
      const dx = sx - ripple.x
      const dy = sy - ripple.y
      const reach = ripple.radius + RIPPLE_BAND
      if (dx < -reach || dx > reach || dy < -reach || dy > reach) continue
      const dist = Math.sqrt(dx * dx + dy * dy) || 1
      const gap = Math.abs(dist - ripple.radius)
      if (gap < RIPPLE_BAND) {
        const push = (1 - gap / RIPPLE_BAND) * ripple.alpha
        star.ox += (dx / dist) * push * 1.4
        star.oy += (dy / dist) * push * 1.4
        star.bloom = Math.max(star.bloom, Math.min(1, push * 1.9))
      }
    }

    if (sx < -60 || sx > width + 60 || sy < -60 || sy > height + 60) {
      star.ox *= 0.9
      star.oy *= 0.9
      star.bloom *= 0.92
      continue
    }

    const twinkle = 0.72 + 0.28 * Math.sin(time * star.twinkle + star.phase)
    const alpha = Math.min(1, star.alpha * twinkle * persp + star.bloom * 0.5)
    const size = Math.max(0.35, star.size * persp) * (1 + star.bloom * 0.9)

    if (star.bloom > 0.02) {
      // A flat low-alpha disc instead of a per-star radial gradient: visually
      // equivalent at this size, and no gradient allocation inside the loop.
      ctx.globalAlpha = Math.min(0.3, 0.32 * star.bloom)
      ctx.fillStyle = '#7dd3fc'
      ctx.beginPath()
      ctx.arc(sx, sy, size * 3, 0, TAU)
      ctx.fill()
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

    star.ox *= 0.9
    star.oy *= 0.9
    star.bloom *= 0.92
  }

  ctx.globalAlpha = 1
  for (const ripple of ripples) drawRipple(ripple)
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
  // Repulsion only needs a fresh origin a few times per second; the browser
  // fires pointermove far more often than the canvas can usefully consume it.
  const now = performance.now()
  if (now - pointer.stamp < 50) return
  pointer.stamp = now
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

function onPointerDown(event: PointerEvent): void {
  if (!props.clickWarp) return
  const canvas = canvasRef.value
  if (!canvas) return

  const rect = canvas.getBoundingClientRect()
  const x = event.clientX - rect.left
  const y = event.clientY - rect.top
  if (x < 0 || y < 0 || x > width || y > height) return

  if (ripples.length >= RIPPLE_LIMIT) ripples.shift()
  ripples.push({ x, y, radius: 0, maxRadius: RIPPLE_MAX_RADIUS, alpha: 0.55 })

  if (reducedMotion) drawScene(performance.now())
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
  glowLayer = null
  ctx = null
  stars = []
  ripples.length = 0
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
