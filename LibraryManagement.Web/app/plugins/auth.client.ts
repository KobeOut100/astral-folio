export default defineNuxtPlugin(() => {
  const auth = useAuth()
  onNuxtReady(() => auth.init())
})
