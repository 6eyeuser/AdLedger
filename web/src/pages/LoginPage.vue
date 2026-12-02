<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import HeatSurface from '../components/HeatSurface.vue'
import ShapeGrid from '../components/ShapeGrid.vue'

const auth = useAuthStore()
const router = useRouter()
const route = useRoute()

const email = ref('admin@northwind.test')
const password = ref('AdLedger!2026')
const fieldError = ref('')
const activeRole = ref('Admin')
const mockMode = import.meta.env.VITE_USE_MOCKS === 'true'

const demoRoles = [
  { role: 'Admin', email: 'admin@northwind.test', password: 'AdLedger!2026' },
  { role: 'Analyst', email: 'analyst@northwind.test', password: 'AdLedger!2026' },
  { role: 'Viewer', email: 'viewer@northwind.test', password: 'AdLedger!2026' },
]

function fill(option: (typeof demoRoles)[number]): void {
  email.value = option.email
  password.value = option.password
  activeRole.value = option.role
  fieldError.value = ''
}

async function submit(): Promise<void> {
  fieldError.value = ''
  if (!email.value.trim()) {
    fieldError.value = 'Enter your email address.'
    return
  }
  if (!password.value) {
    fieldError.value = 'Enter your password.'
    return
  }
  const ok = await auth.login(email.value.trim(), password.value)
  if (!ok) return
  const redirect = typeof route.query.redirect === 'string' ? route.query.redirect : '/overview'
  await router.push(redirect)
}

/* ------------------------------------------------ interactive cursor matrix */
interface MatrixNode {
  col: number
  row: number
  x: number
  y: number
  sx: number
  sy: number
  level: number
}

const stageRef = ref<HTMLElement | null>(null)
const canvasRef = ref<HTMLCanvasElement | null>(null)

let frame = 0
let ctx: CanvasRenderingContext2D | null = null
let observer: ResizeObserver | null = null
let nodes: MatrixNode[] = []
let cols = 0
let rows = 0
let spacing = 28
let stageWidth = 0
let stageHeight = 0
let elapsed = 0
let previousTime = 0

const pointer = { x: 0, y: 0, active: false }
const reducedMotion =
  typeof window !== 'undefined' && window.matchMedia('(prefers-reduced-motion: reduce)').matches

function measure(): void {
  const stage = stageRef.value
  const canvas = canvasRef.value
  if (!stage || !canvas || !ctx) return

  const rect = stage.getBoundingClientRect()
  stageWidth = rect.width
  stageHeight = rect.height
  if (stageWidth === 0 || stageHeight === 0) return

  const dpr = Math.min(window.devicePixelRatio || 1, 2)
  canvas.width = Math.round(stageWidth * dpr)
  canvas.height = Math.round(stageHeight * dpr)
  canvas.style.width = `${stageWidth}px`
  canvas.style.height = `${stageHeight}px`
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0)

  spacing = stageWidth < 520 ? 30 : 28
  cols = Math.max(2, Math.floor(stageWidth / spacing))
  rows = Math.max(2, Math.floor(stageHeight / spacing))
  const originX = (stageWidth - (cols - 1) * spacing) / 2
  const originY = (stageHeight - (rows - 1) * spacing) / 2

  nodes = []
  for (let row = 0; row < rows; row += 1) {
    for (let col = 0; col < cols; col += 1) {
      const x = originX + col * spacing
      const y = originY + row * spacing
      nodes.push({ col, row, x, y, sx: x, sy: y, level: 0 })
    }
  }

  if (reducedMotion) drawStatic()
}

function drawStatic(): void {
  if (!ctx || stageWidth === 0) return
  ctx.clearRect(0, 0, stageWidth, stageHeight)
  ctx.fillStyle = 'rgba(148, 163, 184, 0.18)'
  for (const node of nodes) {
    ctx.beginPath()
    ctx.arc(node.x, node.y, 1.35, 0, Math.PI * 2)
    ctx.fill()
  }
}

