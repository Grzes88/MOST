import { flushPromises, type DOMWrapper } from '@vue/test-utils'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h } from 'vue'
import { UApp } from '#components'
import RecipesPage from '~~/layers/content/app/pages/[workspace]/recipes/index.vue'
import NewRecipePage from '~~/layers/content/app/pages/[workspace]/recipes/new.vue'
import EditRecipePage from '~~/layers/content/app/pages/[workspace]/recipes/[recipe].vue'
import { ApiError } from '~/utils/api/errors'
import type { ContentCategory, MediaAsset, Recipe, RecipeListItem } from '~/utils/api/types'
import { fakeApi, fieldText, permissions, resetFakeApi, usePolish } from './support/fakeApi'

const { navigate } = vi.hoisted(() => ({ navigate: vi.fn() }))
mockNuxtImport('useApi', () => () => fakeApi)
mockNuxtImport('navigateTo', () => navigate)

const OWNER = [
  'Content.View',
  'Content.Create',
  'Content.Edit',
  'Content.Publish',
  'Content.Delete',
]
const EDITOR = ['Content.View', 'Content.Create', 'Content.Edit']

const SOUR = '0193a5f2-7c1e-7b2a-9d3e-111111111111'
const SAUSAGE = '0193a5f2-7c1e-7b2a-9d3e-222222222222'

const categories: ContentCategory[] = [
  { id: 'c-1', type: 'Recipe', name: 'Zupy', slug: 'zupy', sortOrder: 1 },
  { id: 'c-2', type: 'Recipe', name: 'Desery', slug: 'desery', sortOrder: 2 },
]

const cover: MediaAsset = {
  id: 'img-1',
  contentType: 'image/jpeg',
  width: 1600,
  height: 900,
  sizeBytes: 1000,
  altText: 'Żurek w glinianej misce',
  variants: [
    { url: 'https://media.example/w-1/img-1/400.webp', width: 400, height: 225 },
    { url: 'https://media.example/w-1/img-1/800.webp', width: 800, height: 450 },
  ],
  createdAt: '2026-12-01T10:00:00Z',
}

function recipe(overrides: Partial<Recipe> = {}): Recipe {
  return {
    id: 'r-1',
    title: 'Żurek na domowym zakwasie',
    slug: 'zurek-na-domowym-zakwasie',
    summary: 'Kwaśny, aromatyczny, z białą kiełbasą i jajkiem.',
    categoryId: 'c-1',
    tags: ['tradycyjne', 'wielkanoc'],
    status: 'Draft',
    publishedAt: null,
    seoTitle: null,
    seoDescription: null,
    coverImage: cover,
    recipe: {
      servings: 4,
      prepMinutes: 30,
      cookMinutes: 60,
      difficulty: 'Medium',
      tip: 'Najlepszy dzień po ugotowaniu.',
      ingredients: [
        { key: SOUR, quantity: 500, unit: 'ml', name: 'zakwas na żurek', note: null, group: null },
        {
          key: SAUSAGE,
          quantity: 400,
          unit: 'g',
          name: 'biała kiełbasa',
          note: 'surowa',
          group: null,
        },
      ],
      steps: [
        {
          text: 'Kiełbasę zalej wodą, dodaj liście laurowe i gotuj na małym ogniu.',
          timerSeconds: 1200,
          timerLabel: 'gotowanie kiełbasy',
          ingredientKeys: [SAUSAGE],
        },
      ],
    },
    createdAt: '2026-12-01T10:00:00Z',
    createdBy: 'u-anna',
    updatedAt: '2026-12-06T07:14:00Z',
    updatedBy: 'u-anna',
    version: 752,
    ...overrides,
  }
}

