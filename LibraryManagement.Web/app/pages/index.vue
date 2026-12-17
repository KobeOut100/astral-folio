<script setup lang="ts">
import { Motion } from 'motion-v'

type AuthMode = 'login' | 'register'

const authOpen = ref(false)
const authMode = ref<AuthMode>('login')
const catalogRef = ref<{ focusSearch: () => Promise<void> | void, refresh: (options?: { silent?: boolean }) => Promise<void> } | null>(null)
const workspaceRef = ref<{ prepareLoan: (bookId: number) => void } | null>(null)

const journeySteps = [
  {
    number: '01',
    label: 'DISCOVER',
    title: '在馆藏里，遇见想读的那一本',
    text: '按书名、分类或可借册数浏览实时目录。每一张立体书封都对应一条真实馆藏，在架册数随借还即时更新。',
  },
  {
    number: '02',
    label: 'BORROW',
    title: '在馆员工作台，登记这次相遇',
    text: '登录馆员账户，选择读者、馆藏与借期。确认后系统立即扣减可借副本，并把借阅记录写入流转台账。',
  },
  {
    number: '03',
    label: 'RETURN',
    title: '读毕归还，让故事继续流动',
    text: '读者可以在自己的借阅手账里查看应还与逾期状态。馆员办理归还后，归还日期自动记录，图书重新回到架上。',
  },
]

function openAuth(mode: AuthMode) {
  authMode.value = mode
  authOpen.value = true
}

function focusCatalogSearch() {
  void catalogRef.value?.focusSearch()
}

function handleBorrow(bookId: number) {
  workspaceRef.value?.prepareLoan(bookId)
}

function scrollToWorkspace() {
  const target = document.getElementById('workspace')
  if (!target) return
  const behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth'
  target.scrollIntoView({ behavior, block: 'start' })
}

function handleInventoryChanged() {
  void catalogRef.value?.refresh({ silent: true })
}

function handleAuthSuccess() {
  nextTick(() => scrollToWorkspace())
}
</script>