function draw(now: number): void {
  if (!ctx) return
  if (stageWidth === 0) return

  const delta = previousTime ? Math.min(now - previousTime, 48) : 16
  previousTime = now
  elapsed += delta

  const ambientX = stageWidth * (0.5 + 0.3 * Math.sin(elapsed * 0.00022))
  const ambientY = stageHeight * (0.46 + 0.28 * Math.cos(elapsed * 0.00018 + 1.1))
  const targetX = pointer.active ? pointer.x : ambientX
  const targetY = pointer.active ? pointer.y : ambientY

  const radius = 168
  ctx.clearRect(0, 0, stageWidth, stageHeight)

  for (const node of nodes) {
    const dx = targetX - node.x
    const dy = targetY - node.y
    const distance = Math.sqrt(dx * dx + dy * dy)
    const influence = Math.max(0, 1 - distance / radius)
    node.level += (influence - node.level) * 0.12
    node.sx = node.x + dx * 0.04 * node.level
    node.sy = node.y + dy * 0.04 * node.level
  }

  // Hairline links between active neighbours only.
  ctx.lineWidth = 1
  for (const node of nodes) {
    if (node.level < 0.14) continue
    const right = node.col + 1 < cols ? nodes[node.row * cols + node.col + 1] : undefined
    const below = node.row + 1 < rows ? nodes[(node.row + 1) * cols + node.col] : undefined
    for (const neighbour of [right, below]) {
      if (!neighbour || neighbour.level < 0.14) continue
      ctx.strokeStyle = `rgba(51, 153, 255, ${0.22 * Math.min(node.level, neighbour.level)})`
      ctx.beginPath()
      ctx.moveTo(node.sx, node.sy)
      ctx.lineTo(neighbour.sx, neighbour.sy)
      ctx.stroke()
    }
  }

  for (const node of nodes) {
    const level = node.level
    ctx.fillStyle = 'rgba(148, 163, 184, 0.18)'
    ctx.beginPath()
    ctx.arc(node.sx, node.sy, 1.35, 0, Math.PI * 2)
    ctx.fill()

    if (level > 0.03) {
      const blue = level > 0.6 ? '56, 189, 248' : '51, 153, 255'
      ctx.fillStyle = `rgba(${blue}, ${Math.min(0.95, level * 1.2)})`
      ctx.beginPath()
      ctx.arc(node.sx, node.sy, 1.35 + 2.4 * level, 0, Math.PI * 2)
      ctx.fill()
    }
  }

  frame = requestAnimationFrame(draw)
}

function onPointerMove(event: PointerEvent): void {
  const stage = stageRef.value
  if (!stage) return
  const rect = stage.getBoundingClientRect()
  pointer.x = event.clientX - rect.left
  pointer.y = event.clientY - rect.top
  pointer.active = true
}

function onPointerLeave(): void {
  pointer.active = false
}

onMounted(() => {
  const canvas = canvasRef.value
  const stage = stageRef.value
  if (!canvas || !stage) return

  ctx = canvas.getContext('2d')
  if (!ctx) return

  measure()
  observer = new ResizeObserver(() => measure())
  observer.observe(stage)

  stage.addEventListener('pointermove', onPointerMove)
  stage.addEventListener('pointerleave', onPointerLeave)

  if (!reducedMotion) frame = requestAnimationFrame(draw)
})

onBeforeUnmount(() => {
  cancelAnimationFrame(frame)
  frame = 0
  const stage = stageRef.value
  if (stage) {
    stage.removeEventListener('pointermove', onPointerMove)
    stage.removeEventListener('pointerleave', onPointerLeave)
  }
  observer?.disconnect()
  observer = null
  ctx = null
  nodes = []
})
</script>

