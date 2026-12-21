import { flushPromises } from '@vue/test-utils'
import { mountSuspended } from '@nuxt/test-utils/runtime'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { defineComponent, h, ref } from 'vue'
import { UApp } from '#components'
import RecipeStepIngredients from '~~/layers/content/app/components/recipe/RecipeStepIngredients.vue'
import type { IngredientRow } from '~~/layers/content/app/utils/recipeForm'
import { usePolish } from './support/fakeApi'

const row = (
  key: string,
  quantity: string,
  unit: string,
  name: string,
  note = '',
): IngredientRow => ({
  key,
  quantity,
  unit,
  name,
  note,
  group: '',
})

const INGREDIENTS = [
  row('sour', '500', 'ml', 'zakwas na żurek'),
  row('cheese', '300', 'g', 'ser żółty', 'tarty'),
  row('sausage', '1,5', 'kg', 'biała kiełbasa'),
  row('pepper', '', '', 'pieprz'),
  row('unnamed', '2', '', ''),
]

const mounted: { unmount: () => void }[] = []
afterEach(() => {
  while (mounted.length > 0) mounted.pop()!.unmount()
})
beforeEach(usePolish)

const settle = async () => {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

/** The step's ingredients inside UApp (portals), attached to the document; `keys` is the step's v-model. */
async function mountStep(ingredients: IngredientRow[], initial: string[] = []) {
  const keys = ref<string[]>(initial)
  const Host = defineComponent({
    setup: () => () =>
      h(UApp, null, {
        default: () =>
          h(RecipeStepIngredients, {
            modelValue: keys.value,
            'onUpdate:modelValue': (value: string[]) => (keys.value = value),
            ingredients,
            stepNumber: 1,
          }),
      }),
  })
  const host = document.createElement('div')
  document.body.appendChild(host)
  const wrapper = await mountSuspended(Host, { attachTo: host })
  mounted.push(wrapper)
  return { wrapper, keys }
}

const open = async () => {
  document.body.querySelector<HTMLElement>('[aria-label="Wybierz składniki do kroku 1"]')!.click()
  await settle()
}
const options = () => [...document.body.querySelectorAll<HTMLElement>('[role="option"]')]
const optionTexts = () => options().map((o) => o.textContent?.trim())
const option = (label: string) => options().find((o) => o.textContent?.trim().startsWith(label))!
const search = async (text: string) => {
  const input = document.body.querySelector<HTMLInputElement>(
    'input[placeholder="Szukaj składnika…"]',
  )!
  input.value = text
  input.dispatchEvent(new Event('input'))
  await settle()
}

describe('ingredient picker of a step', () => {
  it('opens a search field and lists named ingredients labelled as on the blog', async () => {
    await mountStep(INGREDIENTS)
    await open()

    expect(document.body.querySelector('input[placeholder="Szukaj składnika…"]')).not.toBeNull()
    expect(optionTexts()).toEqual([
      '500\u00a0ml zakwas na żurek',
      '300\u00a0g ser żółtytarty',
      '1,5\u00a0kg biała kiełbasa',
      'pieprz',
    ])
  })

  it('finds ingredients without Polish letters and by the note', async () => {
    await mountStep(INGREDIENTS)
    await open()

    await search('ser zolty')
    expect(optionTexts()).toEqual(['300\u00a0g ser żółtytarty'])
    await search('kielbasy')
    expect(optionTexts()).toEqual(['1,5\u00a0kg biała kiełbasa'])
    await search('tarty')
    expect(optionTexts()).toEqual(['300\u00a0g ser żółtytarty'])
    await search('cukier')
    expect(optionTexts()).toEqual([])
    expect(document.body.textContent).toContain('Żaden składnik nie pasuje do wyszukiwania.')
  })

  it('picks and unpicks, keeps the order of the list and marks the picked ones', async () => {
    const { wrapper, keys } = await mountStep(INGREDIENTS, ['sausage'])
    expect(wrapper.text()).toContain('1,5\u00a0kg biała kiełbasa')
    await open()
    expect(option('1,5').getAttribute('aria-selected')).toBe('true')
    expect(option('500').getAttribute('aria-selected')).toBe('false')

    option('500').click()
    await settle()
    expect(keys.value).toEqual(['sour', 'sausage'])
    expect(option('500').getAttribute('aria-selected')).toBe('true')

    option('1,5').click()
    await settle()
    expect(keys.value).toEqual(['sour'])
  })

  it('removes an ingredient with the × of its pill', async () => {
    const { keys } = await mountStep(INGREDIENTS, ['sour', 'pepper'])
    document.body.querySelector<HTMLElement>('[aria-label="Usuń pieprz z kroku 1"]')!.click()
    await settle()
    expect(keys.value).toEqual(['sour'])
  })

  it('disables the rest of the list at 20 picked ingredients', async () => {
    const many = Array.from({ length: 21 }, (_, i) => row(`k${i}`, '', '', `składnik ${i + 1}`))
    await mountStep(
      many,
      many.slice(0, 20).map((i) => i.key),
    )
    await open()

    const last = option('składnik 21')
    expect(last.hasAttribute('data-disabled')).toBe(true)
    expect(option('składnik 1').hasAttribute('data-disabled')).toBe(false)
    expect(document.body.textContent).toContain('Maksymalnie 20 składników w kroku.')
  })

  it('says to add named ingredients first when there are none', async () => {
    await mountStep([row('unnamed', '1', '', '')])
    await open()
    expect(document.body.textContent).toContain('Najpierw dodaj składniki z nazwą.')
  })
})
