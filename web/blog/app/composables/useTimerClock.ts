// The clock of the cooking timers: `now` ticks while a timer runs. A timer that ends while the tab is visible rings
// (a short tone through Web Audio and a vibration); one that ended while the tab was hidden only shows "Gotowe!".
import type { Ref } from 'vue'
import type { RecipeTimer } from '~/utils/recipeState'

/** A timer counts as "just ended" this long after its end, for the ring. */
const RING_WINDOW_MS = 2000

export function useTimerClock(timers: Ref<RecipeTimer[]>) {
  const now = ref(Date.now())
  const rung = new Set<number>()
  let audio: AudioContext | null = null
  let handle: ReturnType<typeof setInterval> | undefined

  /** Called on a tap (starting a timer): browsers allow sound only after one. */
  function unlockSound(): void {
    try {
      audio ??= new AudioContext()
      void audio.resume()
    } catch {
      audio = null
    }
  }

  function ring(): void {
    navigator.vibrate?.([300, 150, 300, 150, 300])
    if (!audio) return
    const start = audio.currentTime
    for (let beep = 0; beep < 3; beep++) {
      const oscillator = audio.createOscillator()
      const gain = audio.createGain()
      oscillator.frequency.value = 880
      gain.gain.setValueAtTime(0.0001, start + beep * 0.45)
      gain.gain.exponentialRampToValueAtTime(0.4, start + beep * 0.45 + 0.02)
      gain.gain.exponentialRampToValueAtTime(0.0001, start + beep * 0.45 + 0.3)
      oscillator.connect(gain).connect(audio.destination)
      oscillator.start(start + beep * 0.45)
      oscillator.stop(start + beep * 0.45 + 0.32)
    }
  }

  function tick(): void {
    now.value = Date.now()
    for (const timer of timers.value) {
      if (timer.endsAt > now.value || rung.has(timer.endsAt)) continue
      rung.add(timer.endsAt)
      if (now.value - timer.endsAt < RING_WINDOW_MS && document.visibilityState === 'visible')
        ring()
    }
  }

  onMounted(() => {
    // Timers that ended before the page was opened never ring.
    for (const timer of timers.value) if (timer.endsAt <= Date.now()) rung.add(timer.endsAt)
    handle = setInterval(tick, 250)
    document.addEventListener('visibilitychange', tick)
  })
  onBeforeUnmount(() => {
    clearInterval(handle)
    document.removeEventListener('visibilitychange', tick)
    void audio?.close().catch(() => undefined)
  })

  return { now, unlockSound }
}
