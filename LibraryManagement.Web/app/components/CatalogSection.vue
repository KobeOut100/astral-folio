<script setup lang="ts">
import { Motion } from 'motion-v'
import { apiErrorMessage } from '~/utils/api'
import { formatAuthors, padNumber } from '~/utils/format'
import { getCoverTheme, coverMonogram, titleLengthClass } from '~/utils/bookTheme'
import type { Book, Category } from '~/types/library'

const emit = defineEmits<{
  borrow: [bookId: number]
  workspace: []
}>()

const auth = useAuth()
const api = useAuthedApi()

const PAGE_SIZE = 6

const books = ref<Book[]>([])
const categories = ref<Category[]>([])
const total = ref(0)
const totalPages = ref(1)
const page = ref(1)
const query = ref('')
const categoryId = ref<number | null>(null)
const sort = ref<'default' | 'title' | 'available'>('default')
const loading = ref(true)
const loadError = ref('')
const resultsTop = ref<HTMLElement | null>(null)
const searchInput = ref<HTMLInputElement | null>(null)
const section = ref<HTMLElement | null>(null)
const selectedBook = ref<Book | null>(null)
const detailLoading = ref(false)
let requestSerial = 0
let searchTimer: ReturnType<typeof setTimeout> | null = null
let detailPreviousOverflow = ''

const categoryName = computed(() => {
  if (categoryId.value === null) return ''
  return categories.value.find(item => item.id === categoryId.value)?.name ?? ''
})

const hasActiveFilters = computed(() => Boolean(query.value.trim() || categoryId.value !== null || sort.value !== 'default'))

const pageItems = computed<Array<number | 'ellipsis'>>(() => {
  const count = totalPages.value
  if (count <= 7) return Array.from({ length: count }, (_, index) => index + 1)
  const current = page.value
  if (current <= 4) return [1, 2, 3, 4, 5, 'ellipsis', count]
  if (current >= count - 3) return [1, 'ellipsis', count - 4, count - 3, count - 2, count - 1, count]
  return [1, 'ellipsis', current - 1, current, current + 1, 'ellipsis', count]
})

async function loadCategories() {
  try {
    categories.value = await api.getPublic<Category[]>('/api/categories')
  } catch {
    categories.value = []
  }
}

async function loadBooks(options: { silent?: boolean } = {}) {
  const serial = ++requestSerial
  if (!options.silent) loading.value = true
  loadError.value = ''
  const sortByMap = { title: 'Title', available: 'AvailableCopies' } as const
  const sortDirection = sort.value === 'available' ? 'Desc' : 'Asc'
  try {
    const response = await api.getRawPublic<Book[]>('/api/books', {
      query: {
        pageNumber: page.value,
        pageSize: PAGE_SIZE,
        title: query.value.trim() || undefined,
        categoryId: categoryId.value ?? undefined,
        sortBy: sort.value === 'default' ? undefined : sortByMap[sort.value],
        sortDirection: sort.value === 'default' ? undefined : sortDirection,
      },
    })
    if (serial !== requestSerial) return
    const items = Array.isArray(response.data) ? response.data : []
    const headerTotal = Number(response.headers.get('x-total-count'))
    const headerPages = Number(response.headers.get('x-total-pages'))
    total.value = Number.isFinite(headerTotal) && headerTotal >= 0 ? headerTotal : items.length
    totalPages.value = Math.max(1, Number.isFinite(headerPages) && headerPages > 0
      ? headerPages
      : Math.ceil(total.value / PAGE_SIZE))
    if (page.value > totalPages.value) {
      page.value = totalPages.value
      await loadBooks(options)
      return
    }
    books.value = items
  } catch (error) {
    if (serial !== requestSerial) return
    loadError.value = apiErrorMessage(error, '馆藏目录暂时无法加载，请稍后重试。')
    if (!options.silent) books.value = []
  } finally {
    if (serial === requestSerial) loading.value = false
  }
}

function refresh(options: { silent?: boolean } = {}) {
  return loadBooks(options)
}

function scheduleSearch() {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    page.value = 1
    void loadBooks()
  }, 360)
}

