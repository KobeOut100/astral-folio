<script setup lang="ts">
import { Motion } from 'motion-v'
import { apiErrorMessage, validationMessages } from '~/utils/api'
import { getCoverTheme, titleLengthClass } from '~/utils/bookTheme'
import { LoanStatus } from '~/types/library'
import type { Book, Loan, Member } from '~/types/library'
import type { AuthSession } from '~/composables/useAuth'
import {
  addDaysToDateOnly,
  formatAuthors,
  formatDate,
  fullName,
  loanDueHint,
  loanStatusDisplay,
  padNumber,
  toDateOnly,
} from '~/utils/format'

const emit = defineEmits<{
  auth: [mode: 'login' | 'register']
  'inventory-changed': []
}>()

const auth = useAuth()
const api = useAuthedApi()
const { notify } = useToast()
const root = ref<HTMLElement | null>(null)
const registerSection = ref<HTMLElement | null>(null)

type LoanFilter = 'all' | 'Active' | 'Overdue' | 'Returned'

/* ── Member desk ─────────────────────────────────────────────────────────── */
const memberLoans = ref<Loan[]>([])
const memberLoading = ref(false)
const memberError = ref('')
let memberSerial = 0

const memberStats = computed(() => {
  let active = 0
  let overdue = 0
  let returned = 0
  for (const loan of memberLoans.value) {
    if (loan.status === LoanStatus.Returned) returned += 1
    else {
      active += 1
      if (loan.status === LoanStatus.Overdue) overdue += 1
    }
  }
  return { active, overdue, returned, total: memberLoans.value.length }
})

async function loadMemberLoans(options: { silent?: boolean } = {}) {
  const memberId = auth.session.value?.memberId
  if (!auth.isMember.value || !memberId) {
    memberLoans.value = []
    memberError.value = ''
    memberLoading.value = false
    return
  }
  const serial = ++memberSerial
  if (!options.silent) memberLoading.value = true
  memberError.value = ''
  try {
    const result = await api.get<Loan[]>(`/api/members/${memberId}/loans`)
    if (serial !== memberSerial) return
    memberLoans.value = Array.isArray(result) ? result : []
  } catch (error) {
    if (serial !== memberSerial) return
    memberError.value = apiErrorMessage(error, '暂时无法读取你的借阅记录，请稍后重试。')
    if (!options.silent) memberLoans.value = []
  } finally {
    if (serial === memberSerial) memberLoading.value = false
  }
}

/* ── Librarian desk ──────────────────────────────────────────────────────── */
const librarianTab = ref<'register' | 'circulation'>('register')
const loanFilter = ref<LoanFilter>('all')
const librarianLoans = ref<Loan[]>([])
const filteredLoanTotal = ref(0)
const members = ref<Member[]>([])
const inventoryBooks = ref<Book[]>([])
const librarianLoading = ref(false)
const librarianLoaded = ref(false)
const librarianError = ref('')
const stats = reactive({ active: 0, overdue: 0, returned: 0, totalLoans: 0, members: 0, books: 0 })
let librarianSerial = 0

const memberId = ref<number | null>(null)
const bookId = ref<number | null>(null)
const loanDate = ref('')
const dueDate = ref('')
const loanFormError = ref('')
const submittingLoan = ref(false)
const confirmingReturnId = ref<number | null>(null)
const returningId = ref<number | null>(null)

const loanFilters: Array<{ value: LoanFilter, label: string }> = [
  { value: 'all', label: '全部记录' },
  { value: 'Active', label: '借阅中' },
  { value: 'Overdue', label: '已逾期' },
  { value: 'Returned', label: '已归还' },
]

const chosenBook = computed(() => inventoryBooks.value.find(book => book.id === bookId.value) ?? null)
const chosenMember = computed(() => members.value.find(member => member.id === memberId.value) ?? null)
const activeMembersCount = computed(() => members.value.filter(member => member.isActive).length)

function resetLoanDates(anchor = new Date()) {
  const today = toDateOnly(anchor)
  loanDate.value = today
  dueDate.value = addDaysToDateOnly(today, 14)
}

function resetLoanForm() {
  bookId.value = null
  memberId.value = null
  resetLoanDates()
  loanFormError.value = ''
}

function readTotal(response: { headers: Headers, data: unknown[] }): number {
  const parsed = Number(response.headers.get('x-total-count'))
  return Number.isFinite(parsed) && parsed >= 0 ? parsed : response.data.length
}

