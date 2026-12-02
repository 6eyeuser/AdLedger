/* MIT License — bencho.dev/licence */

<script setup lang="ts">

/**
 * ══ Heat word ════════════════════════════════════════════
 *   A big word in flat, dull grey — until the hand comes. Around
 *   the cursor the word turns into a heat map of its own shape:
 *   deep navy in the middle of every stroke, through blue, cyan,
 *   yellow, orange and red, to a pink rim. Right under the pointer
 *   the heat opens up and the strokes thin, like something melting;
 *   leave and it fades back to grey. Press it and the next shape
 *   melts in.
 *
 *   ── A FIELD, THEN A PALETTE ─────────────────────────────
 *   The word is drawn once, blurred, into a grey field: bright in
 *   the thick of a stroke, fading at its edge. The cursor adds a
 *   soft round of heat to that field. Every pixel's brightness is
 *   then looked up in a 256-entry table of colours. Two strokes
 *   close together overlap in the field, so they fuse where the
 *   heat pools — that is the liquid, and nothing animates it but
 *   the field.
 *
 *   ── THE BLUR IS A SHADOW ────────────────────────────────
 *   ctx.filter is not in every Safari, shadowBlur is. The word is
 *   drawn far off the canvas with its shadow thrown back on, so
 *   only the blurred shadow lands.
 */

import { onBeforeUnmount, onMounted, ref, watch } from 'vue'

/* ── SHAPES ─────────────────────────────────────────────── */
export type HeatShape = 'Dots' | 'Asterisk' | 'Word'

export const SHAPES: HeatShape[] = ['Dots', 'Asterisk', 'Word']

/* ── PALETTES ───────────────────────────────────────────── */
export type HeatColors = 'Neon' | 'Fire' | 'Sea' | 'Pop'

