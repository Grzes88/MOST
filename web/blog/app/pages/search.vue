<script setup lang="ts">
// Search (mock-up 390 Szukaj): results while typing, ?q= in the address, from the index generated with the blog.
import type { SearchEntry } from '~~/lib/blog/view'

definePageMeta({ name: 'blog.search', layout: false })

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const layout = await useBlogPage('layout', (blog) => blog.layout())

// Empty in the generated page; the address's ?q= is read in the browser (no hydration mismatch).
const query = ref('')
const entries = ref<SearchEntry[] | null>(null)
const failed = ref(false)
const input = useTemplateRef('input')

const results = computed(() => (entries.value ? searchRecipes(entries.value, query.value) : []))
const trimmed = computed(() => query.value.trim())

onMounted(async () => {
  if (typeof route.query.q === 'string') query.value = route.query.q
  input.value?.focus()
  try {
    entries.value = await $fetch<SearchEntry[]>(SEARCH_INDEX_FILE)
  } catch {
    failed.value = true
  }
})

// force: the prerendered page starts from /szukaj, so the router may already hold ?q= while the address bar does not.
watch(query, (value) => {
  const q = value.trim()
  void router.replace({ query: q ? { q } : {}, force: true })
})

function back(): void {
  if (window.history.state?.back) router.back()
  else void navigateTo(useMostLink('blog.home'))
}

useBlogSeo({
  title: t('search.title'),
  description: null,
  path: useMostLink('blog.search'),
  noindex: true,
})
useHead({ titleTemplate: (title) => `${title} · ${layout.value.site.name}` })
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-3xl flex-col">
    <header class="flex items-center gap-2 border-b border-line px-2 py-2.5 sm:px-4">
      <button
        type="button"
        class="grid size-11 shrink-0 cursor-pointer place-items-center rounded-md hover:bg-soft"
        :aria-label="t('search.back')"
        @click="back"
      >
        <BlogIcon name="chevron-left" class="size-6" />
      </button>
      <form role="search" class="min-w-0 flex-1" @submit.prevent="input?.blur()">
        <label for="search-input" class="sr-only">{{ t('search.label') }}</label>
        <input
          id="search-input"
          ref="input"
          v-model="query"
          type="search"
          name="q"
          enterkeyhint="search"
          autocomplete="off"
          :placeholder="t('search.placeholder')"
          class="h-12 w-full rounded-lg border border-brand px-4 text-base outline-none focus-visible:ring-2 focus-visible:ring-brand/30"
        />
      </form>
    </header>

    <main id="tresc" class="flex flex-col gap-4 px-4 py-4">
      <h1 class="sr-only">{{ t('search.title') }}</h1>
      <p role="status" class="text-muted">
        <template v-if="failed">{{ t('search.failed') }}</template>
        <template v-else-if="!trimmed">{{ t('search.hint') }}</template>
        <template v-else-if="!entries">{{ t('search.loading') }}</template>
        <template v-else-if="results.length">
          {{ t('search.results', { count: results.length, query: trimmed }, results.length) }}
        </template>
        <template v-else>{{ t('search.none', { query: trimmed }) }}</template>
      </p>

      <ul v-if="results.length" class="flex flex-col gap-3">
        <li v-for="entry in results" :key="entry.slug" class="group relative flex gap-3">
          <div class="photo aspect-[4/3] w-24 shrink-0 rounded-lg">
            <img v-if="entry.image" :src="entry.image.src" :alt="entry.image.alt" loading="lazy" />
          </div>
          <div class="flex min-w-0 flex-col justify-center gap-0.5">
            <p v-if="entry.category" class="text-xs font-bold tracking-wide text-accent uppercase">
              {{ entry.category }}
            </p>
            <h2 class="leading-snug font-bold">
              <NuxtLink
                :to="useMostLink('blog.recipe', { slug: entry.slug })"
                class="after:absolute after:inset-0 group-hover:underline"
              >
                {{ entry.title }}
              </NuxtLink>
            </h2>
            <RecipeMeta :total-minutes="entry.totalMinutes" :servings="entry.servings" />
          </div>
        </li>
      </ul>

      <section
        v-if="layout.categories.length"
        class="mt-4 flex flex-col gap-2"
        aria-labelledby="browse-title"
      >
        <h2 id="browse-title" class="text-xs font-semibold tracking-wider text-muted uppercase">
          {{ t('search.browse') }}
        </h2>
        <ListCategoryPills
          :categories="layout.categories"
          :all="false"
          :label="t('search.browse')"
        />
      </section>
    </main>
  </div>
</template>