<template>
  <main class="login">
    <!-- Left: focused sign-in -->
    <section class="login__form-panel" aria-label="Sign in to AdNexus">
      <div class="login__form">
        <div class="login__brand">
          <span class="login__mark" aria-hidden="true">
            <svg viewBox="0 0 32 32" width="34" height="34" role="presentation">
              <defs>
                <linearGradient id="login-mark" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0%" stop-color="#66b2ff" />
                  <stop offset="100%" stop-color="#007fff" />
                </linearGradient>
              </defs>
              <rect x="1" y="1" width="30" height="30" rx="9" fill="url(#login-mark)" />
              <path
                d="M10 22.5 16 9l6 13.5"
                fill="none"
                stroke="#fff"
                stroke-width="2.1"
                stroke-linecap="round"
                stroke-linejoin="round"
              />
              <path d="M12.8 18h6.4" stroke="#fff" stroke-width="2.1" stroke-linecap="round" opacity="0.85" />
            </svg>
          </span>
          <span class="login__brand-name">AdNexus</span>
        </div>

        <header class="login__header">
          <h1 class="login__title">Sign in to AdNexus</h1>
          <p class="login__tagline">Multi-tenant ad-analytics &amp; attribution engine</p>
        </header>

        <div class="login__roles" role="group" aria-label="Quick-fill demo credentials">
          <button
            v-for="option in demoRoles"
            :key="option.role"
            type="button"
            class="login__role"
            :class="{ 'login__role--active': activeRole === option.role }"
            :aria-pressed="activeRole === option.role"
            @click="fill(option)"
          >
            <HeatSurface :label="option.role" :active="activeRole === option.role" colors="Neon" shape="Asterisk" />
          </button>
        </div>

        <form class="login__fields" novalidate @submit.prevent="submit">
          <label class="login__label" for="email">Work email</label>
          <el-input
            id="email"
            v-model="email"
            type="email"
            autocomplete="username"
            size="large"
            placeholder="name@company.com"
          />

          <label class="login__label" for="password">Password</label>
          <el-input
            id="password"
            v-model="password"
            type="password"
            show-password
            autocomplete="current-password"
            size="large"
            placeholder="Password"
            @keyup.enter="submit"
          />

          <p v-if="fieldError || auth.error" class="login__error" role="alert">
            {{ fieldError || auth.error }}
          </p>

          <el-button
            type="primary"
            size="large"
            native-type="submit"
            :loading="auth.loading"
            class="login__submit"
          >
            <HeatSurface label="Sign in" colors="Neon" shape="Dots" />
          </el-button>

          <p v-if="mockMode" class="login__meta">
            Preview build · role pills fill the demo accounts only.
          </p>
        </form>
      </div>
    </section>

    <!-- Right: matrix showcase -->
    <section ref="stageRef" class="login__showcase" aria-hidden="true">
      <!-- interactive ShapeGrid behind the floating cards -->
      <div class="login__grid-wrap">
        <ShapeGrid
          shape="square"
          direction="diagonal"
          :line-color="'#2a2734'"
          :hover-color="'#ffffff'"
          :hover-fill-color="'#ffffff'"
          :fill-opacity="0.15"
          :cell-size="40"
          :speed="0.5"
          :tilt-x="0"
          :tilt-y="0"
          :rainbow="false"
        />
      </div>

      <div class="showcase__grid">
        <article class="showcase__card showcase__card--chart">
          <header class="showcase__card-head">
            <span class="showcase__dot" style="background: #4f7df3" />
            <span class="showcase__card-title">Live performance</span>
            <span class="showcase__badge">7d</span>
          </header>
          <svg class="showcase__spark" viewBox="0 0 240 84" preserveAspectRatio="none">
            <defs>
              <linearGradient id="showcase-area" x1="0" y1="0" x2="0" y2="1">
                <stop offset="0%" stop-color="#4f7df3" stop-opacity="0.32" />
                <stop offset="100%" stop-color="#4f7df3" stop-opacity="0" />
              </linearGradient>
            </defs>
            <path
              class="showcase__area"
              d="M2 62 L26 54 L50 58 L74 40 L98 46 L122 30 L146 36 L170 22 L194 28 L218 12 L238 18 L238 82 L2 82 Z"
              fill="url(#showcase-area)"
            />
            <polyline
              class="showcase__line showcase__line--blue"
              points="2,62 26,54 50,58 74,40 98,46 122,30 146,36 170,22 194,28 218,12 238,18"
            />
            <polyline
              class="showcase__line showcase__line--gold"
              points="2,70 26,66 50,60 74,62 98,52 122,50 146,44 170,40 194,38 218,30 238,26"
            />
            <polyline
              class="showcase__line showcase__line--coral"
              points="2,76 26,74 50,72 74,68 98,70 122,62 146,64 170,56 194,58 218,48 238,50"
            />
          </svg>
          <div class="showcase__pills">
            <span class="showcase__pill">ROAS <strong>3.84×</strong></span>
            <span class="showcase__pill">L1 cache <strong>&lt;10ms</strong></span>
          </div>
        </article>

        <article class="showcase__card showcase__card--attribution">
          <header class="showcase__card-head">
            <span class="showcase__dot" style="background: #fbbf24" />
            <span class="showcase__card-title">Multi-touch credit</span>
          </header>
          <ul class="showcase__bars">
            <li>
              <div class="showcase__bar-row">
                <span>Google Ads</span>
                <span class="showcase__bar-value">46%</span>
              </div>
              <span class="showcase__track"
                ><span class="showcase__fill" style="width: 46%; background: #4f7df3"></span
              ></span>
            </li>
            <li>
              <div class="showcase__bar-row">
                <span>Meta</span>
                <span class="showcase__bar-value">31%</span>
              </div>
              <span class="showcase__track"
                ><span class="showcase__fill" style="width: 31%; background: #fbbf24"></span
              ></span>
            </li>
            <li>
              <div class="showcase__bar-row">
                <span>TikTok</span>
                <span class="showcase__bar-value">23%</span>
              </div>
              <span class="showcase__track"
                ><span class="showcase__fill" style="width: 23%; background: #34d399"></span
              ></span>
            </li>
          </ul>
        </article>

      </div>
    </section>
  </main>