const listItem = (overrides: Partial<RecipeListItem> = {}): RecipeListItem => ({
  id: 'r-1',
  title: 'Żurek na domowym zakwasie',
  slug: 'zurek-na-domowym-zakwasie',
  status: 'Draft',
  categoryId: 'c-1',
  categoryName: 'Zupy',
  tags: [],
  publishedAt: null,
  updatedAt: '2026-12-06T07:14:00Z',
  thumbnail: { url: 'https://media.example/w-1/img-1/400.webp', width: 400, height: 225 },
  ...overrides,
})

const paged = <T>(items: T[]) => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: 1,
})

function apiError(
  statusCode: number,
  code: string,
  errors: Record<string, string[]> | null = null,
) {
  return new ApiError({ code, reason: `reason of ${code}`, errors, traceId: 't', statusCode })
}

/** The edit page inside UApp, which provides tooltips (Podgląd), toasts and overlays as in the panel. */
const EditInApp = defineComponent({
  setup: () => () => h(UApp, null, { default: () => h(EditRecipePage) }),
})

/** Mounted pages are attached to the document (the tests also read popovers and modals there). */
const mounted: { unmount: () => void }[] = []
afterEach(() => {
  while (mounted.length > 0) mounted.pop()!.unmount()
})
async function mountPage(page: Parameters<typeof mountSuspended>[0], route: string) {
  const host = document.createElement('div')
  document.body.appendChild(host)
  const wrapper = await mountSuspended(page, { route, attachTo: host })
  mounted.push(wrapper)
  return wrapper
}

const settle = async () => {
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 0))
  await flushPromises()
}

async function openWorkspace(
  granted: string[] = OWNER,
  role: 'Owner' | 'Editor' | 'Viewer' = 'Owner',
) {
  resetFakeApi()
  navigate.mockReset()
  fakeApi.account.permissions.mockResolvedValue(permissions(role, granted))
  fakeApi.contentCategories.list.mockResolvedValue(paged(categories))
  // The edit page opens the recipe by the slug of its address; the tests answer with recipe r-1 by id.
  fakeApi.recipes.getBySlug.mockImplementation((workspaceId: string) =>
    fakeApi.recipes.get(workspaceId, 'r-1'),
  )
  await usePolish()
  await useSessionStore().loadMe()
  useWorkspaceStore().close()
  await useWorkspaceStore().open('w-1')
  useToast().clear()
  clearNuxtData()
}

const buttonByText = (wrapper: { findAll: (s: string) => DOMWrapper<Element>[] }, text: string) =>
  wrapper.findAll('button').find((b) => b.text() === text)

const byLabel = (label: string) =>
  document.body.querySelector<HTMLElement>(`[aria-label="${label}"]`)

const toastTitles = () => useToast().toasts.value.map((toast) => String(toast.title))