async function loadLibrarianData(options: { silent?: boolean } = {}) {
  if (!auth.isLibrarian.value) return
  const serial = ++librarianSerial
  if (!options.silent) librarianLoading.value = true
  librarianError.value = ''
  const listQuery: Record<string, string | number> = {
    pageNumber: 1,
    pageSize: 50,
    sortBy: 'LoanDate',
    sortDirection: 'Desc',
  }
  if (loanFilter.value !== 'all') listQuery.loanStatus = loanFilter.value

  try {
    const [loansResponse, activeResponse, overdueResponse, returnedResponse, membersResponse, booksResponse] = await Promise.all([
      api.getRaw<Loan[]>('/api/loans', { query: listQuery }),
      api.getRaw<Loan[]>('/api/loans', { query: { pageNumber: 1, pageSize: 1, loanStatus: 'Active' } }),
      api.getRaw<Loan[]>('/api/loans', { query: { pageNumber: 1, pageSize: 1, loanStatus: 'Overdue' } }),
      api.getRaw<Loan[]>('/api/loans', { query: { pageNumber: 1, pageSize: 1, loanStatus: 'Returned' } }),
      api.getRaw<Member[]>('/api/members', { query: { pageNumber: 1, pageSize: 50 } }),
      api.getRaw<Book[]>('/api/books', { query: { pageNumber: 1, pageSize: 50, sortBy: 'Title', sortDirection: 'Asc' } }),
    ])
    if (serial !== librarianSerial) return
    librarianLoans.value = Array.isArray(loansResponse.data) ? loansResponse.data : []
    filteredLoanTotal.value = readTotal(loansResponse)
    stats.active = readTotal(activeResponse)
    stats.overdue = readTotal(overdueResponse)
    stats.returned = readTotal(returnedResponse)
    stats.totalLoans = stats.active + stats.overdue + stats.returned
    members.value = Array.isArray(membersResponse.data) ? membersResponse.data : []
    stats.members = readTotal(membersResponse)
    inventoryBooks.value = Array.isArray(booksResponse.data) ? booksResponse.data : []
    stats.books = readTotal(booksResponse)
    librarianLoaded.value = true

    if (memberId.value !== null && !members.value.some(member => member.id === memberId.value && member.isActive)) {
      memberId.value = null
    }
    if (bookId.value !== null && !inventoryBooks.value.some(book => book.id === bookId.value)) {
      bookId.value = null
    }
  } catch (error) {
    if (serial !== librarianSerial) return
    librarianError.value = apiErrorMessage(error, '读者服务数据暂时无法加载，请稍后重试。')
  } finally {
    if (serial === librarianSerial) librarianLoading.value = false
  }
}

function changeLoanFilter(value: LoanFilter) {
  if (loanFilter.value === value) return
  loanFilter.value = value
  confirmingReturnId.value = null
  void loadLibrarianData()
}

function selectLibrarianTab(tab: 'register' | 'circulation') {
  librarianTab.value = tab
  confirmingReturnId.value = null
}

function prepareLoan(id: number) {
  if (!auth.isLibrarian.value) return
  librarianTab.value = 'register'
  bookId.value = id
  loanFormError.value = ''
  if (!loanDate.value || !dueDate.value) resetLoanDates()
  nextTick(() => {
    registerSection.value?.scrollIntoView({
      behavior: window.matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth',
      block: 'center',
    })
  })
}

async function submitLoan() {
  loanFormError.value = ''
  if (memberId.value === null) {
    loanFormError.value = '请先选择一位读者。'
    return
  }
  if (bookId.value === null) {
    loanFormError.value = '请选择要借出的图书。'
    return
  }
  const member = chosenMember.value
  if (member && !member.isActive) {
    loanFormError.value = '这位读者的账户已停用，暂时不能办理借阅。'
    return
  }
  const book = chosenBook.value
  if (book && book.availableCopies <= 0) {
    loanFormError.value = `《${book.title}》目前没有可借副本，请选择其他馆藏。`
    return
  }
  if (!loanDate.value || !dueDate.value) {
    loanFormError.value = '请填写借阅日期与应还日期。'
    return
  }
  if (loanDate.value > dueDate.value) {
    loanFormError.value = '应还日期不能早于借阅日期。'
    return
  }
  submittingLoan.value = true
  try {
    const created = await api.post<Loan>('/api/loans', {
      bookId: bookId.value,
      memberId: memberId.value,
      loanDate: loanDate.value,
      dueDate: dueDate.value,
    })
    notify(`已登记：《${created.bookTitle}》借给 ${fullName(created.memberFirstName, created.memberLastName)}。`, 'success')
    bookId.value = null
    resetLoanDates()
    emit('inventory-changed')
    await loadLibrarianData({ silent: true })
  } catch (error) {
    const details = validationMessages(error)
    loanFormError.value = details.length
      ? details.join('；')
      : apiErrorMessage(error, '借阅登记未能完成，请核对信息后重试。')
  } finally {
    submittingLoan.value = false
  }
}