</template>

<style scoped>
.login {
  min-height: 100vh;
  display: grid;
  grid-template-columns: minmax(400px, 46%) minmax(0, 1fr);
  background: var(--al-page);
}

/* ------------------------------------------------------------------ form */
.login__form-panel {
  display: grid;
  place-items: center;
  padding: 40px 32px;
  background: var(--al-page);
}

.login__form {
  width: 100%;
  max-width: 420px;
  display: flex;
  flex-direction: column;
  gap: 20px;
  animation: login-enter 280ms ease-out both;
}

@keyframes login-enter {
  from {
    opacity: 0;
    transform: translateY(10px);
  }
  to {
    opacity: 1;
    transform: none;
  }
}

.login__brand {
  display: flex;
  align-items: center;
  gap: 10px;
}

.login__mark {
  display: grid;
  place-items: center;
  filter: drop-shadow(0 0 16px rgba(51, 153, 255, 0.32));
}

.login__brand-name {
  font-size: 16px;
  font-weight: 700;
  letter-spacing: -0.025em;
  color: var(--al-text);
}

.login__header {
  display: flex;
  flex-direction: column;
  gap: 6px;
}

.login__title {
  font-size: 27px;
  line-height: 34px;
  font-weight: 650;
  letter-spacing: -0.025em;
  color: var(--al-text);
}

.login__tagline {
  font-size: 13px;
  line-height: 19px;
  color: var(--al-muted-dim);
}

.login__roles {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 6px;
  padding: 4px;
  border: 1px solid var(--al-border-solid);
  border-radius: 10px;
  background: var(--al-surface);
}

.login__role {
  position: relative;
  overflow: hidden;
  padding: 7px 8px;
  border: 1px solid transparent;
  border-radius: 7px;
  background: transparent;
  color: var(--al-muted);
  font-size: 12px;
  font-weight: 600;
  cursor: pointer;
  transition: border-color var(--al-motion), transform var(--al-motion), box-shadow var(--al-motion);
}

.login__role::before {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  background: radial-gradient(
    200px circle at var(--mx, 50%) var(--my, 50%),
    rgba(51, 153, 255, 0.12),
    rgba(255, 255, 255, 0.03) 45%,
    transparent 75%
  );
  opacity: 0;
  transition: opacity 180ms ease;
}