describe('recipe list', () => {
  beforeEach(() => openWorkspace())

  it('shows the recipes with category, status and thumbnail', async () => {
    fakeApi.recipes.list.mockResolvedValue(
      paged([
        listItem(),
        listItem({
          id: 'r-2',
          slug: 'sernik',
          title: 'Sernik',
          status: 'Scheduled',
          publishedAt: '2026-12-24T07:00:00Z',
          categoryName: 'Desery',
          thumbnail: null,
        }),
      ]),
    )
    const wrapper = await mountPage(RecipesPage, '/moja-kuchnia/przepisy')
    await settle()

    expect(fakeApi.recipes.list).toHaveBeenCalledWith('w-1', {
      search: '',
      status: undefined,
      categoryId: undefined,
      page: 1,
      pageSize: 20,
    })
    expect(wrapper.text()).toContain('2 przepisy')
    expect(wrapper.text()).toContain('Szkic')
    expect(wrapper.text()).toContain('Zaplanowany ·')
    expect(wrapper.find('a[href="/moja-kuchnia/przepisy/sernik"]').text()).toBe('Sernik')
    expect(wrapper.find('img[src="https://media.example/w-1/img-1/400.webp"]').exists()).toBe(true)
    expect(wrapper.find('a[href="/moja-kuchnia/przepisy/nowy"]').exists()).toBe(true)
  })

  it('searches by title from the first page', async () => {
    fakeApi.recipes.list.mockResolvedValue(paged([listItem()]))
    const wrapper = await mountPage(RecipesPage, '/moja-kuchnia/przepisy')
    await settle()

    await wrapper.find('input[type="search"]').setValue('żurek')
    await new Promise((resolve) => setTimeout(resolve, 350))
    await settle()

    expect(fakeApi.recipes.list).toHaveBeenLastCalledWith(
      'w-1',
      expect.objectContaining({ search: 'żurek', page: 1 }),
    )
  })

  it('shows the empty state with a link to the first recipe', async () => {
    fakeApi.recipes.list.mockResolvedValue(paged([]))
    const wrapper = await mountPage(RecipesPage, '/moja-kuchnia/przepisy')
    await settle()

    expect(wrapper.text()).toContain('Nie ma jeszcze przepisów.')
    expect(wrapper.findAll('a[href="/moja-kuchnia/przepisy/nowy"]').length).toBeGreaterThanOrEqual(
      2,
    )
  })

  it('hides "New recipe" without Content.Create', async () => {
    await openWorkspace(['Content.View'], 'Viewer')
    fakeApi.recipes.list.mockResolvedValue(paged([]))
    const wrapper = await mountPage(RecipesPage, '/moja-kuchnia/przepisy')
    await settle()

    expect(wrapper.find('a[href="/moja-kuchnia/przepisy/nowy"]').exists()).toBe(false)
  })
})

describe('recipe categories', () => {
  beforeEach(async () => {
    await openWorkspace()
    fakeApi.recipes.list.mockResolvedValue(paged([]))
  })

  const mountCategories = async () => {
    const wrapper = await mountPage(RecipesPage, '/moja-kuchnia/kategorie')
    await settle()
    return wrapper
  }

  it('adds a category', async () => {
    fakeApi.contentCategories.create.mockResolvedValue('c-3')
    const wrapper = await mountCategories()

    await wrapper.find('input[placeholder="Np. Zupy"]').setValue('Ciasta')
    await wrapper.findAll('form').at(-1)!.trigger('submit')
    await settle()

    expect(fakeApi.contentCategories.create).toHaveBeenCalledWith('w-1', 'Ciasta')
    expect(toastTitles()).toContain('Dodano kategorię „Ciasta”.')
  })

  it('moves a category with the keyboard buttons and saves the order', async () => {
    fakeApi.contentCategories.reorder.mockResolvedValue(undefined)
    const wrapper = await mountCategories()

    await wrapper.find('button[aria-label="Przesuń kategorię Desery w górę"]').trigger('click')
    await settle()

    expect(fakeApi.contentCategories.reorder).toHaveBeenCalledWith('w-1', ['c-2', 'c-1'])
    expect(
      wrapper.find('button[aria-label="Przesuń kategorię Zupy w górę"]').attributes('disabled'),
    ).toBeUndefined()
  })

  it('reorders by drag and drop on the grip', async () => {
    fakeApi.contentCategories.reorder.mockResolvedValue(undefined)
    const wrapper = await mountCategories()
    const rows = wrapper.findAll('li')

    await rows[1]!.find('[draggable="true"]').trigger('dragstart')
    await rows[0]!.trigger('dragover')
    await rows[0]!.trigger('drop')
    await settle()

    expect(fakeApi.contentCategories.reorder).toHaveBeenCalledWith('w-1', ['c-2', 'c-1'])
  })

  it('explains that a category with recipes cannot be removed', async () => {
    fakeApi.contentCategories.remove.mockRejectedValue(apiError(409, 'content.category_in_use'))
    const wrapper = await mountCategories()

    await wrapper.find('button[aria-label="Usuń kategorię Zupy"]').trigger('click')
    await settle()
    const confirm = [...document.body.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === 'Usuń kategorię',
    )
    confirm!.click()
    await settle()

    expect(fakeApi.contentCategories.remove).toHaveBeenCalledWith('w-1', 'c-1')
    expect(toastTitles()).toContain('reason of content.category_in_use')
  })
})