async function returnLoan(loan: Loan) {
  if (returningId.value !== null) return
  returningId.value = loan.id
  try {
    await api.patch<Loan>(`/api/loans/${loan.id}/return`)
    confirmingReturnId.value = null
    notify(`《${loan.bookTitle}》已办理归还，馆藏已重新上架。`, 'success')
    emit('inventory-changed')
    await loadLibrarianData({ silent: true })
  } catch (error) {
    notify(apiErrorMessage(error, '归还未能完成，请稍后重试。'), 'error')
  } finally {
    returningId.value = null
  }
}

function refreshCurrentView() {
  if (auth.isLibrarian.value) void loadLibrarianData()
  else if (auth.isMember.value) void loadMemberLoans()
}

function onSessionChanged(session: AuthSession | null) {
  confirmingReturnId.value = null
  if (session?.role === 'Librarian') {
    memberLoans.value = []
    librarianError.value = ''
    if (!loanDate.value || !dueDate.value) resetLoanDates()
    void loadLibrarianData()
  } else if (session?.role === 'Member') {
    librarianLoans.value = []
    members.value = []
    inventoryBooks.value = []
    librarianLoaded.value = false
    memberError.value = ''
    void loadMemberLoans()
  } else {
    librarianSerial += 1
    memberSerial += 1
    librarianLoans.value = []
    memberLoans.value = []
    librarianLoaded.value = false
    librarianLoading.value = false
    memberLoading.value = false
  }
}

watch(() => auth.session.value, onSessionChanged)

onMounted(() => {
  auth.init()
  if (!loanDate.value || !dueDate.value) resetLoanDates()
  onSessionChanged(auth.session.value)
})

defineExpose({ prepareLoan })
</script>