<template>
  <div class="site-shell">
    <SiteHeader @auth="openAuth" @search="focusCatalogSearch" />

    <main id="main-content">
      <!-- Hero -->
      <section class="hero-section" aria-labelledby="hero-title">
        <div class="hero-section__backdrop" aria-hidden="true">
          <div class="hero-section__aurora" />
          <div class="hero-section__grid" />
          <div class="hero-section__stars hero-section__stars--far" />
          <div class="hero-section__stars hero-section__stars--near" />
          <div class="hero-section__astro-ring" />
        </div>

        <div class="hero section-inner">
          <div class="hero__copy">
            <Motion
              class="hero__eyebrow"
              :initial="{ opacity: 0, y: 18 }"
              :animate="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.7, delay: 0.05, ease: [0.2, 0.8, 0.2, 1] }"
            >
              <span class="eyebrow eyebrow--light"><i /> A LIBRARY AMONG THE STARS <b>·</b> 星卷图书馆</span>
            </Motion>

            <Motion
              as="h1"
              id="hero-title"
              class="hero__title"
              :initial="{ opacity: 0, y: 34 }"
              :animate="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.9, delay: 0.12, ease: [0.2, 0.8, 0.2, 1] }"
            >
              <span>在书页与星辰之间，</span>
              <em>读见更大的世界。</em>
            </Motion>

            <Motion
              as="p"
              class="hero__lead"
              :initial="{ opacity: 0, y: 24 }"
              :animate="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.8, delay: 0.24, ease: [0.2, 0.8, 0.2, 1] }"
            >
              一座把纸本馆藏、借阅流转与三维星图装进同一页的图书馆。找到想读的书，把下一段旅程交给馆员登记，然后在自己的借阅手账里，等它如期归来。
            </Motion>

            <Motion
              class="hero__actions"
              :initial="{ opacity: 0, y: 22 }"
              :animate="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.8, delay: 0.36, ease: [0.2, 0.8, 0.2, 1] }"
            >
              <a href="#catalog" class="button button--gold">
                探索馆藏
                <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
              </a>
              <button type="button" class="button button--ghost-light" @click="openAuth('register')">
                领取你的读者证
                <span class="button__ornament" aria-hidden="true">✦</span>
              </button>
            </Motion>

            <Motion
              class="hero__proof"
              :initial="{ opacity: 0, y: 20 }"
              :animate="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.85, delay: 0.5, ease: [0.2, 0.8, 0.2, 1] }"
            >
              <div>
                <span>01</span>
                <p><b>实时馆藏</b><small>书名 · 分类 · 在架册数</small></p>
              </div>
              <div>
                <span>02</span>
                <p><b>纸本流转</b><small>馆员登记借出与归还</small></p>
              </div>
              <div>
                <span>03</span>
                <p><b>读者手账</b><small>借阅记录与应还日期</small></p>
              </div>
            </Motion>
          </div>

          <Motion
            class="hero__visual"
            :initial="{ opacity: 0, scale: 0.94 }"
            :animate="{ opacity: 1, scale: 1 }"
            :transition="{ duration: 1.25, delay: 0.16, ease: [0.2, 0.8, 0.2, 1] }"
          >
            <span class="hero__visual-coordinate hero__visual-coordinate--top" aria-hidden="true">RA 19h 32m · DEC +12°</span>
            <span class="hero__visual-coordinate hero__visual-coordinate--side" aria-hidden="true">MMXXVI · ASTRAL FOLIO</span>
            <AstralCodex />
            <div class="hero__visual-caption">
              <span class="hero__visual-caption-line" />
              <span>SPECIMEN No. 01 · 交互式三维馆藏装置</span>
            </div>
          </Motion>

          <div class="hero__scroll-cue" aria-hidden="true">
            <span>SCROLL TO EXPLORE</span>
            <i><b /></i>
          </div>
        </div>
      </section>

      <CatalogSection
        ref="catalogRef"
        @borrow="handleBorrow"
        @workspace="scrollToWorkspace"
      />

      <!-- Borrowing ritual -->
      <section id="journey" class="journey-section" aria-labelledby="journey-title">
        <div class="journey-section__aura" aria-hidden="true" />
        <div class="journey-section__stars" aria-hidden="true" />
        <div class="journey section-inner">
          <Motion
            class="journey__visual"
            :initial="{ opacity: 0, scale: 0.93 }"
            :while-in-view="{ opacity: 1, scale: 1 }"
            :transition="{ duration: 1.05, ease: [0.2, 0.8, 0.2, 1] }"
            :viewport="{ once: true, amount: 0.2 }"
          >
            <span class="journey__visual-index" aria-hidden="true">⧗</span>
            <CelestialHourglass />
            <div class="journey__visual-caption">
              <span><i /> 时间之沙 <small>THE HOURGLASS</small></span>
              <p>每一段借期，都值得被认真对待。</p>
            </div>
          </Motion>

          <div class="journey__copy">
            <Motion
              class="journey__heading"
              :initial="{ opacity: 0, y: 28 }"
              :while-in-view="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.8, ease: [0.2, 0.8, 0.2, 1] }"
              :viewport="{ once: true, amount: 0.25 }"
            >
              <span class="eyebrow eyebrow--light"><i /> THE READING RITUAL <b>·</b> 借阅流转</span>
              <h2 id="journey-title">让每一本书，<br><em>继续它的旅程。</em></h2>
              <p>从书架到掌心，再回到等待下一位读者的架上。三个清晰的步骤，把借出、阅读与归还连成一条看得见的轨迹。</p>
            </Motion>

            <ol class="journey-steps">
              <Motion
                v-for="(step, index) in journeySteps"
                :key="step.number"
                as="li"
                class="journey-step"
                :initial="{ opacity: 0, y: 24 }"
                :while-in-view="{ opacity: 1, y: 0 }"
                :transition="{ duration: 0.65, delay: index * 0.08, ease: [0.2, 0.8, 0.2, 1] }"
                :viewport="{ once: true, amount: 0.35 }"
              >
                <span class="journey-step__number">{{ step.number }}</span>
                <div class="journey-step__body">
                  <small>{{ step.label }}</small>
                  <h3>{{ step.title }}</h3>
                  <p>{{ step.text }}</p>
                </div>
              </Motion>
            </ol>

            <Motion
              as="blockquote"
              class="journey__quote"
              :initial="{ opacity: 0, y: 18 }"
              :while-in-view="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.65, delay: 0.12, ease: [0.2, 0.8, 0.2, 1] }"
              :viewport="{ once: true, amount: 0.35 }"
            >
              “书不会被读完，它只会在另一双手里，重新开始。”
              <cite>— 星卷图书馆 · 馆员手记</cite>
            </Motion>
          </div>
        </div>
      </section>

      <WorkspacePanel
        ref="workspaceRef"
        @auth="openAuth"
        @inventory-changed="handleInventoryChanged"
      />
    </main>

    <footer class="site-footer">
      <div class="site-footer__inner section-inner">
        <div class="site-footer__brand">
          <a class="brand brand--footer" href="#top" aria-label="星卷图书馆 · 回到顶部">
            <span class="brand__mark" aria-hidden="true">
              <svg viewBox="0 0 48 48" fill="none">
                <circle cx="24" cy="24" r="21.5" stroke="currentColor" stroke-width="1.2" opacity=".55" />
                <ellipse cx="24" cy="24" rx="19.5" ry="8" transform="rotate(-32 24 24)" stroke="currentColor" stroke-width="1.1" opacity=".7" />
                <path d="M24 8.2 27.2 20.8 39.8 24 27.2 27.2 24 39.8 20.8 27.2 8.2 24 20.8 20.8Z" fill="currentColor" />
                <circle cx="37.5" cy="11.5" r="2.1" fill="currentColor" />
              </svg>
            </span>
            <span class="brand__text">
              <strong>星卷图书馆</strong>
              <small>ASTRAL FOLIO</small>
            </span>
          </a>
          <p>在书页与星辰之间，收藏那些值得被反复翻开的故事。</p>
        </div>

        <div class="site-footer__col">
          <h3>探索馆内</h3>
          <a href="#catalog">馆藏目录</a>
          <a href="#journey">借阅流转</a>
          <a href="#workspace">读者服务</a>
        </div>

        <div class="site-footer__col site-footer__col--note">
          <h3>借阅须知</h3>
          <p>本馆借出与归还均由馆员登记。读者注册后即可查看自己的借阅手账；逾期记录会保留在流转台账中。</p>
        </div>
      </div>
      <div class="site-footer__bottom section-inner">
        <span>© 2026 星卷图书馆 · ASTRAL FOLIO</span>
        <span>纸本馆藏 <i>✦</i> 星图与故事</span>
      </div>
    </footer>

    <AuthModal
      v-model:open="authOpen"
      v-model:mode="authMode"
      @success="handleAuthSuccess"
    />
  </div>
</template>