describe('new recipe', () => {
  beforeEach(() => openWorkspace())

  it('creates a draft and opens its editing', async () => {
    fakeApi.recipes.create.mockResolvedValue('r-new')
    fakeApi.recipes.get.mockResolvedValue(recipe({ id: 'r-new', slug: 'zurek' }))
    const wrapper = await mountPage(NewRecipePage, '/moja-kuchnia/przepisy/nowy')

    await wrapper.find('input').setValue('Żurek')
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(fakeApi.recipes.create).toHaveBeenCalledWith('w-1', 'Żurek')
    // The address is the slug the API made from the title.
    expect(fakeApi.recipes.get).toHaveBeenCalledWith('w-1', 'r-new')
    expect(navigate).toHaveBeenCalledWith('/moja-kuchnia/przepisy/zurek', { replace: true })
  })

  it('does not send a title that is too short', async () => {
    const wrapper = await mountPage(NewRecipePage, '/moja-kuchnia/przepisy/nowy')

    await wrapper.find('input').setValue('Ab')
    await wrapper.find('form').trigger('submit')
    await settle()

    expect(fakeApi.recipes.create).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Tytuł musi mieć od 3 do 120 znaków.')
  })
})

describe('recipe editing', () => {
  const mountEdit = async () => {
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()
    return wrapper
  }

  beforeEach(async () => {
    await openWorkspace()
    fakeApi.recipes.get.mockResolvedValue(recipe())
    fakeApi.recipes.update.mockResolvedValue(undefined)
  })

  it('shows the recipe as in the mock-up', async () => {
    const wrapper = await mountEdit()

    expect(fakeApi.recipes.getBySlug).toHaveBeenCalledWith('w-1', 'zurek-na-domowym-zakwasie')
    expect(wrapper.find('h1').text()).toBe('Żurek na domowym zakwasie')
    expect(wrapper.text()).toContain('Podstawowe informacje')
    expect(wrapper.text()).toContain('Ilość jako liczba: przeliczanie porcji działa automatycznie')
    expect((byLabel('Nazwa składnika 2') as HTMLInputElement).value).toBe('biała kiełbasa')
    expect((byLabel('Minutnik kroku 1') as HTMLInputElement).value).toBe('20:00')
    expect(wrapper.text()).toContain('Potrzebne w tym kroku')
    expect(wrapper.text()).toContain('400 g biała kiełbasa')
    expect(wrapper.text()).toContain('wielkanoc')
    expect(wrapper.text()).toContain('Dane strukturalne Recipe są kompletne')
    expect(wrapper.text()).toContain(
      'rondelek.goodpages.eu › przepisy › zurek-na-domowym-zakwasie'.replace(
        'rondelek',
        'moja-kuchnia',
      ),
    )
    expect(wrapper.find('[data-testid="save-state"]').text()).toContain('Zapisano')
    expect(buttonByText(wrapper, 'Opublikuj')).toBeDefined()
    expect(buttonByText(wrapper, 'Podgląd')?.attributes('disabled')).toBeDefined()
    expect(wrapper.text()).not.toContain('Współpraca')
  })

  it('pins a new ingredient to a step before the first save and keeps the keys', async () => {
    const wrapper = await mountEdit()

    await buttonByText(wrapper, 'Dodaj składnik')!.trigger('click')
    const name = byLabel('Nazwa składnika 3') as HTMLInputElement
    name.value = 'jajka'
    name.dispatchEvent(new Event('input'))
    await settle()
    expect(wrapper.find('[data-testid="save-state"]').text()).toBe('Niezapisane zmiany')

    byLabel('Wybierz składniki potrzebne w kroku 1')!.click()
    await settle()
    const eggs = [...document.body.querySelectorAll('label')].find(
      (l) => l.textContent?.trim() === 'jajka',
    )
    // Every box has its own id: inside a form field they would all share the field's id,
    // and clicking any label would tick the first ingredient.
    const ids = [...document.body.querySelectorAll('[role="checkbox"]')].map((c) => c.id)
    expect(new Set(ids).size).toBe(ids.length)
    eggs!.click()
    await settle()
    expect(wrapper.text()).toContain('jajka')

    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    const [, , body] = fakeApi.recipes.update.mock.calls[0]!
    const added = body.recipe.ingredients[2]
    expect(body.version).toBe(752)
    expect(body.recipe.ingredients.slice(0, 2).map((i: { key: string }) => i.key)).toEqual([
      SOUR,
      SAUSAGE,
    ])
    expect(added).toMatchObject({ name: 'jajka', quantity: null })
    expect(added.key).toMatch(/^[0-9a-f-]{36}$/)
    expect(body.recipe.steps[0].ingredientKeys).toEqual([SAUSAGE, added.key])
    expect(body.recipe.steps[0].timerSeconds).toBe(1200)
    expect(body.coverImageId).toBe('img-1')
    expect(fakeApi.recipes.get).toHaveBeenCalledTimes(2)
  })

  it('removes a removed ingredient from the steps at once', async () => {
    const wrapper = await mountEdit()

    byLabel('Usuń składnik biała kiełbasa')!.click()
    await settle()
    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    const [, , body] = fakeApi.recipes.update.mock.calls[0]!
    expect(body.recipe.ingredients.map((i: { key: string }) => i.key)).toEqual([SOUR])
    expect(body.recipe.steps[0].ingredientKeys).toEqual([])
  })

  it('offers to reload when someone else saved the recipe (409)', async () => {
    fakeApi.recipes.update.mockRejectedValue(apiError(409, 'content.concurrency_conflict'))
    const wrapper = await mountEdit()

    const title = byLabel('Minutnik kroku 1') as HTMLInputElement
    title.value = '25:00'
    title.dispatchEvent(new Event('input'))
    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    expect(document.body.textContent).toContain('Ktoś zmienił ten przepis')
    expect(document.body.textContent).toContain('Kopiuj moje zmiany')
    // What was typed is kept until the user reloads.
    expect((byLabel('Minutnik kroku 1') as HTMLInputElement).value).toBe('25:00')

    fakeApi.recipes.get.mockResolvedValue(recipe({ version: 800, title: 'Żurek mamy' }))
    const reload = [...document.body.querySelectorAll('button')].find(
      (b) => b.textContent?.trim() === 'Przeładuj przepis',
    )
    reload!.click()
    await settle()

    expect(wrapper.find('h1').text()).toBe('Żurek mamy')
    expect((byLabel('Minutnik kroku 1') as HTMLInputElement).value).toBe('20:00')
  })

  it('shows what is missing for publication at the fields', async () => {
    fakeApi.recipes.publish.mockRejectedValue(
      apiError(400, 'content.recipe_incomplete', {
        summary: ['Podaj krótki opis.'],
        'recipe.servings': ['Podaj liczbę porcji.'],
        'recipe.coverImage': ['Dodaj zdjęcie główne.'],
      }),
    )
    const wrapper = await mountEdit()

    await buttonByText(wrapper, 'Opublikuj')!.trigger('click')
    await settle()

    expect(fakeApi.recipes.publish).toHaveBeenCalledWith('w-1', 'r-1', null)
    expect(fieldText(wrapper.element, 'summary')).toContain('Podaj krótki opis.')
    expect(wrapper.text()).toContain('Podaj liczbę porcji.')
    expect(wrapper.text()).toContain('Dodaj zdjęcie główne.')
    expect(
      toastTitles().some((title) => title.startsWith('reason of content.recipe_incomplete')),
    ).toBe(true)
  })

  it('schedules with the local date sent in UTC', async () => {
    fakeApi.recipes.publish.mockResolvedValue(undefined)
    const wrapper = await mountEdit()
    const local = `${new Date().getFullYear() + 1}-11-28T08:00`

    await wrapper.find('input[type="datetime-local"]').setValue(local)
    await settle()
    await buttonByText(wrapper, 'Zaplanuj')!.trigger('click')
    await settle()

    const [year, month, day] = local.slice(0, 10).split('-').map(Number) as [number, number, number]
    expect(fakeApi.recipes.publish).toHaveBeenCalledWith(
      'w-1',
      'r-1',
      new Date(year, month - 1, day, 8, 0).toISOString(),
    )
    expect(toastTitles()).toContain('Publikacja przepisu została zaplanowana.')
  })

  it('lets an editor only read a published recipe', async () => {
    await openWorkspace(EDITOR, 'Editor')
    fakeApi.recipes.get.mockResolvedValue(
      recipe({ status: 'Published', publishedAt: '2026-12-01T08:00:00Z' }),
    )
    const wrapper = await mountEdit()

    expect(wrapper.text()).toContain('Ten przepis jest opublikowany.')
    expect(buttonByText(wrapper, 'Zapisz')).toBeUndefined()
    expect(buttonByText(wrapper, 'Wycofaj')).toBeUndefined()
    expect(buttonByText(wrapper, 'Dodaj składnik')).toBeUndefined()
    expect((byLabel('Nazwa składnika 1') as HTMLInputElement).disabled).toBe(true)
  })

  it('lets an editor change a draft but not publish it', async () => {
    await openWorkspace(EDITOR, 'Editor')
    fakeApi.recipes.get.mockResolvedValue(recipe())
    const wrapper = await mountEdit()

    expect(buttonByText(wrapper, 'Zapisz')).toBeDefined()
    expect(buttonByText(wrapper, 'Opublikuj')).toBeUndefined()
    expect(wrapper.text()).toContain('Publikuje osoba z uprawnieniem do publikacji.')
  })

  it('links to the recipe on the blog only while readers can see it', async () => {
    await openWorkspace([...OWNER, 'Site.View'])
    fakeApi.site.get.mockResolvedValue({ domain: 'rondelek.goodpages.eu' })
    fakeApi.recipes.get.mockResolvedValue(
      recipe({ status: 'Published', publishedAt: '2026-12-01T08:00:00Z' }),
    )
    const published = await mountEdit()

    expect(published.find('[data-testid="view-on-blog"]').attributes('href')).toBe(
      'https://rondelek.goodpages.eu/przepisy/zurek-na-domowym-zakwasie',
    )

    clearNuxtData()
    fakeApi.recipes.get.mockResolvedValue(
      recipe({ status: 'Scheduled', publishedAt: '2099-12-01T08:00:00Z' }),
    )
    const scheduled = await mountEdit()
    expect(scheduled.find('[data-testid="view-on-blog"]').exists()).toBe(false)
  })

  it('shows no blog link without a domain or without access to the blog settings', async () => {
    fakeApi.recipes.get.mockResolvedValue(
      recipe({ status: 'Published', publishedAt: '2026-12-01T08:00:00Z' }),
    )
    fakeApi.site.get.mockResolvedValue({ domain: 'rondelek.goodpages.eu' })
    const wrapper = await mountEdit()

    // OWNER here has no Site.View: the settings are not even read.
    expect(fakeApi.site.get).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="view-on-blog"]').exists()).toBe(false)
  })

  it('does not save a form with mistakes', async () => {
    const wrapper = await mountEdit()

    const timer = byLabel('Minutnik kroku 1') as HTMLInputElement
    timer.value = '5:75'
    timer.dispatchEvent(new Event('input'))
    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    expect(fakeApi.recipes.update).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Wpisz minuty (20), mm:ss albo gg:mm:ss')
  })
})

