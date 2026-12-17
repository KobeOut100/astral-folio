<script setup lang="ts">
import { Motion } from 'motion-v'
import { apiErrorMessage, validationMessages } from '~/utils/api'

type AuthMode = 'login' | 'register'

const props = defineProps<{
  open: boolean
  mode: AuthMode
}>()

const emit = defineEmits<{
  'update:open': [value: boolean]
  'update:mode': [value: AuthMode]
  success: [mode: AuthMode]
}>()

const auth = useAuth()
const { notify } = useToast()
const busy = ref(false)
const errorMessage = ref('')
const showPassword = ref(false)
const firstField = ref<HTMLInputElement | null>(null)
let previousOverflow = ''

const loginForm = reactive({ email: '', password: '' })
const registerForm = reactive({
  firstName: '',
  lastName: '',
  email: '',
  password: '',
  confirmPassword: '',
})

const isLogin = computed(() => props.mode === 'login')

function close() {
  if (busy.value) return
  emit('update:open', false)
}

function switchMode(mode: AuthMode) {
  if (busy.value || mode === props.mode) return
  errorMessage.value = ''
  emit('update:mode', mode)
}

function resetMessages() {
  errorMessage.value = ''
}

function describeError(error: unknown, fallback: string): string {
  const details = validationMessages(error)
  if (details.length > 0) return details.join('；')
  return apiErrorMessage(error, fallback)
}

async function submitLogin() {
  resetMessages()
  if (!loginForm.email.trim() || !loginForm.password) {
    errorMessage.value = '请填写邮箱和密码。'
    return
  }
  busy.value = true
  try {
    const session = await auth.login(loginForm.email, loginForm.password)
    const greeting = session.role === 'Librarian'
      ? '欢迎回到馆员工作台。'
      : session.memberId
        ? `欢迎回来，${session.displayName}。`
        : `欢迎回来，${session.displayName}。`
    notify(greeting, 'success')
    emit('success', 'login')
    emit('update:open', false)
  } catch (error) {
    const status = (error as { status?: number }).status
    errorMessage.value = status === 401
      ? '邮箱或密码不正确，请核对后再试。'
      : describeError(error, '登录未能完成，请稍后重试。')
  } finally {
    busy.value = false
  }
}

async function submitRegister() {
  resetMessages()
  const firstName = registerForm.firstName.trim()
  const lastName = registerForm.lastName.trim()
  const email = registerForm.email.trim()
  if (!firstName || !lastName) {
    errorMessage.value = '请填写你的名字和姓氏。'
    return
  }
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    errorMessage.value = '请输入格式正确的邮箱地址。'
    return
  }
  if (registerForm.password.length < 6) {
    errorMessage.value = '密码长度至少为 6 位，并请包含大小写字母、数字与特殊字符。'
    return
  }
  if (registerForm.password !== registerForm.confirmPassword) {
    errorMessage.value = '两次输入的密码不一致，请重新确认。'
    return
  }
  busy.value = true
  try {
    const { member } = await auth.register({
      firstName,
      lastName,
      email,
      password: registerForm.password,
    })
    notify(`读者证 No.${String(member.id).padStart(4, '0')} 已为你点亮。`, 'success')
    emit('success', 'register')
    emit('update:open', false)
  } catch (error) {
    const message = describeError(error, '注册未能完成，请稍后重试。')
    errorMessage.value = /already|duplicate|exists/i.test(message)
      ? '这个邮箱已经注册过了，请直接登录。'
      : message
  } finally {
    busy.value = false
  }
}

function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape' && props.open) close()
}

watch(() => props.open, async (open) => {
  if (!import.meta.client) return
  if (open) {
    previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    window.addEventListener('keydown', onKeydown)
    await nextTick()
    firstField.value?.focus()
  } else {
    document.body.style.overflow = previousOverflow
    window.removeEventListener('keydown', onKeydown)
    resetMessages()
    showPassword.value = false
    loginForm.password = ''
    registerForm.password = ''
    registerForm.confirmPassword = ''
  }
})