<template>
  <section id="workspace" ref="root" class="workspace-section section-dark">
    <div class="workspace-section__stars" aria-hidden="true" />
    <div class="section-inner">
      <Motion
        class="workspace-heading"
        :initial="{ opacity: 0, y: 28 }"
        :while-in-view="{ opacity: 1, y: 0 }"
        :transition="{ duration: 0.8, ease: [0.2, 0.8, 0.2, 1] }"
        :viewport="{ once: true, amount: 0.25 }"
      >
        <div>
          <span class="eyebrow eyebrow--light"><i /> READER SERVICES <b>·</b> 读者服务</span>
          <h2>从一本好书，<br>到下一段<em>阅读旅程</em>。</h2>
        </div>
        <p>同一个入口，两种星轨。读者在这里查看自己的借阅手账；馆员在这里为读者登记借出、办理归还，让每一本书继续流动。</p>
      </Motion>

      <!-- Anonymous: observatory gate -->
      <Motion
        v-if="!auth.isAuthenticated.value"
        class="workspace-gate"
        :initial="{ opacity: 0, scale: 0.97, y: 24 }"
        :while-in-view="{ opacity: 1, scale: 1, y: 0 }"
        :transition="{ duration: 0.8, delay: 0.08, ease: [0.2, 0.8, 0.2, 1] }"
        :viewport="{ once: true, amount: 0.2 }"
      >
        <div class="workspace-gate__orbit" aria-hidden="true">
          <span class="workspace-gate__ring workspace-gate__ring--outer" />
          <span class="workspace-gate__ring workspace-gate__ring--inner" />
          <span class="workspace-gate__planet" />
          <svg viewBox="0 0 32 32" fill="none"><path d="M11 14v-2.6a5 5 0 0 1 10 0V14m-11 0h12a1.5 1.5 0 0 1 1.5 1.5v8A1.5 1.5 0 0 1 22 25H10a1.5 1.5 0 0 1-1.5-1.5v-8A1.5 1.5 0 0 1 10 14Z" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" /></svg>
        </div>
        <div class="workspace-gate__copy">
          <span class="workspace-gate__index">ACCESS · 身份通行证</span>
          <h3>登录，翻开你的借阅手账</h3>
          <p>读者可查看属于自己的借阅记录；本馆馆员可进入工作台办理借出与归还。还没有账户？只需片刻，就能领取一张星卷读者证。</p>
          <div class="workspace-gate__actions">
            <button type="button" class="button button--gold" @click="emit('auth', 'login')">登录账户</button>
            <button type="button" class="button button--ghost-light" @click="emit('auth', 'register')">办理读者证</button>
          </div>
          <small>本馆不提供在线续借或自助借还；所有借阅流转均由馆员登记。</small>
        </div>
        <div class="workspace-gate__roles">
          <div>
            <span>01</span>
            <b>读者手账</b>
            <p>我的借阅 · 应还日期 · 归还记录</p>
          </div>
          <div>
            <span>02</span>
            <b>馆员工作台</b>
            <p>借阅登记 · 归还办理 · 流转总览</p>
          </div>
        </div>
      </Motion>

      <!-- Member desk -->
      <div v-else-if="auth.isMember.value && auth.session.value" class="member-desk">
        <Motion
          class="member-card"
          :initial="{ opacity: 0, x: -24, rotate: -2 }"
          :while-in-view="{ opacity: 1, x: 0, rotate: 0 }"
          :transition="{ duration: 0.85, ease: [0.2, 0.8, 0.2, 1] }"
          :viewport="{ once: true, amount: 0.2 }"
        >
          <div class="member-card__top">
            <span class="member-card__brand">
              <svg viewBox="0 0 32 32" fill="none" aria-hidden="true"><circle cx="16" cy="16" r="13.5" stroke="currentColor" stroke-width="1" opacity=".55" /><path d="M16 6.5 18.4 13.6 25.5 16 18.4 18.4 16 25.5 13.6 18.4 6.5 16 13.6 13.6Z" fill="currentColor" /></svg>
              ASTRAL FOLIO
            </span>
            <span class="member-card__type">READER PASS</span>
          </div>
          <div class="member-card__constellation" aria-hidden="true">
            <span v-for="index in 18" :key="index" :style="{ '--i': index }" />
          </div>
          <div class="member-card__seal" aria-hidden="true">
            <svg viewBox="0 0 160 160" fill="none">
              <circle cx="80" cy="80" r="62" stroke="currentColor" stroke-width="1" />
              <circle cx="80" cy="80" r="52" stroke="currentColor" stroke-width=".7" stroke-dasharray="2 5" />
              <ellipse cx="80" cy="80" rx="70" ry="22" transform="rotate(-28 80 80)" stroke="currentColor" stroke-width=".8" />
              <path d="M80 32 90 70 128 80 90 90 80 128 70 90 32 80 70 70Z" fill="currentColor" opacity=".88" />
              <circle cx="80" cy="80" r="9" fill="#0b1425" />
            </svg>
          </div>
          <div class="member-card__identity">
            <small>持 证 读 者</small>
            <strong>{{ auth.session.value.displayName }}</strong>
            <span>{{ auth.session.value.email }}</span>
          </div>
          <div class="member-card__bottom">
            <div>
              <small>READER NUMBER</small>
              <b>{{ auth.session.value.memberId ? `AF · ${padNumber(auth.session.value.memberId, 4)}` : '待关联' }}</b>
            </div>
            <div class="member-card__validity">
              <small>STATUS</small>
              <b><i /> 有效读者</b>
            </div>
          </div>
        </Motion>

        <div class="member-main">
          <div class="member-main__header">
            <div>
              <span class="desk-kicker">MY READING LEDGER · 我的借阅</span>
              <h3>{{ auth.session.value.displayName }}，这是你的阅读轨迹。</h3>
            </div>
            <button type="button" class="refresh-button" :disabled="memberLoading" @click="loadMemberLoans()">
              <svg viewBox="0 0 18 18" fill="none" aria-hidden="true" :class="{ 'is-spinning': memberLoading }"><path d="M15 9A6 6 0 1 1 13.2 4.8M15 2.8v3.4h-3.4" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" /></svg>
              刷新
            </button>
          </div>

          <div class="member-stats">
            <div class="member-stat member-stat--active">
              <span>未归还</span>
              <b>{{ padNumber(memberStats.active) }}</b>
              <small>本借阅中或逾期的书</small>
            </div>
            <div class="member-stat" :class="{ 'member-stat--alert': memberStats.overdue > 0 }">
              <span>已逾期</span>
              <b>{{ padNumber(memberStats.overdue) }}</b>
              <small>{{ memberStats.overdue > 0 ? '请尽快到馆办理归还' : '当前没有逾期记录' }}</small>
            </div>
            <div class="member-stat">
              <span>已归还</span>
              <b>{{ padNumber(memberStats.returned) }}</b>
              <small>已经完成归还的借阅</small>
            </div>
          </div>

          <div v-if="!auth.session.value.memberId" class="member-notice member-notice--amber">
            <svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><circle cx="12" cy="12" r="9" stroke="currentColor" stroke-width="1.4" /><path d="M12 7.5v5.2l3.2 1.9" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
            <div>
              <strong>当前浏览器尚未关联你的读者证号</strong>
              <p>会员注册时会自动关联；若你是在其他设备注册、现在只是重新登录，系统无法仅凭登录邮箱查到会员编号。请在注册时使用的浏览器登录，或到馆向馆员查询读者证号。</p>
            </div>
          </div>

          <div v-if="memberLoading && memberLoans.length === 0" class="loan-skeletons" aria-busy="true">
            <div v-for="index in 3" :key="index" class="loan-skeleton" />
          </div>

          <div v-else-if="memberError" class="desk-empty desk-empty--error">
            <span>✧</span>
            <h4>借阅手账暂时无法翻开</h4>
            <p>{{ memberError }}</p>
            <button type="button" class="button button--gold button--small" @click="loadMemberLoans()">再试一次</button>
          </div>

          <div v-else-if="auth.session.value.memberId && !memberLoading && memberLoans.length === 0" class="desk-empty">
            <span>✦</span>
            <h4>你的手账还是崭新的一页</h4>
            <p>还没有借阅记录。去馆藏目录里挑一本喜欢的书，再请馆员为你登记借阅吧。</p>
            <a href="#catalog" class="button button--gold button--small">去探索馆藏</a>
          </div>

          <div v-else-if="auth.session.value.memberId" class="member-loans">
            <article v-for="loan in memberLoans" :key="loan.id" class="member-loan">
              <div class="member-loan__cover" :class="`book-cover--${getCoverTheme(loan.bookTitle, loan.bookId)}`">
                <span>{{ padNumber(loan.bookId, 2) }}</span>
              </div>
              <div class="member-loan__info">
                <div class="member-loan__titleline">
                  <h4>{{ loan.bookTitle }}</h4>
                  <span class="loan-status" :class="`loan-status--${loanStatusDisplay(loan.status).tone}`">
                    <i /> {{ loanStatusDisplay(loan.status).label }}
                  </span>
                </div>
                <div class="member-loan__dates">
                  <span><small>借阅日期</small>{{ formatDate(loan.loanDate) }}</span>
                  <i />
                  <span><small>{{ loan.status === LoanStatus.Returned ? '归还日期' : '应还日期' }}</small>{{ formatDate(loan.status === LoanStatus.Returned ? loan.returnDate : loan.dueDate) }}</span>
                </div>
                <p class="member-loan__hint" :class="{ 'is-overdue': loan.status === LoanStatus.Overdue }">
                  {{ loanDueHint(loan) }}
                </p>
              </div>
            </article>
          </div>
        </div>
      </div>

      <!-- Librarian desk -->
      <div v-else-if="auth.isLibrarian.value" class="librarian-desk">
        <div class="librarian-topbar">
          <div class="librarian-tabs" role="tablist" aria-label="馆员工作台功能区">
            <button
              type="button"
              role="tab"
              :aria-selected="librarianTab === 'register'"
              :class="{ 'is-active': librarianTab === 'register' }"
              @click="selectLibrarianTab('register')"
            >
              <span class="librarian-tabs__num">01</span>
              <span><b>借阅登记</b><small>LEND A BOOK</small></span>
            </button>
            <button
              type="button"
              role="tab"
              :aria-selected="librarianTab === 'circulation'"
              :class="{ 'is-active': librarianTab === 'circulation' }"
              @click="selectLibrarianTab('circulation')"
            >
              <span class="librarian-tabs__num">02</span>
              <span><b>借阅流转</b><small>CIRCULATION LEDGER</small></span>
              <i v-if="stats.overdue > 0" class="librarian-tabs__badge">{{ stats.overdue }}</i>
            </button>
          </div>
          <button type="button" class="refresh-button refresh-button--dark" :disabled="librarianLoading" @click="loadLibrarianData()">
            <svg viewBox="0 0 18 18" fill="none" aria-hidden="true" :class="{ 'is-spinning': librarianLoading }"><path d="M15 9A6 6 0 1 1 13.2 4.8M15 2.8v3.4h-3.4" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" /></svg>
            同步最新数据
          </button>
        </div>

        <div class="librarian-stats">
          <div class="librarian-stat">
            <span class="librarian-stat__icon">◐</span>
            <div><small>借阅中 · ACTIVE</small><b>{{ padNumber(stats.active) }}</b></div>
          </div>
          <div class="librarian-stat" :class="{ 'is-alert': stats.overdue > 0 }">
            <span class="librarian-stat__icon">◑</span>
            <div><small>已逾期 · OVERDUE</small><b>{{ padNumber(stats.overdue) }}</b></div>
          </div>
          <div class="librarian-stat">
            <span class="librarian-stat__icon">✓</span>
            <div><small>已归还 · RETURNED</small><b>{{ padNumber(stats.returned) }}</b></div>
          </div>
          <div class="librarian-stat">
            <span class="librarian-stat__icon">✦</span>
            <div><small>注册读者 · MEMBERS</small><b>{{ padNumber(stats.members) }}</b></div>
          </div>
        </div>

        <div v-if="librarianError" class="member-notice member-notice--amber member-notice--spread">
          <svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><circle cx="12" cy="12" r="9" stroke="currentColor" stroke-width="1.4" /><path d="M12 7.5v5.2l3.2 1.9" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
          <div><strong>工作台数据未能同步</strong><p>{{ librarianError }}</p></div>
          <button type="button" class="button button--ghost-light button--small" @click="loadLibrarianData()">重新加载</button>
        </div>

        <!-- Tab 1: new loan -->
        <Transition name="desk-panel" mode="out-in">
          <div v-if="librarianTab === 'register'" key="register" ref="registerSection" class="loan-register">
            <Motion
              class="loan-register__intro"
              :initial="{ opacity: 0, y: 18 }"
              :while-in-view="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.55, ease: [0.2, 0.8, 0.2, 1] }"
              :viewport="{ once: true, amount: 0.2 }"
            >
              <span class="desk-kicker">NEW LOAN · 新借阅登记</span>
              <h3>为一位读者，<br>递出一本好书。</h3>
              <p>选择读者与馆藏，确认借阅周期。登记成功后，系统会立即扣减一册可借副本，并在“借阅流转”中生成记录。</p>
              <ul>
                <li><i>01</i> 仅启用状态的读者可以办理借阅</li>
                <li><i>02</i> 图书必须有可借副本</li>
                <li><i>03</i> 应还日期不能早于借阅日期</li>
              </ul>
            </Motion>

            <Motion
              class="loan-form-card"
              :initial="{ opacity: 0, y: 22 }"
              :while-in-view="{ opacity: 1, y: 0 }"
              :transition="{ duration: 0.6, delay: 0.08, ease: [0.2, 0.8, 0.2, 1] }"
              :viewport="{ once: true, amount: 0.12 }"
            >
              <div class="loan-form-card__head">
                <div>
                  <span class="eyebrow"><i /> LOAN FORM</span>
                  <h4>借阅登记表</h4>
                </div>
                <span class="loan-form-card__stamp">LIBRARIAN ONLY</span>
              </div>

              <form novalidate @submit.prevent="submitLoan">
                <div class="loan-form-grid">
                  <label class="field field--dark">
                    <span>选择读者 <small>MEMBER</small></span>
                    <span class="select-wrap">
                      <select v-model="memberId" :disabled="librarianLoading || submittingLoan" required>
                        <option :value="null" disabled>请选择一位读者…</option>
                        <option v-for="member in members" :key="member.id" :value="member.id" :disabled="!member.isActive">
                          AF-{{ padNumber(member.id, 4) }} · {{ fullName(member.firstName, member.lastName) }}{{ member.isActive ? '' : '（已停用）' }}
                        </option>
                      </select>
                      <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="m4 6 4 4 4-4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
                    </span>
                    <small class="field__assist">{{ activeMembersCount }} 位启用读者可办理借阅</small>
                  </label>

                  <label class="field field--dark">
                    <span>选择馆藏 <small>BOOK</small></span>
                    <span class="select-wrap">
                      <select v-model="bookId" :disabled="librarianLoading || submittingLoan" required>
                        <option :value="null" disabled>请选择要借出的图书…</option>
                        <option v-for="book in inventoryBooks" :key="book.id" :value="book.id">
                          {{ book.title }} · 可借 {{ book.availableCopies }}/{{ book.totalCopies }}
                        </option>
                      </select>
                      <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="m4 6 4 4 4-4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
                    </span>
                    <small class="field__assist">{{ chosenBook ? `《${chosenBook.title}》· 作者 ${formatAuthors(chosenBook.authors)}` : `${inventoryBooks.length} 种馆藏可选` }}</small>
                  </label>

                  <label class="field field--dark">
                    <span>借阅日期 <small>LOAN DATE</small></span>
                    <input v-model="loanDate" type="date" name="loan-date" :disabled="submittingLoan" required>
                  </label>

                  <label class="field field--dark">
                    <span>应还日期 <small>DUE DATE</small></span>
                    <input v-model="dueDate" type="date" name="due-date" :disabled="submittingLoan" required>
                  </label>
                </div>

                <div class="loan-form-card__preview">
                  <span class="loan-form-card__preview-label">借阅预览</span>
                  <p v-if="chosenMember && chosenBook">
                    <b>{{ fullName(chosenMember.firstName, chosenMember.lastName) }}</b> 借阅 <b>《{{ chosenBook.title }}》</b>
                    <template v-if="loanDate && dueDate">，借期 {{ Math.max(0, Math.round((new Date(dueDate).getTime() - new Date(loanDate).getTime()) / 86_400_000)) }} 天。</template>
                  </p>
                  <p v-else>选择读者和图书后，这里会显示本次借阅概览。</p>
                  <div v-if="chosenBook" class="loan-form-card__stock" :class="{ 'is-empty': chosenBook.availableCopies <= 0 }">
                    当前可借 {{ chosenBook.availableCopies }} / {{ chosenBook.totalCopies }} 册
                  </div>
                </div>

                <p v-if="loanFormError" class="form-error form-error--dark" role="alert">{{ loanFormError }}</p>

                <div class="loan-form-card__actions">
                  <button type="button" class="text-link text-link--light" @click="resetLoanForm">清空表单</button>
                  <button type="submit" class="button button--gold" :disabled="submittingLoan || librarianLoading">
                    <span v-if="submittingLoan" class="button__spinner button__spinner--dark" />
                    {{ submittingLoan ? '正在登记借阅…' : '确认登记借阅' }}
                    <svg v-if="!submittingLoan" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
                  </button>
                </div>
              </form>
            </Motion>
          </div>

          <!-- Tab 2: circulation -->
          <div v-else key="circulation" class="circulation-ledger">
            <div class="circulation-ledger__head">
              <div>
                <span class="desk-kicker">CIRCULATION LEDGER · 借阅流转</span>
                <h3>每一本书的去向，都清晰可循。</h3>
              </div>
              <div class="ledger-filters" role="group" aria-label="按借阅状态筛选">
                <button
                  v-for="filter in loanFilters"
                  :key="filter.value"
                  type="button"
                  class="ledger-filter"
                  :class="{ 'is-active': loanFilter === filter.value }"
                  :aria-pressed="loanFilter === filter.value"
                  @click="changeLoanFilter(filter.value)"
                >
                  {{ filter.label }}
                  <span v-if="filter.value === 'all'">{{ stats.totalLoans }}</span>
                  <span v-else-if="filter.value === 'Active'">{{ stats.active }}</span>
                  <span v-else-if="filter.value === 'Overdue'">{{ stats.overdue }}</span>
                  <span v-else>{{ stats.returned }}</span>
                </button>
              </div>
            </div>

            <div v-if="librarianLoading && !librarianLoaded" class="loan-skeletons" aria-busy="true">
              <div v-for="index in 4" :key="index" class="loan-skeleton loan-skeleton--dark" />
            </div>

            <div v-else-if="!librarianError && librarianLoans.length === 0" class="desk-empty desk-empty--dark">
              <span>✧</span>
              <h4>{{ loanFilter === 'all' ? '还没有任何借阅流转记录' : '这个状态下暂时没有记录' }}</h4>
              <p>{{ loanFilter === 'all' ? '登记第一笔借阅后，记录会出现在这里。' : '切换其他状态，查看更早的借阅记录。' }}</p>
              <button v-if="loanFilter === 'all'" type="button" class="button button--gold button--small" @click="selectLibrarianTab('register')">去登记第一笔借阅</button>
              <button v-else type="button" class="button button--ghost-light button--small" @click="changeLoanFilter('all')">查看全部记录</button>
            </div>

            <div v-else-if="!librarianError" class="ledger-table-wrap" :class="{ 'is-refreshing': librarianLoading }">
              <div class="ledger-table-scroll">
                <table class="ledger-table">
                  <thead>
                    <tr>
                      <th>记录</th>
                      <th>读者</th>
                      <th>馆藏</th>
                      <th>借阅日期</th>
                      <th>应还 / 归还</th>
                      <th>状态</th>
                      <th><span class="sr-only">操作</span></th>
                    </tr>
                  </thead>
                  <tbody>
                    <tr v-for="loan in librarianLoans" :key="loan.id">
                      <td data-label="记录"><span class="ledger-id">#{{ padNumber(loan.id, 4) }}</span></td>
                      <td data-label="读者">
                        <span class="ledger-member">
                          <span class="ledger-member__avatar">{{ [...fullName(loan.memberFirstName, loan.memberLastName)][0] ?? '读' }}</span>
                          <span><b>{{ fullName(loan.memberFirstName, loan.memberLastName) }}</b><small>AF-{{ padNumber(loan.memberId, 4) }}</small></span>
                        </span>
                      </td>
                      <td data-label="馆藏"><span class="ledger-book">{{ loan.bookTitle }}</span></td>
                      <td data-label="借阅日期"><span class="ledger-date">{{ formatDate(loan.loanDate) }}</span></td>
                      <td data-label="应还 / 归还">
                        <span class="ledger-date">
                          {{ formatDate(loan.status === LoanStatus.Returned ? loan.returnDate : loan.dueDate) }}
                          <small>{{ loan.status === LoanStatus.Returned ? '归还' : loanDueHint(loan) }}</small>
                        </span>
                      </td>
                      <td data-label="状态">
                        <span class="loan-status" :class="`loan-status--${loanStatusDisplay(loan.status).tone}`">
                          <i /> {{ loanStatusDisplay(loan.status).label }}
                        </span>
                      </td>
                      <td class="ledger-action">
                        <template v-if="loan.status !== LoanStatus.Returned">
                          <template v-if="confirmingReturnId === loan.id">
                            <button type="button" class="ledger-button ledger-button--confirm" :disabled="returningId === loan.id" @click="returnLoan(loan)">
                              {{ returningId === loan.id ? '办理中…' : '确认归还' }}
                            </button>
                            <button type="button" class="ledger-button ledger-button--cancel" :disabled="returningId === loan.id" @click="confirmingReturnId = null">取消</button>
                          </template>
                          <button v-else type="button" class="ledger-button" @click="confirmingReturnId = loan.id">办理归还</button>
                        </template>
                        <span v-else class="ledger-done">已完成</span>
                      </td>
                    </tr>
                  </tbody>
                </table>
              </div>
              <div class="ledger-foot">
                <span>当前筛选共 <b>{{ filteredLoanTotal }}</b> 条记录<template v-if="librarianLoans.length < filteredLoanTotal">，显示最近 {{ librarianLoans.length }} 条</template></span>
                <span>归还日期由服务器当天自动记录</span>
              </div>
            </div>
          </div>
        </Transition>

        <div v-if="librarianLoaded && stats.books > 0 && librarianTab === 'register'" class="librarian-footnote">
          <span>星卷图书馆 · 馆员工作台</span>
          <span>当前目录共 {{ stats.books }} 种馆藏，{{ stats.totalLoans }} 条历史借阅记录</span>
        </div>
      </div>
    </div>
  </section>
</template>