describe('recipe address', () => {
  beforeEach(async () => {
    await openWorkspace()
    fakeApi.recipes.get.mockResolvedValue(recipe())
    fakeApi.recipes.update.mockResolvedValue(undefined)
  })

  const currentPath = () => useRouter().currentRoute.value.path

  it('replaces an old slug in the address with the current one', async () => {
    await mountPage(EditInApp, '/moja-kuchnia/przepisy/stary-zurek')
    await settle()

    expect(fakeApi.recipes.getBySlug).toHaveBeenCalledWith('w-1', 'stary-zurek')
    await vi.waitFor(() =>
      expect(currentPath()).toBe('/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie'),
    )
  })

  it('follows a slug changed by saving, without reloading the form', async () => {
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()
    const confirm = vi.fn(() => false)
    window.confirm = confirm
    const title = wrapper.find('input[name="title"]').element as HTMLInputElement
    title.value = 'Żurek mamy'
    title.dispatchEvent(new Event('input'))
    await settle()
    fakeApi.recipes.get.mockResolvedValue(recipe({ title: 'Żurek mamy', slug: 'zurek-mamy' }))

    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    await vi.waitFor(() => expect(currentPath()).toBe('/moja-kuchnia/przepisy/zurek-mamy'))
    expect(fakeApi.recipes.getBySlug).toHaveBeenCalledTimes(1)
    expect(wrapper.find('[data-testid="save-state"]').text()).toContain('Zapisano')
    // Replacing the address after a save is not leaving the page.
    expect(confirm).not.toHaveBeenCalled()
  })

  it('shows the reserved slug error at the slug field', async () => {
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()
    const title = wrapper.find('input[name="title"]').element as HTMLInputElement
    title.value = 'Nowy'
    title.dispatchEvent(new Event('input'))
    await settle()
    fakeApi.recipes.update.mockRejectedValue(apiError(400, 'content.slug_reserved'))

    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    expect(fieldText(document.body, 'slug')).toContain('reason of content.slug_reserved')
  })
})