.login__role:hover::before {
  opacity: 1;
}

.login__role:hover {
  border-color: rgba(51, 153, 255, 0.38);
  transform: translateY(-1px);
}

.login__role--active {
  background: var(--al-accent-soft);
  border-color: var(--al-accent);
  color: var(--al-accent);
  box-shadow: 0 0 0 1px rgba(51, 153, 255, 0.25);
}

.login__role--active::before {
  opacity: 0;
}

.login__role .heat-control {
  position: absolute;
  inset: 0;
}

.login__role .heat-control__label {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
  color: inherit;
}

.login__fields {
  display: flex;
  flex-direction: column;
  gap: 7px;
}

.login__label {
  font-size: 12px;
  font-weight: 600;
  color: var(--al-muted);
  margin-top: 4px;
}

.login__label:first-child {
  margin-top: 0;
}

.login__fields :deep(.el-input__wrapper) {
  background: var(--al-surface);
  min-height: 42px;
}

.login__error {
  margin-top: 4px;
  font-size: 12px;
  line-height: 18px;
  padding: 8px 10px;
  border-radius: 8px;
  color: var(--al-danger);
  background: var(--al-danger-soft);
  border: 1px solid rgba(248, 113, 113, 0.3);
}

.login__submit {
  position: relative;
  width: 100%;
  margin-top: 10px;
  height: 42px;
  font-size: 14px;
  font-weight: 600;
  letter-spacing: 0.01em;
  box-shadow: 0 6px 18px rgba(0, 127, 255, 0.22);
  overflow: hidden;
}

.login__submit:hover {
  box-shadow: 0 8px 22px rgba(51, 153, 255, 0.3);
}

.login__submit .heat-control {
  position: absolute;
  inset: 0;
}

.login__submit .heat-control__label {
  position: absolute;
  inset: 0;
  display: flex;
  align-items: center;
  justify-content: center;
}

.login__meta {
  margin-top: 6px;
  font-size: 11px;
  line-height: 16px;
  color: var(--al-muted-dim);
}

/* --------------------------------------------------------------- showcase */
.login__showcase {
  position: relative;
  overflow: hidden;
  background: var(--al-canvas-deep);
  border-left: 1px solid var(--al-border-solid);
}

.login__grid-wrap {
  position: absolute;
  inset: 0;
  pointer-events: none;
}

.login__showcase::before {
  content: '';
  position: absolute;
  inset: 0;
  background:
    radial-gradient(680px 460px at 22% 18%, rgba(51, 153, 255, 0.13), transparent 62%),
    radial-gradient(620px 420px at 82% 84%, rgba(52, 211, 153, 0.07), transparent 64%);
  pointer-events: none;
}

.login__canvas {
  position: absolute;
  inset: 0;
  display: block;
}

.showcase__grid {
  position: absolute;
  inset: 0;
  pointer-events: none;
  z-index: 1;
}

.showcase__card {
  position: absolute;
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 14px 16px;
  border-radius: 12px;
  background: linear-gradient(155deg, rgba(22, 29, 41, 0.78) 0%, rgba(13, 17, 24, 0.70) 100%);
  -webkit-backdrop-filter: blur(10px) saturate(135%);
  backdrop-filter: blur(10px) saturate(135%);
  border: 1px solid rgba(194, 224, 255, 0.10);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.08),
    0 20px 48px rgba(0, 0, 0, 0.5);
  transition: border-color var(--al-motion), transform var(--al-motion), box-shadow var(--al-motion);
  overflow: hidden;
}

.showcase__card::before {
  content: '';
  position: absolute;
  inset: 0;
  pointer-events: none;
  border-radius: inherit;
  background: radial-gradient(
    280px circle at var(--mx, 50%) var(--my, 50%),
    rgba(51, 153, 255, 0.10),
    rgba(255, 255, 255, 0.02) 45%,
    transparent 75%
  );
  opacity: 0;
  transition: opacity 180ms ease;
}

.showcase__card:hover::before {
  opacity: 1;
}

