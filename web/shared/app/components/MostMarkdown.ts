import { computed, defineComponent, h } from '#imports'
import { parseMarkdown } from '../../markdown/markdown'
import { renderMarkdown, type Hyperscript } from '../../markdown/render'

/**
 * Markdown of MOST (web/shared/markdown) as elements, without v-html: `<MostMarkdown :source="about" />`.
 * Styling is the app's: the root is a <div> with the class the parent passes.
 */
export default defineComponent({
  name: 'MostMarkdown',
  props: {
    source: { type: String, default: '' },
  },
  setup(props: { source: string }) {
    const blocks = computed(() => parseMarkdown(props.source))
    return () => h('div', renderMarkdown(h as Hyperscript<ReturnType<typeof h>>, blocks.value))
  },
})