describe('cover photo', () => {
  const pick = async (wrapper: Awaited<ReturnType<typeof mountSuspended>>, file: File) => {
    const input = wrapper.find('input[type="file"]')
    Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
    await input.trigger('change')
    await settle()
  }

  beforeEach(async () => {
    await openWorkspace()
    fakeApi.recipes.get.mockResolvedValue(recipe({ coverImage: null }))
    fakeApi.recipes.update.mockResolvedValue(undefined)
  })

  it('uploads a photo, shows it and saves it as the cover', async () => {
    const uploaded: MediaAsset = { ...cover, id: 'img-2', altText: null }
    fakeApi.media.upload.mockResolvedValue(uploaded)
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()
    const file = new File(['jpeg'], 'zurek.jpg', { type: 'image/jpeg' })

    await pick(wrapper, file)

    expect(fakeApi.media.upload).toHaveBeenCalledWith('w-1', file, '')
    expect(wrapper.find('img[src="https://media.example/w-1/img-1/800.webp"]').exists()).toBe(true)
    expect(wrapper.text()).toContain('tekstu alternatywnego zdjęcia')

    await wrapper.find('input[name="coverAltText"]').setValue('Żurek w misce')
    fakeApi.media.updateAltText.mockResolvedValue({ ...uploaded, altText: 'Żurek w misce' })
    await buttonByText(wrapper, 'Zapisz')!.trigger('click')
    await settle()

    expect(fakeApi.media.updateAltText).toHaveBeenCalledWith('w-1', 'img-2', 'Żurek w misce')
    expect(fakeApi.recipes.update.mock.calls[0]![2].coverImageId).toBe('img-2')
  })

  it('rejects a file that is not a photo before sending it', async () => {
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()

    await pick(wrapper, new File(['gif'], 'a.gif', { type: 'image/gif' }))

    expect(fakeApi.media.upload).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Wybierz zdjęcie JPEG, PNG albo WebP.')
  })

  it('shows the reason when the API refuses the photo', async () => {
    fakeApi.media.upload.mockRejectedValue(apiError(400, 'content.media_type_unsupported'))
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()

    await pick(wrapper, new File(['x'], 'fake.jpg', { type: 'image/jpeg' }))

    expect(wrapper.text()).toContain('reason of content.media_type_unsupported')
    expect(wrapper.find('img[src*="800.webp"]').exists()).toBe(false)
  })
})