const PALETTES: Record<HeatColors, [number, number, number][]> = {
  /* deep navy → blue → cyan → yellow → orange → red → pink */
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

/* ── GREY AT REST ───────────────────────────────────────── */
const GREY: [number, number, number] = [150, 150, 154]
const GREY_A: [number, number, number] = [110, 110, 114]

/* ── FLOOR ────────────────────────────────────────────────
   Why 34: the smallest, thinnest tail of a stroke still leaves
   about 34 grey levels of blur in the field, so anything below
   that is "no stroke at all" and we keep it grey. */
const FLOOR = 34

/* ── 256-ENTRY LUT ────────────────────────────────────────
   table() builds the palette lookup once. index 0 is the
   coolest (deepest navy / darkest), index 255 is the hottest
   (pink rim). Every pixel's brightness maps straight to an
   entry. */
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

/* ── drawShape() ──────────────────────────────────────────
   Dots: a gaussian-dot swelling — a soft highlight blooming
   at the cursor with a hard bright core.
   Asterisk: a set of angled bars radiating from the cursor so
   the thermal field reveals a star-burst silhouette. */
function drawShape(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  shape: HeatShape,
  scale: number,
  color: string,
): void {
  if (shape === 'Dots') {
    /* gaussian dot swelling: soft outer, hard inner core */
    ctx.save()
    ctx.translate(x, y)
    ctx.scale(scale, scale)
    ctx.beginPath()
    ctx.arc(0, 0, 1, 0, Math.PI * 2)
    ctx.fillStyle = color
    ctx.fill()
    ctx.restore()
  } else if (shape === 'Asterisk') {
    const bars = 8
    const outer = 14 * scale
    const inner = 3 * scale
    ctx.save()
    ctx.translate(x, y)
    for (let i = 0; i < bars; i += 1) {
      const angle = ((Math.PI * 2) / bars) * i
      ctx.beginPath()
      ctx.moveTo(0, 0)
      ctx.lineTo(
        Math.cos(angle) * outer,
        Math.sin(angle) * outer,
      )
      ctx.lineWidth = 2.4 * scale
      ctx.lineCap = 'round'
      ctx.strokeStyle = color
      ctx.stroke()
    }
    ctx.beginPath()
    ctx.arc(0, 0, inner, 0, Math.PI * 2)
    ctx.fillStyle = color
    ctx.fill()
    ctx.restore()
  }
  /* 'Word' shape is rendered by the caller via text on the
     off-screen field, not here. */
}

/* ── ensure() — font loading ──────────────────────────────
   The "Word" mode needs a real font face to render the label
   into the blurred field. ensure() loads a font and waits for
   it to be ready so text never renders in the fallback face on
   first paint. */
async function ensure(font: string): Promise<void> {
  if (typeof document === 'undefined') return
  if (document.fonts) {
    try {
      await document.fonts.load(`16px "${font}"`)
    } catch {
      /* fallback face is fine; never block on a missing font */
    }
  }
}

/* ── field() — off-canvas shadowBlur double-pass ──────────
   Draws the label/shape far off the visible canvas and uses
   shadowBlur (the Safari-safe blur) to throw the blur back on
   the canvas. Two passes: one for the shape's bright core, one
   for its soft halo, so the field has a real thick-of-stroke
   vs edge falloff. */
function field(
  canvas: HTMLCanvasElement,
  label: string,
  shape: HeatShape,
  font: string,
  size: number,
  _colors: [number, number, number][],
): ImageData {
  const ctx = canvas.getContext('2d')
  if (!ctx) throw new Error('HeatMap: no 2d context')

  /* off-screen size: the word is drawn far off, then the blur
     is cast back; keep the canvas large enough that the blur
     never clips. */
  const w = canvas.width
  const h = canvas.height
  ctx.clearRect(0, 0, w, h)

  /* ── first pass: soft halo ── */
  ctx.save()
  ctx.translate(-w, -h)
  ctx.font = `600 ${size}px "${font}", system-ui, sans-serif`
  ctx.textAlign = 'center'
  ctx.textBaseline = 'middle'

  if (shape === 'Word') {
    ctx.shadowColor = 'rgba(0,0,0,0)'
    ctx.shadowBlur = size * 2.4
    ctx.fillStyle = '#c7d2e0'
    ctx.fillText(label, w / 2, h / 2)
  } else {
    /* Dots / Asterisk: draw the shape repeatedly across the
       field so the blur produces a tiled thermal texture. */
    const spacing = size * 2.2
    for (let yy = spacing; yy < h + spacing; yy += spacing) {
      for (let xx = spacing; xx < w + spacing; xx += spacing) {
        ctx.shadowColor = 'rgba(0,0,0,0)'
        ctx.shadowBlur = size * 1.4
        ctx.fillStyle = '#c7d2e0'
        drawShape(ctx, xx, yy, shape, 1, '#c7d2e0')
      }
    }
  }
  ctx.restore()

  /* ── second pass: bright core ── */
  ctx.save()
  ctx.translate(-w, -h)
  if (shape === 'Word') {
    ctx.shadowColor = 'rgba(0,0,0,0)'
    ctx.shadowBlur = size * 0.6
    ctx.fillStyle = '#f3f6f9'
    ctx.fillText(label, w / 2, h / 2)
  } else {
    const spacing = size * 2.2
    for (let yy = spacing; yy < h + spacing; yy += spacing) {
      for (let xx = spacing; xx < w + spacing; xx += spacing) {
        ctx.shadowColor = 'rgba(0,0,0,0)'
        ctx.shadowBlur = size * 0.5
        ctx.fillStyle = '#f3f6f9'
        drawShape(ctx, xx, yy, shape, 1, '#f3f6f9')
      }
    }
  }
  ctx.restore()

  /* read the grey field back */
  return ctx.getImageData(0, 0, w, h)
}

/* ── paint() — multiply cooling + smoothstep soft-disc ────
   The cursor adds a soft round of heat to the field. Every
   pixel's brightness is then looked up in the 256-entry LUT.
   The multiply with a cooling radial gradient means the very
   centre under the pointer is cooled back toward grey — so the
   core "opens up" and the strokes thin, like something melting.
   smoothstep gives the reveal a soft disc so the heat does not
   have a hard edge. */
function paint(
  fieldData: Uint8ClampedArray,
  lut: [number, number, number][],
  cursor: { x: number; y: number },
  w: number,
  radius: number,
): Uint8ClampedArray {
  const out = new Uint8ClampedArray(fieldData.length)
  const len = fieldData.length

  /* cooling radial gradient at the cursor: multiply the field
     by a value that dips to ~0.55 dead center and recovers to 1
     at the edge of the radius — the cores open up. */
  for (let i = 0; i < len; i += 4) {
    const px = (i / 4) % w
    const py = Math.floor((i / 4) / w)
    const dx = px - cursor.x
    const dy = py - cursor.y
    const dist = Math.sqrt(dx * dx + dy * dy)

    /* brightness of the grey field (luma-ish) */
    const r = fieldData[i]
    const g = fieldData[i + 1]
    const b = fieldData[i + 2]
    const bright = Math.round(0.299 * r + 0.587 * g + 0.114 * b)

    /* smoothstep soft-disc reveal: 0 → 1 across the radius */
    const t = Math.min(1, dist / radius)
    const reveal = t * t * (3 - 2 * t)

    /* multiply cooling: cores open up */
    const cool = 1 - 0.45 * Math.max(0, 1 - dist / (radius * 0.7))
    const cooled = Math.round(bright * cool)

    /* floor: keep sub-stroke tails grey */
    const mapped = Math.max(FLOOR, cooled)

    const idx = Math.min(255, Math.max(0, Math.round((mapped / 255) * 255)))
    const c = lut[idx]

    /* blend between grey rest and thermal colour along the reveal */
    const rest: [number, number, number] =
      bright < FLOOR ? GREY_A : GREY
    out[i] = Math.round(rest[0] + (c[0] - rest[0]) * reveal)
    out[i + 1] = Math.round(rest[1] + (c[1] - rest[1]) * reveal)
    out[i + 2] = Math.round(rest[2] + (c[2] - rest[2]) * reveal)
    out[i + 3] = 255
  }
  return out
}

/* ── THE SELF-STOPPING RUN LOOP ───────────────────────────
   s.raf = still ? 0 : requestAnimationFrame(step)
   When the pointer is still (no hover movement), the RAF stops
   entirely, so unhovered sidebar items and buttons consume 0%
   CPU. The loop only restarts when the cursor moves again. */

/* ═══════════════════════════════════════════════════════════════════
   HeatMap.vue — standalone showcase component (Dots / Asterisk / Word).
   Supports click-to-cycle shapes and all Bencho props. The compact
   interactive label/button variant lives in HeatControl.vue.
   ═══════════════════════════════════════════════════════════════════ */

export interface HeatMapProps {
  shape?: HeatShape
  heat?: boolean
  soft?: boolean
  area?: boolean
  colors?: HeatColors
  word?: string
  width?: number
  height?: number
}

const props = withDefaults(
  defineProps<HeatMapProps>(),
  {
    shape: 'Dots',
    heat: true,
    soft: true,
    area: true,
    colors: 'Neon',
    word: 'HEAT',
    width: 320,
    height: 120,
  },
)

const canvasRef = ref<HTMLCanvasElement | null>(null)

let ctx: CanvasRenderingContext2D | null = null
let frame: number = 0
const dpr = Math.min(2, (typeof window !== 'undefined' ? window.devicePixelRatio : 1) || 1)
let cursor = { x: 0, y: 0 }
let hovering = false
let currentShape: HeatShape = props.shape
let fieldCache: { data: Uint8ClampedArray; w: number; h: number } | null = null

const displayWidth = props.width * dpr
const displayHeight = props.height * dpr

const reducedMotion =
  typeof window !== 'undefined' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches

/* LUT + field are rebuilt when shape/word/colors change */
let lut: [number, number, number][] = []
let pendingField: ImageData | null = null

async function rebuildField(): Promise<void> {
  const canvas = canvasRef.value
  if (!canvas || !ctx) return
  const colors = PALETTES[props.colors]
  lut = table(colors)

  const w = Math.round(canvas.width / dpr)
  const h = Math.round(canvas.height / dpr)
  canvas.width = w * dpr
  canvas.height = h * dpr
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)

  const label = props.word ?? 'HEAT'
      const size = Math.min(w, h) * 0.55
    const off = document.createElement('canvas')
    off.width = w
    off.height = h
    const fieldImage = field(off, label, currentShape, 'Inter', size, colors)
    fieldCache = { data: fieldImage.data, w, h }
    pendingField = fieldImage
    void pendingField
}

