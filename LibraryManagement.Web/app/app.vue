<script setup lang="ts">
const { toasts, dismiss } = useToast()
</script>

<template>
  <div id="top" class="site-root">
    <a class="skip-link" href="#main-content">跳到主要内容</a>
    <NuxtPage />

    <Teleport to="body">
      <div class="toast-viewport" aria-live="polite" aria-relevant="additions">
        <TransitionGroup name="toast">
          <div
            v-for="toast in toasts"
            :key="toast.id"
            class="toast"
            :class="`toast--${toast.tone}`"
            :role="toast.tone === 'error' ? 'alert' : 'status'"
          >
            <span class="toast__icon" aria-hidden="true">
              <svg v-if="toast.tone === 'success'" viewBox="0 0 20 20" fill="none"><path d="m4.5 10.3 3.4 3.4 7.6-7.6" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" /></svg>
              <svg v-else-if="toast.tone === 'error'" viewBox="0 0 20 20" fill="none"><path d="M10 5.5v5.3m0 3.2v.1" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" /><circle cx="10" cy="10" r="7.5" stroke="currentColor" stroke-width="1.3" /></svg>
              <svg v-else viewBox="0 0 20 20" fill="none"><path d="m10 2.8 1.8 5.4 5.4 1.8-5.4 1.8L10 17.2 8.2 11.8 2.8 10l5.4-1.8L10 2.8Z" fill="currentColor" /></svg>
            </span>
            <p>{{ toast.message }}</p>
            <button type="button" class="toast__close" aria-label="关闭通知" @click="dismiss(toast.id)">
              <svg viewBox="0 0 16 16" fill="none" aria-hidden="true"><path d="m4 4 8 8m0-8-8 8" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" /></svg>
            </button>
          </div>
        </TransitionGroup>
      </div>
    </Teleport>
  </div>
</template>