/*
 * Responsive layout (004c). happy-dom does not evaluate media or container queries, so these tests check the
 * structure and the breakpoint classes that switch it; the screenshots in docs/screenshots/004c show the result.
 */
describe('recipes on a phone', () => {
  beforeEach(() => openWorkspace())

  it('renders the list as cards below md and as a table from md', async () => {
    fakeApi.recipes.list.mockResolvedValue(
      paged([
        listItem(),
        listItem({ id: 'r-2', slug: 'sernik', title: 'Sernik', thumbnail: null }),
      ]),
    )
    const wrapper = await mountPage(RecipesPage, '/moja-kuchnia/przepisy')
    await settle()

    const table = wrapper.find('[data-testid="recipe-table"]')
    const cards = wrapper.find('[data-testid="recipe-cards"]')
    expect(table.classes()).toEqual(expect.arrayContaining(['hidden', 'md:block']))
    expect(cards.classes()).toContain('md:hidden')
    const items = cards.findAll('[data-testid="recipe-card"]')
    expect(items).toHaveLength(2)
    expect(items[1]!.find('a').attributes('href')).toBe('/moja-kuchnia/przepisy/sernik')
    expect(items[1]!.text()).toContain('Sernik')
    expect(items[1]!.text()).toContain('Zmieniono')
  })

  it('edits ingredients as cards with 44 px arrows and keeps Save and Publish at the bottom', async () => {
    fakeApi.recipes.get.mockResolvedValue(recipe())
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()

    // One card per ingredient (rows only in a container at least @2xl wide), arrows of 44 × 44 px on phones.
    const rows = wrapper.findAll('[data-testid="ingredient-row"]')
    expect(rows).toHaveLength(2)
    expect(rows[0]!.classes()).toEqual(expect.arrayContaining(['grid-cols-2', '@2xl:p-0']))
    expect(rows[0]!.text()).toContain('Składnik 1')
    expect(byLabel('Przesuń składnik biała kiełbasa w górę')!.className).toContain('max-md:size-11')

    // The bar at the bottom: sticky, only below md, above the iPhone home indicator.
    const bar = wrapper.find('[data-testid="mobile-actions"]')
    expect(bar.classes()).toEqual(
      expect.arrayContaining([
        'sticky',
        '-bottom-5',
        'md:hidden',
        'pb-[calc(0.75rem+env(safe-area-inset-bottom))]',
      ]),
    )
    expect(bar.findAll('button').map((b) => b.text())).toEqual(['Zapisz', 'Opublikuj'])

    await wrapper.find('input[aria-label="Nazwa składnika 2"]').setValue('kiełbasa')
    await bar.findAll('button')[0]!.trigger('click')
    await settle()
    expect(fakeApi.recipes.update).toHaveBeenCalledOnce()
  })

  it('has no bottom bar for a viewer', async () => {
    await openWorkspace(['Content.View'], 'Viewer')
    fakeApi.recipes.get.mockResolvedValue(recipe())
    const wrapper = await mountPage(EditInApp, '/moja-kuchnia/przepisy/zurek-na-domowym-zakwasie')
    await settle()

    expect(wrapper.find('[data-testid="mobile-actions"]').exists()).toBe(false)
  })
})