watch(query, () => {
  if (!import.meta.client) return
  scheduleSearch()
})

function selectCategory(id: number | null) {
  if (categoryId.value === id) return
  categoryId.value = id
  page.value = 1
  void loadBooks()
}

function changeSort() {
  page.value = 1
  void loadBooks()
}

function clearSearch() {
  if (searchTimer) clearTimeout(searchTimer)
  query.value = ''
  if (!query.value) {
    page.value = 1
    void loadBooks()
  }
}

function resetFilters() {
  if (searchTimer) clearTimeout(searchTimer)
  query.value = ''
  categoryId.value = null
  sort.value = 'default'
  page.value = 1
  void loadBooks()
}

function goToPage(nextPage: number) {
  if (nextPage < 1 || nextPage > totalPages.value || nextPage === page.value) return
  page.value = nextPage
  void loadBooks()
  const behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth'
  nextTick(() => resultsTop.value?.scrollIntoView({ behavior, block: 'start' }))
}

async function focusSearch() {
  if (searchTimer) clearTimeout(searchTimer)
  if (query.value.trim() && !loading.value) {
    // Header search jumps to the catalog and applies whatever has been typed already.
    page.value = 1
    await loadBooks()
  }
  const behavior = window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth'
  section.value?.scrollIntoView({ behavior, block: 'start' })
  nextTick(() => {
    window.setTimeout(() => searchInput.value?.focus({ preventScroll: true }), 380)
  })
}

async function openBook(book: Book) {
  if (searchTimer) clearTimeout(searchTimer)
  selectedBook.value = book
  detailPreviousOverflow = document.body.style.overflow
  document.body.style.overflow = 'hidden'
  detailLoading.value = true
  try {
    const latest = await api.getPublic<Book>(`/api/books/${book.id}`)
    if (selectedBook.value?.id === book.id && latest && typeof latest.id === 'number') selectedBook.value = latest
  } catch {
    // Keep the already verified list snapshot if the detail refresh is temporarily unavailable.
  } finally {
    detailLoading.value = false
  }
}

function closeBook() {
  selectedBook.value = null
  detailLoading.value = false
  if (import.meta.client) document.body.style.overflow = detailPreviousOverflow
}

function requestBorrow() {
  const book = selectedBook.value
  if (!book) return
  closeBook()
  emit('borrow', book.id)
}

function goWorkspace() {
  closeBook()
  emit('workspace')
}

function onDetailKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape' && selectedBook.value) closeBook()
}

onMounted(() => {
  window.addEventListener('keydown', onDetailKeydown)
  void Promise.all([loadCategories(), loadBooks()])
})

onBeforeUnmount(() => {
  if (searchTimer) clearTimeout(searchTimer)
  window.removeEventListener('keydown', onDetailKeydown)
  if (import.meta.client && selectedBook.value) document.body.style.overflow = detailPreviousOverflow
})

defineExpose({ focusSearch, refresh })
</script>