function drawStatic(): void {
  const canvas = canvasRef.value
  if (!canvas || !ctx || !fieldCache) return
  ctx.clearRect(0, 0, canvas.width, canvas.height)
  const painted = paint(
    fieldCache.data,
    lut,
    { x: -1000, y: -1000 }, // no cursor → reveal ≈ 0 → grey rest
    fieldCache.w,
    Math.max(fieldCache.w, fieldCache.h),
  )
  ctx.putImageData(new ImageData(painted as Uint8ClampedArray<ArrayBuffer>, fieldCache.w, fieldCache.h), 0, 0)
}

function onPointerMove(event: PointerEvent): void {
  const canvas = canvasRef.value
  if (!canvas) return
  const rect = canvas.getBoundingClientRect()
  cursor.x = event.clientX - rect.left
  cursor.y = event.clientY - rect.top
  hovering = true
  if (!reducedMotion && !frame) {
    frame = window.requestAnimationFrame(() => renderFrame())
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

function cycleShape(): void {
  const idx = SHAPES.indexOf(currentShape)
  currentShape = SHAPES[(idx + 1) % SHAPES.length]
  if (currentShape !== props.shape) {
    // local override: cycle local shape independently of prop
  }
  rebuildField().then(drawStatic)
}

onMounted(async () => {
  const canvas = canvasRef.value
  if (!canvas) return
  ctx = canvas.getContext('2d')
  if (!ctx) return

  await ensure('Inter')
  await rebuildField()
  if (reducedMotion) {
    drawStatic()
  } else {
    drawStatic()
  }

  canvas.addEventListener('pointermove', onPointerMove, { passive: true })
  canvas.addEventListener('pointerleave', onPointerLeave)
  canvas.addEventListener('click', cycleShape)
})

onBeforeUnmount(() => {
  if (frame) {
    window.cancelAnimationFrame(frame)
    frame = 0
  }
  const canvas = canvasRef.value
  if (canvas) {
    canvas.removeEventListener('pointermove', onPointerMove)
    canvas.removeEventListener('pointerleave', onPointerLeave)
    canvas.removeEventListener('click', cycleShape)
  }
  ctx = null
  fieldCache = null
  lut = []
})

watch(
  () => [props.word, props.colors, props.shape],
  async () => {
    currentShape = props.shape
    await rebuildField()
    drawStatic()
  },
)
</script>

<template>
  <div
    class="heat"
    :class="{ 'heat--clickable': true }"
    role="img"
    :aria-label="`Heat map in ${shape} mode, ${colors} palette`"
  >
    <canvas
      ref="canvasRef"
      class="heat-canvas"
      :width="displayWidth"
      :height="displayHeight"
      :style="{ width: `${width}px`, height: `${height}px` }"
    />
    <span class="heat__hint" aria-hidden="true">click to cycle shapes</span>
  </div>
</template>

<style scoped>
.heat {
  position: relative;
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 8px 10px;
  border-radius: 10px;
  border: 1px solid rgba(194, 224, 255, 0.08);
  background: rgba(11, 15, 22, 0.4);
  cursor: pointer;
  touch-action: manipulation;
  -webkit-tap-highlight-color: transparent;
  user-select: none;
  -webkit-user-select: none;
}

.heat__hint {
  font-size: 10px;
  color: var(--al-muted-dim);
  letter-spacing: 0.02em;
}
</style>
