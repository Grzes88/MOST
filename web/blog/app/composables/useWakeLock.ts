// Keeps the screen on while the cooking mode is open (Screen Wake Lock API). The lock is released by the browser
// when the tab is hidden, so it is asked for again when the tab comes back. Without support: state 'unsupported'.
export type WakeLockState = 'on' | 'off' | 'unsupported'

export function useWakeLock() {
  const state = ref<WakeLockState>('off')
  let sentinel: WakeLockSentinel | null = null
  let wanted = false

  async function request(): Promise<void> {
    if (!('wakeLock' in navigator)) {
      state.value = 'unsupported'
      return
    }
    wanted = true
    try {
      sentinel = await navigator.wakeLock.request('screen')
      state.value = 'on'
      sentinel.addEventListener('release', () => {
        sentinel = null
        state.value = 'off'
      })
    } catch {
      state.value = 'off'
    }
  }

  async function release(): Promise<void> {
    wanted = false
    await sentinel?.release().catch(() => undefined)
    sentinel = null
    if (state.value !== 'unsupported') state.value = 'off'
  }

  function onVisibility(): void {
    if (wanted && document.visibilityState === 'visible' && !sentinel) void request()
  }

  onMounted(() => {
    document.addEventListener('visibilitychange', onVisibility)
    void request()
  })
  onBeforeUnmount(() => {
    document.removeEventListener('visibilitychange', onVisibility)
    void release()
  })

  return { state, request, release }
}