.showcase__card:hover {
  border-color: rgba(51, 153, 255, 0.34);
  transform: translateY(-1px);
  box-shadow:
    inset 0 1px 0 rgba(255, 255, 255, 0.10),
    0 24px 52px rgba(0, 0, 0, 0.55);
}

.showcase__card > * {
  position: relative;
  z-index: 1;
}

.showcase__card--chart {
  top: 13%;
  left: 9%;
  width: min(340px, 56%);
  animation: card-in 520ms ease-out 80ms both, card-float 7s ease-in-out 700ms infinite;
}

.showcase__card--attribution {
  right: 8%;
  bottom: 22%;
  width: min(300px, 50%);
  animation: card-in 520ms ease-out 200ms both, card-float 8.5s ease-in-out 900ms infinite reverse;
}

@keyframes card-in {
  from {
    opacity: 0;
    transform: translateY(12px);
  }
  to {
    opacity: 1;
    transform: none;
  }
}

@keyframes card-float {
  0%,
  100% {
    transform: translateY(0);
  }
  50% {
    transform: translateY(-6px);
  }
}

.showcase__card-head {
  display: flex;
  align-items: center;
  gap: 7px;
}

.showcase__dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
}

.showcase__card-title {
  font-size: 11.5px;
  font-weight: 600;
  letter-spacing: 0.01em;
  color: var(--al-text);
}

.showcase__badge {
  margin-left: auto;
  font-size: 10px;
  font-weight: 600;
  color: var(--al-muted-dim);
  padding: 0 7px;
  border: 1px solid var(--al-border-strong);
  border-radius: 999px;
}

.showcase__spark {
  width: 100%;
  height: 76px;
}

.showcase__area {
  opacity: 0;
  animation: fade-in 700ms ease-out 420ms both;
}

.showcase__line {
  fill: none;
  stroke-width: 2;
  stroke-linecap: round;
  stroke-linejoin: round;
  stroke-dasharray: 300;
  stroke-dashoffset: 300;
  animation: draw-line 1100ms ease-out 240ms both;
}

.showcase__line--blue {
  stroke: #4f7df3;
}

.showcase__line--gold {
  stroke: #fbbf24;
  animation-delay: 340ms;
}

.showcase__line--coral {
  stroke: #f87171;
  animation-delay: 440ms;
}

@keyframes draw-line {
  to {
    stroke-dashoffset: 0;
  }
}

@keyframes fade-in {
  to {
    opacity: 1;
  }
}

.showcase__pills {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}

.showcase__pill {
  font-size: 10.5px;
  color: var(--al-muted-dim);
  padding: 2px 8px;
  border-radius: 999px;
  border: 1px solid var(--al-border-solid);
  background: rgba(255, 255, 255, 0.02);
}

.showcase__pill strong {
  color: var(--al-text);
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}

.showcase__bars {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.showcase__bar-row {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 11px;
  color: var(--al-muted);
  margin-bottom: 4px;
}

.showcase__bar-value {
  font-variant-numeric: tabular-nums;
  color: var(--al-text);
  font-weight: 600;
}

.showcase__track {
  display: block;
  height: 5px;
  border-radius: 999px;
  background: rgba(255, 255, 255, 0.06);
  overflow: hidden;
}

.showcase__fill {
  display: block;
  height: 100%;
  border-radius: 999px;
  animation: grow-bar 760ms cubic-bezier(0.22, 0.61, 0.36, 1) 420ms both;
}

@keyframes grow-bar {
  from {
    width: 0;
  }
}

@media (prefers-reduced-motion: reduce) {
  .showcase__card,
  .showcase__line,
  .showcase__area,
  .showcase__fill,
  .login__form {
    animation: none;
  }

  .showcase__line {
    stroke-dashoffset: 0;
  }

  .showcase__area {
    opacity: 1;
  }
}

@media (max-width: 900px) {
  .login {
    grid-template-columns: minmax(0, 1fr);
  }

  .login__showcase {
    display: none;
  }

  .login__form-panel {
    padding: 32px 20px;
  }
}
</style>
