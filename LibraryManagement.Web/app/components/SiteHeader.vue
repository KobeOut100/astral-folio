<script setup lang="ts">
const emit = defineEmits<{
  auth: [mode: 'login' | 'register']
  search: []
}>()

const { session, isAuthenticated, isLibrarian, initials, roleLabel, logout, init } = useAuth()
const { notify } = useToast()
const mobileOpen = ref(false)
const scrolled = ref(false)

function onScroll() {
  scrolled.value = window.scrollY > 24
}

onMounted(() => {
  init()
  onScroll()
  window.addEventListener('scroll', onScroll, { passive: true })
})

onBeforeUnmount(() => window.removeEventListener('scroll', onScroll))

function closeMenu() {
  mobileOpen.value = false
}

function handleLogout() {
  logout()
  closeMenu()
  notify('已安全退出，愿你带着新的故事归来。', 'info')
}

function handleSearch() {
  closeMenu()
  emit('search')
}
</script>

<template>
  <header class="site-header" :class="{ 'is-scrolled': scrolled || mobileOpen }">
    <div class="site-header__inner">
      <a class="brand" href="#top" aria-label="星卷图书馆 · 回到首页" @click="closeMenu">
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

      <nav class="site-nav" aria-label="主导航">
        <a href="#catalog" @click="closeMenu">馆藏目录</a>
        <a href="#journey" @click="closeMenu">借阅流转</a>
        <a href="#workspace" @click="closeMenu">读者服务</a>
      </nav>

      <div class="site-actions">
        <button class="icon-button site-actions__search" type="button" aria-label="搜索馆藏" @click="handleSearch">
          <svg viewBox="0 0 24 24" fill="none" aria-hidden="true">
            <circle cx="11" cy="11" r="6.5" stroke="currentColor" stroke-width="1.6" />
            <path d="m16 16 4.2 4.2" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
          </svg>
        </button>

        <template v-if="isAuthenticated && session">
          <a href="#workspace" class="account-chip" @click="closeMenu">
            <span class="account-chip__avatar">{{ initials }}</span>
            <span class="account-chip__meta">
              <strong>{{ session.displayName }}</strong>
              <small>{{ roleLabel }} · 我的书桌</small>
            </span>
          </a>
          <button class="icon-button site-actions__logout" type="button" aria-label="退出登录" title="退出登录" @click="handleLogout">
            <svg viewBox="0 0 24 24" fill="none" aria-hidden="true">
              <path d="M10 5H6.5A1.5 1.5 0 0 0 5 6.5v11A1.5 1.5 0 0 0 6.5 19H10M9 12h11m0 0-3.5-3.5M20 12l-3.5 3.5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
          </button>
        </template>
        <template v-else>
          <button class="text-button site-actions__login" type="button" @click="emit('auth', 'login')">登录</button>
          <button class="button button--small button--gold site-actions__join" type="button" @click="emit('auth', 'register')">
            加入星卷
            <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
          </button>
        </template>

        <button
          class="icon-button site-menu-toggle"
          type="button"
          :aria-expanded="mobileOpen"
          aria-controls="mobile-menu"
          aria-label="打开导航菜单"
          @click="mobileOpen = !mobileOpen"
        >
          <span :class="{ 'is-open': mobileOpen }" />
        </button>
      </div>
    </div>

    <Transition name="mobile-menu">
      <div v-if="mobileOpen" id="mobile-menu" class="mobile-menu">
        <a href="#catalog" @click="closeMenu">馆藏目录 <span>01</span></a>
        <a href="#journey" @click="closeMenu">借阅流转 <span>02</span></a>
        <a href="#workspace" @click="closeMenu">读者服务 <span>03</span></a>
        <div v-if="!isAuthenticated" class="mobile-menu__actions">
          <button class="button button--ghost-light" type="button" @click="emit('auth', 'login'); closeMenu()">登录账户</button>
          <button class="button button--gold" type="button" @click="emit('auth', 'register'); closeMenu()">加入星卷</button>
        </div>
      </div>
    </Transition>
  </header>
</template>
