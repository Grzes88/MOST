import { mountSuspended } from '@nuxt/test-utils/runtime'
import { describe, expect, it } from 'vitest'
import RecipeIngredients from '~/components/recipe/RecipeIngredients.vue'
import RecipeServings from '~/components/recipe/RecipeServings.vue'
import RecipeSteps from '~/components/recipe/RecipeSteps.vue'
import { zurek } from './support'

describe('servings and ingredients', () => {
  it('scales the quantities to the chosen servings', async () => {
    const recipe = zurek()
    const wrapper = await mountSuspended(RecipeIngredients, {
      props: { groups: recipe.ingredientGroups, base: recipe.servings, servings: 6 },
    })
    const text = wrapper.text().replace(/\u00a0/g, ' ')
    expect(text).toContain('750 ml')
    expect(text).toContain('zakwasu na żurek')
    expect(text).toContain('sól i pieprz')
    expect(wrapper.findAll('ul > li').length).toBeGreaterThanOrEqual(11)
  })

  it('stops at 1 and at 12 servings', async () => {
    const wrapper = await mountSuspended(RecipeServings, { props: { base: 4, modelValue: 12 } })
    expect(wrapper.text()).toContain('12 porcji')
    const [fewer, more] = wrapper.findAll('button')
    expect(more?.attributes('disabled')).toBeDefined()
    expect(fewer?.attributes('disabled')).toBeUndefined()
    await fewer?.trigger('click')
    expect(wrapper.emitted('update:modelValue')?.[0]).toEqual([11])

    const one = await mountSuspended(RecipeServings, { props: { base: 4, modelValue: 1 } })
    expect(one.findAll('button')[0]?.attributes('disabled')).toBeDefined()
  })

  it('lists the steps in an ordered list with anchors', async () => {
    const wrapper = await mountSuspended(RecipeSteps, { props: { steps: zurek().steps } })
    const items = wrapper.findAll('ol > li')
    expect(items).toHaveLength(6)
    expect(items[0]?.attributes('id')).toBe('krok-1')
  })
})
