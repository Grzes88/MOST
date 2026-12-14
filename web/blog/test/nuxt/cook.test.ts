import { mountSuspended } from '@nuxt/test-utils/runtime'
import { afterEach, describe, expect, it, vi } from 'vitest'
import CookMode from '~/components/cook/CookMode.vue'
import CookStepPhoto from '~/components/cook/CookStepPhoto.vue'
import type { RecipeTimer } from '~/utils/recipeState'
import { settle, zurek } from './support'

const mounted: { unmount: () => void }[] = []
afterEach(() => {
  mounted.splice(0).forEach((wrapper) => wrapper.unmount())
  vi.useRealTimers()
})

async function cook(step = 0, servings = 4, timers: RecipeTimer[] = []) {
  const wrapper = await mountSuspended(CookMode, {
    props: {
      recipe: zurek(),
      url: 'https://blog.example/przepisy/zurek-na-domowym-zakwasie',
      step,
      servings,
      timers,
    },
    attachTo: document.body,
  })
  mounted.push(wrapper)
  return wrapper
}

const button = (wrapper: Awaited<ReturnType<typeof cook>>, text: string) =>
  wrapper.findAll('button').find((candidate) => candidate.text().includes(text))

describe('cooking mode', () => {
  it('shows the step, one segment per step and what the step needs, scaled', async () => {
    const wrapper = await cook(0, 8)
    expect(wrapper.text()).toContain('Krok 1 z 6')
    expect(wrapper.findAll('ol > li')).toHaveLength(6)
    const needed = wrapper
      .find('[aria-labelledby="needed-title"]')
      .text()
      .replace(/\u00a0/g, ' ')
    expect(needed).toContain('800 g')
    expect(needed).toContain('białej kiełbasy')
    expect(wrapper.find('[aria-labelledby="needed-title"] strong').text()).toContain('800')
    expect(wrapper.find('[aria-hidden="true"].font-display').text()).toBe('1')
  })

  it('previews the next step and moves with the buttons, keys and segments', async () => {
    const wrapper = await cook()
    expect(button(wrapper, 'Dalej')?.text()).toContain('Krok 2:')
    await button(wrapper, 'Dalej')?.trigger('click')
    expect(wrapper.emitted('update:step')?.at(-1)).toEqual([1])
    await wrapper.trigger('keydown', { key: 'ArrowLeft' })
    await wrapper.findAll('ol > li button')[4]?.trigger('click')
    expect(wrapper.emitted('update:step')?.at(-1)).toEqual([4])
    await wrapper.trigger('keydown', { key: 'Escape' })
    expect(wrapper.emitted('close')).toHaveLength(1)
  })

  it('ends with "Smacznego!" after the last step', async () => {
    const wrapper = await cook(5, 6)
    expect(button(wrapper, 'Dalej')?.text()).toContain('Koniec gotowania')
    await button(wrapper, 'Dalej')?.trigger('click')
    expect(wrapper.text()).toContain('Smacznego!')
    expect(wrapper.text()).toContain('Wszystkie 6 kroków za Tobą')
    expect(wrapper.text()).toContain('6 porcji')
    await button(wrapper, 'Gotuj od początku')?.trigger('click')
    expect(wrapper.emitted('update:step')?.at(-1)).toEqual([0])
    expect(wrapper.text()).toContain('Krok')
  })

  it('starts a timer counted from its end time and shows several at once', async () => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-14T12:00:00Z'))
    const wrapper = await cook(0)
    await button(wrapper, 'Uruchom minutnik')?.trigger('click')
    const [timers] = wrapper.emitted('update:timers')?.at(-1) as [RecipeTimer[]]
    expect(timers).toHaveLength(1)
    expect(timers[0]).toMatchObject({ step: 0, durationMs: 1_200_000 })
    expect(timers[0]?.endsAt).toBe(Date.parse('2026-12-14T12:20:00Z'))

    await wrapper.setProps({
      timers: [
        ...timers,
        { step: 2, label: 'Ziemniaki', durationMs: 900_000, endsAt: Date.now() + 600_000 },
      ],
    })
    await settle()
    const timerList = wrapper.findAll('[role="timer"]')
    expect(timerList).toHaveLength(2)
    expect(timerList[0]?.text()).toContain('20:00')
    expect(timerList[1]?.text()).toContain('10:00')
    expect(button(wrapper, 'Uruchom minutnik')).toBeUndefined()
  })
})

describe('step photo', () => {
  it('is hidden without a photo', async () => {
    const wrapper = await mountSuspended(CookStepPhoto, {
      props: { photo: null, stepLabel: 'Krok 1 z 6' },
    })
    expect(wrapper.find('button').exists()).toBe(false)
  })

  it('opens full screen and closes with the button', async () => {
    const wrapper = await mountSuspended(CookStepPhoto, {
      props: {
        photo: {
          src: 'https://media.blog.example/krok.webp',
          alt: 'Zasmażka',
          caption: 'Złota, nie brązowa.',
        },
        stepLabel: 'Krok 4 z 6',
      },
    })
    await wrapper.find('button').trigger('click')
    expect(wrapper.find('[role="dialog"]').exists()).toBe(true)
    expect(wrapper.text()).toContain('Złota, nie brązowa.')
    await button(wrapper as never, 'Wróć do kroku')?.trigger('click')
    expect(wrapper.find('[role="dialog"]').exists()).toBe(false)
  })
})