watch(() => props.mode, () => {
  resetMessages()
  nextTick(() => firstField.value?.focus())
})

onBeforeUnmount(() => {
  if (!import.meta.client) return
  window.removeEventListener('keydown', onKeydown)
  if (props.open) document.body.style.overflow = previousOverflow
})
</script>

<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="open" class="auth-layer" role="presentation" @click.self="close">
        <Motion
          class="auth-card"
          role="dialog"
          aria-modal="true"
          aria-labelledby="auth-title"
          :initial="{ opacity: 0, y: 24, scale: 0.97 }"
          :animate="{ opacity: 1, y: 0, scale: 1 }"
          :transition="{ type: 'spring', stiffness: 260, damping: 24 }"
        >
          <button class="auth-card__close icon-button" type="button" aria-label="关闭登录窗口" @click="close">
            <svg viewBox="0 0 24 24" fill="none" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" /></svg>
          </button>

          <div class="auth-card__aside">
            <div class="auth-card__constellation" aria-hidden="true">
              <span v-for="index in 14" :key="index" :style="{ '--i': index }" />
              <svg viewBox="0 0 240 320" fill="none">
                <circle cx="120" cy="160" r="92" stroke="currentColor" stroke-width=".8" stroke-dasharray="2 8" />
                <circle cx="120" cy="160" r="62" stroke="currentColor" stroke-width=".8" opacity=".7" />
                <ellipse cx="120" cy="160" rx="108" ry="36" transform="rotate(-32 120 160)" stroke="currentColor" stroke-width=".9" />
                <path d="M120 73 132 145 204 160 132 175 120 247 108 175 36 160 108 145Z" fill="currentColor" opacity=".82" />
                <circle cx="120" cy="160" r="12" fill="#0b1324" />
                <circle cx="187" cy="79" r="4" fill="currentColor" />
                <circle cx="58" cy="232" r="2.5" fill="currentColor" />
              </svg>
            </div>
            <div class="auth-card__aside-content">
              <span class="eyebrow eyebrow--light"><i /> ASTRAL FOLIO MEMBERSHIP</span>
              <p>“阅读，是借一束他人的光，<br>照见自己尚未命名的星图。”</p>
              <small>星卷图书馆 · 读者与馆员入口</small>
            </div>
          </div>

          <div class="auth-card__main">
            <div class="auth-tabs" role="tablist" aria-label="账户操作">
              <button
                type="button"
                role="tab"
                :aria-selected="isLogin"
                :class="{ 'is-active': isLogin }"
                @click="switchMode('login')"
              >
                欢迎回来
              </button>
              <button
                type="button"
                role="tab"
                :aria-selected="!isLogin"
                :class="{ 'is-active': !isLogin }"
                @click="switchMode('register')"
              >
                办理读者证
              </button>
            </div>

            <div class="auth-card__heading">
              <span class="auth-card__ordinal">{{ isLogin ? '01' : '02' }}</span>
              <h2 id="auth-title">{{ isLogin ? '再次翻开这一页' : '领取你的星卷读者证' }}</h2>
              <p>{{ isLogin ? '登录后，可以查看自己的借阅记录；馆员可管理借书与归还。' : '注册即成为本馆读者并自动登录，读者证号保存在当前浏览器中。' }}</p>
            </div>

            <form v-if="isLogin" class="auth-form" novalidate @submit.prevent="submitLogin">
              <label class="field">
                <span>邮箱 <small>EMAIL</small></span>
                <input
                  ref="firstField"
                  v-model="loginForm.email"
                  type="email"
                  name="email"
                  autocomplete="username"
                  placeholder="reader@example.com"
                  :disabled="busy"
                >
              </label>
              <label class="field">
                <span>密码 <small>PASSWORD</small></span>
                <span class="field__password">
                  <input
                    v-model="loginForm.password"
                    :type="showPassword ? 'text' : 'password'"
                    name="password"
                    autocomplete="current-password"
                    placeholder="输入登录密码"
                    :disabled="busy"
                  >
                  <button type="button" :aria-label="showPassword ? '隐藏密码' : '显示密码'" @click="showPassword = !showPassword">
                    {{ showPassword ? '隐藏' : '显示' }}
                  </button>
                </span>
              </label>
              <p v-if="errorMessage" class="form-error" role="alert">{{ errorMessage }}</p>
              <button class="button button--ink button--full" type="submit" :disabled="busy">
                <span v-if="busy" class="button__spinner" />
                {{ busy ? '正在点亮星灯…' : '进入图书馆' }}
                <svg v-if="!busy" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
              </button>
              <button class="auth-form__switch" type="button" @click="switchMode('register')">
                还没有账户？<b>办理一张读者证</b>
              </button>
            </form>

            <form v-else class="auth-form" novalidate @submit.prevent="submitRegister">
              <div class="auth-form__row">
                <label class="field">
                  <span>名字 <small>FIRST NAME</small></span>
                  <input
                    ref="firstField"
                    v-model="registerForm.firstName"
                    type="text"
                    name="given-name"
                    maxlength="50"
                    autocomplete="given-name"
                    placeholder="例如：知遥"
                    :disabled="busy"
                  >
                </label>
                <label class="field">
                  <span>姓氏 <small>LAST NAME</small></span>
                  <input
                    v-model="registerForm.lastName"
                    type="text"
                    name="family-name"
                    maxlength="50"
                    autocomplete="family-name"
                    placeholder="例如：林"
                    :disabled="busy"
                  >
                </label>
              </div>
              <label class="field">
                <span>邮箱 <small>EMAIL</small></span>
                <input
                  v-model="registerForm.email"
                  type="email"
                  name="email"
                  autocomplete="email"
                  placeholder="将成为你的登录账号"
                  :disabled="busy"
                >
              </label>
              <div class="auth-form__row">
                <label class="field">
                  <span>设置密码 <small>PASSWORD</small></span>
                  <input
                    v-model="registerForm.password"
                    :type="showPassword ? 'text' : 'password'"
                    name="new-password"
                    autocomplete="new-password"
                    placeholder="至少 6 位"
                    :disabled="busy"
                  >
                </label>
                <label class="field">
                  <span>确认密码 <small>CONFIRM</small></span>
                  <input
                    v-model="registerForm.confirmPassword"
                    :type="showPassword ? 'text' : 'password'"
                    name="confirm-password"
                    autocomplete="new-password"
                    placeholder="再输入一次"
                    :disabled="busy"
                  >
                </label>
              </div>
              <label class="auth-form__check">
                <input v-model="showPassword" type="checkbox">
                <span>显示密码</span>
                <small>需包含大小写字母、数字与特殊字符</small>
              </label>
              <p v-if="errorMessage" class="form-error" role="alert">{{ errorMessage }}</p>
              <button class="button button--ink button--full" type="submit" :disabled="busy">
                <span v-if="busy" class="button__spinner" />
                {{ busy ? '正在镌刻你的名字…' : '注册并进入图书馆' }}
                <svg v-if="!busy" viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M3 8h10m0 0L9 4m4 4-4 4" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" /></svg>
              </button>
              <button class="auth-form__switch" type="button" @click="switchMode('login')">
                已经有账户？<b>直接登录</b>
              </button>
            </form>

            <p class="auth-card__privacy">
              <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="M8 1.8 13 4v3.7c0 3.1-2.1 5.3-5 6.5-2.9-1.2-5-3.4-5-6.5V4l5-2.2Z" stroke="currentColor" stroke-width="1.1" /><path d="m5.7 8 1.6 1.6 3-3" stroke="currentColor" stroke-width="1.1" stroke-linecap="round" stroke-linejoin="round" /></svg>
              登录凭据仅发送至本馆服务；读者证信息保存在此浏览器本地，不会上传至第三方。
            </p>
          </div>
        </Motion>
      </div>
    </Transition>
  </Teleport>
</template>
