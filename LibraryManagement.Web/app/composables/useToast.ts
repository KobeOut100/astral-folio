export type ToastTone = 'success' | 'info' | 'error'

export interface ToastItem {
  id: number
  message: string
  tone: ToastTone
}

export function useToast() {
  const toasts = useState<ToastItem[]>('astral.toasts', () => [])

  function dismiss(id: number) {
    toasts.value = toasts.value.filter(toast => toast.id !== id)
  }

  function notify(message: string, tone: ToastTone = 'success', duration = 4200) {
    if (!import.meta.client) return
    const id = Date.now() + Math.floor(Math.random() * 10_000)
    toasts.value = [...toasts.value.slice(-3), { id, message, tone }]
    if (duration > 0) {
      window.setTimeout(() => dismiss(id), duration)
    }
  }

  return { toasts, notify, dismiss }
}