<template>
  <section id="catalog" ref="section" class="catalog-section section-light">
    <div class="section-inner">
      <div class="catalog-heading">
        <Motion
          class="catalog-heading__title"
          :initial="{ opacity: 0, y: 30 }"
          :while-in-view="{ opacity: 1, y: 0 }"
          :transition="{ duration: 0.8, ease: [0.2, 0.8, 0.2, 1] }"
          :viewport="{ once: true, amount: 0.3 }"
        >
          <span class="eyebrow"><i /> THE COLLECTION <b>·</b> 馆藏目录</span>
          <h2>在万卷书海里，<br>找到属于你的<em>星座</em>。</h2>
        </Motion>
        <Motion
          class="catalog-heading__intro"
          :initial="{ opacity: 0, y: 24 }"
          :while-in-view="{ opacity: 1, y: 0 }"
          :transition="{ duration: 0.8, delay: 0.12, ease: [0.2, 0.8, 0.2, 1] }"
          :viewport="{ once: true, amount: 0.3 }"
        >
          <p>每一本馆藏都被认真编目。按书名、分类或可借册数浏览，查看实时在架情况，再把遇见的那一本交给馆员登记借阅。</p>
          <div class="catalog-heading__meta">
            <span><b>{{ categories.length || '—' }}</b> 个馆藏分类</span>
            <span class="catalog-heading__meta-dot" />
            <span>实时同步在架册数</span>
          </div>
        </Motion>
      </div>

      <Motion
        class="catalog-toolbar"
        :initial="{ opacity: 0, y: 22 }"
        :while-in-view="{ opacity: 1, y: 0 }"
        :transition="{ duration: 0.7, delay: 0.1, ease: [0.2, 0.8, 0.2, 1] }"
        :viewport="{ once: true, amount: 0.25 }"
      >
        <form class="catalog-search" role="search" @submit.prevent="scheduleSearch">
          <svg viewBox="0 0 24 24" fill="none" aria-hidden="true">
            <circle cx="10.8" cy="10.8" r="6.6" stroke="currentColor" stroke-width="1.5" />
            <path d="m15.8 15.8 4.5 4.5" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
          </svg>
          <label class="sr-only" for="catalog-search-input">按书名搜索馆藏</label>
          <input
            id="catalog-search-input"
            ref="searchInput"
            v-model="query"
            type="search"
            placeholder="搜索书名，例如：Pride、A Farewell…"
            autocomplete="off"
            @keydown.enter.prevent="scheduleSearch"
          >
          <button v-if="query" type="button" class="catalog-search__clear" aria-label="清除搜索关键词" @click="clearSearch">
            <svg viewBox="0 0 20 20" fill="none" aria-hidden="true"><path d="m5 5 10 10M15 5 5 15" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" /></svg>
          </button>
          <span v-else class="catalog-search__hint">按书名检索</span>
        </form>

        <div class="catalog-sort">
          <label for="catalog-sort-select">排序</label>
          <div class="catalog-sort__control">
            <select id="catalog-sort-select" v-model="sort" @change="changeSort">
              <option value="default">星序推荐</option>
              <option value="title">书名 A–Z</option>
              <option value="available">可借优先</option>
            </select>
            <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="m4 6 4 4 4-4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
          </div>
        </div>

        <div class="catalog-filters" role="group" aria-label="按分类筛选馆藏">
          <button
            type="button"
            class="filter-pill"
            :class="{ 'is-active': categoryId === null }"
            :aria-pressed="categoryId === null"
            @click="selectCategory(null)"
          >
            <span>全部馆藏</span>
          </button>
          <button
            v-for="category in categories"
            :key="category.id"
            type="button"
            class="filter-pill"
            :class="{ 'is-active': categoryId === category.id }"
            :aria-pressed="categoryId === category.id"
            @click="selectCategory(category.id)"
          >
            <span>{{ category.name }}</span>
          </button>
        </div>
      </Motion>

      <div ref="resultsTop" class="catalog-results-head">
        <p aria-live="polite">
          <template v-if="loading">星轨正在检索馆藏…</template>
          <template v-else-if="loadError">目录暂时离线</template>
          <template v-else>
            为你找到 <b>{{ total }}</b> 种馆藏
            <span v-if="categoryName">· 分类「{{ categoryName }}」</span>
            <span v-if="query.trim()">· 书名包含「{{ query.trim() }}」</span>
          </template>
        </p>
        <button v-if="hasActiveFilters" type="button" class="text-link" @click="resetFilters">
          重置筛选
          <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M13 8A5 5 0 1 1 11.5 4.4M13 2.5v3h-3" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" /></svg>
        </button>
      </div>

      <div v-if="loading" class="book-grid" aria-busy="true" aria-label="正在加载馆藏">
        <div v-for="index in PAGE_SIZE" :key="index" class="book-skeleton">
          <div class="book-skeleton__cover" />
          <div class="book-skeleton__line book-skeleton__line--short" />
          <div class="book-skeleton__line" />
          <div class="book-skeleton__line book-skeleton__line--tiny" />
        </div>
      </div>

      <div v-else-if="loadError" class="catalog-state catalog-state--error">
        <span class="catalog-state__glyph">✧</span>
        <h3>星图暂时被云遮住了</h3>
        <p>{{ loadError }}</p>
        <button type="button" class="button button--ink" @click="refresh()">重新加载馆藏</button>
      </div>

      <div v-else-if="books.length === 0" class="catalog-state">
        <span class="catalog-state__glyph">✦</span>
        <h3>这片星域暂时没有匹配的书</h3>
        <p>换一个关键词，或放宽分类条件，也许会遇见意料之外的那一本。</p>
        <button type="button" class="button button--ink" @click="resetFilters">查看全部馆藏</button>
      </div>

      <div v-else class="book-grid">
        <Motion
          v-for="(book, index) in books"
          :key="book.id"
          as="article"
          class="book-card"
          :initial="{ opacity: 0, y: 28 }"
          :while-in-view="{ opacity: 1, y: 0 }"
          :transition="{ duration: 0.6, delay: (index % 3) * 0.07, ease: [0.2, 0.8, 0.2, 1] }"
          :viewport="{ once: true, amount: 0.12 }"
        >
          <button type="button" class="book-card__cover-button" :aria-label="`查看《${book.title}》的馆藏详情`" @click="openBook(book)">
            <span class="book-cover" :class="`book-cover--${getCoverTheme(book.title, book.id)}`">
              <span class="book-cover__spine" />
              <span class="book-cover__grain" />
              <span class="book-cover__frame" />
              <span class="book-cover__stars" aria-hidden="true">
                <i /><i /><i /><i /><i />
              </span>
              <span class="book-cover__ordinal">AF · {{ padNumber(book.id, 3) }}</span>
              <span class="book-cover__monogram" aria-hidden="true">{{ coverMonogram(book.title) || '✦' }}</span>
              <span class="book-cover__title" :class="`is-${titleLengthClass(book.title)}`">{{ book.title }}</span>
              <span class="book-cover__rule" />
              <span class="book-cover__author">{{ formatAuthors(book.authors, ' / ') }}</span>
              <span class="book-cover__edition">{{ book.categoryName }} · ASTRAL FOLIO</span>
            </span>
          </button>

          <div class="book-card__body">
            <div class="book-card__topline">
              <span class="book-card__category">{{ book.categoryName }}</span>
              <span v-if="book.availableCopies > 0" class="availability availability--available">
                <i /> 可借 {{ book.availableCopies }} 册
              </span>
              <span v-else class="availability availability--out">
                <i /> 暂时借罄
              </span>
            </div>
            <h3>{{ book.title }}</h3>
            <p class="book-card__author">{{ formatAuthors(book.authors) }}</p>
            <div class="book-card__footer">
              <span class="book-card__stock">馆藏 <b>{{ book.totalCopies }}</b> 册 · 在架 <b>{{ book.availableCopies }}</b> 册</span>
              <button type="button" class="book-card__link" @click="openBook(book)">
                查看馆藏
                <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
              </button>
            </div>
          </div>
        </Motion>
      </div>

      <nav v-if="!loading && !loadError && totalPages > 1" class="catalog-pagination" aria-label="馆藏分页">
        <button type="button" class="page-arrow" :disabled="page <= 1" aria-label="上一页" @click="goToPage(page - 1)">
          <svg viewBox="0 0 20 20" fill="none" aria-hidden="true"><path d="m12 4-6 6 6 6" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" /></svg>
        </button>
        <template v-for="(item, index) in pageItems" :key="`${item}-${index}`">
          <span v-if="item === 'ellipsis'" class="page-ellipsis">…</span>
          <button
            v-else
            type="button"
            class="page-number"
            :class="{ 'is-current': item === page }"
            :aria-current="item === page ? 'page' : undefined"
            @click="goToPage(item)"
          >
            {{ padNumber(item) }}
          </button>
        </template>
        <button type="button" class="page-arrow" :disabled="page >= totalPages" aria-label="下一页" @click="goToPage(page + 1)">
          <svg viewBox="0 0 20 20" fill="none" aria-hidden="true"><path d="m8 4 6 6-6 6" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" /></svg>
        </button>
        <span class="catalog-pagination__label">第 {{ padNumber(page) }} / {{ padNumber(totalPages) }} 页</span>
      </nav>
    </div>

    <Teleport to="body">
      <Transition name="modal">
        <div v-if="selectedBook" class="book-modal-layer" role="presentation" @click.self="closeBook">
          <div class="book-modal" role="dialog" aria-modal="true" aria-labelledby="book-modal-title">
            <button type="button" class="book-modal__close icon-button" aria-label="关闭馆藏详情" @click="closeBook">
              <svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" /></svg>
            </button>
            <div class="book-modal__visual">
              <span class="book-cover book-cover--featured" :class="`book-cover--${getCoverTheme(selectedBook.title, selectedBook.id)}`">
                <span class="book-cover__spine" />
                <span class="book-cover__grain" />
                <span class="book-cover__frame" />
                <span class="book-cover__stars" aria-hidden="true"><i /><i /><i /><i /><i /></span>
                <span class="book-cover__ordinal">AF · {{ padNumber(selectedBook.id, 3) }}</span>
                <span class="book-cover__monogram" aria-hidden="true">{{ coverMonogram(selectedBook.title) || '✦' }}</span>
                <span class="book-cover__title" :class="`is-${titleLengthClass(selectedBook.title)}`">{{ selectedBook.title }}</span>
                <span class="book-cover__rule" />
                <span class="book-cover__author">{{ formatAuthors(selectedBook.authors, ' / ') }}</span>
                <span class="book-cover__edition">{{ selectedBook.categoryName }} · ASTRAL FOLIO</span>
              </span>
              <span class="book-modal__visual-caption"><i /> ASTRAL FOLIO COLLECTION</span>
            </div>
            <div class="book-modal__content">
              <span class="eyebrow"><i /> {{ selectedBook.categoryName }} <b>·</b> 馆藏编号 AF-{{ padNumber(selectedBook.id, 4) }}</span>
              <h2 id="book-modal-title">{{ selectedBook.title }}</h2>
              <p class="book-modal__authors">{{ formatAuthors(selectedBook.authors) || '佚名' }}</p>

              <div class="book-modal__stock">
                <div>
                  <strong>{{ padNumber(selectedBook.availableCopies) }}</strong>
                  <span>当前可借<br><small>AVAILABLE COPIES</small></span>
                </div>
                <i />
                <div>
                  <strong>{{ padNumber(selectedBook.totalCopies) }}</strong>
                  <span>馆藏总数<br><small>TOTAL COPIES</small></span>
                </div>
                <span class="availability" :class="selectedBook.availableCopies > 0 ? 'availability--available' : 'availability--out'">
                  <i /> {{ selectedBook.availableCopies > 0 ? '在架可借' : '暂时借罄' }}
                </span>
              </div>

              <p class="book-modal__note">
                {{ selectedBook.availableCopies > 0
                  ? '这本书正在架上等待下一位读者。借阅登记与归还由馆员在读者服务区办理，借出后可在“我的借阅”中查看应还日期。'
                  : '目前所有馆藏副本都在读者手中。你可以稍后回来看看，或到馆向馆员咨询归还时间。' }}
              </p>

              <dl class="book-modal__meta">
                <div><dt>馆藏分类</dt><dd>{{ selectedBook.categoryName }}</dd></div>
                <div><dt>作者</dt><dd>{{ formatAuthors(selectedBook.authors) || '佚名' }}</dd></div>
                <div><dt>馆藏状态</dt><dd>{{ selectedBook.availableCopies > 0 ? '开放借阅' : '等待归还' }}</dd></div>
              </dl>

              <div v-if="auth.isLibrarian.value" class="book-modal__actions">
                <button type="button" class="button button--ink" :disabled="detailLoading" @click="requestBorrow">
                  为读者登记借阅
                  <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
                </button>
                <span class="book-modal__action-hint">将带着这本书前往借阅登记表</span>
              </div>
              <div v-else class="book-modal__actions">
                <button type="button" class="button button--ink" @click="goWorkspace">
                  {{ auth.isMember.value ? '查看我的借阅' : '前往读者服务' }}
                  <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
                </button>
                <span class="book-modal__action-hint">借阅与归还均由馆员在服务台操作</span>
              </div>
            </div>
          </div>
        </div>
      </Transition>
    </Teleport>
  </section>
</template>
