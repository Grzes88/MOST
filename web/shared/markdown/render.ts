// Renders the Markdown tree (markdown.ts) with a hyperscript function — Vue's h() in the apps: text is always a
// text node, so nothing the author typed can become HTML. Only these elements are ever created: h2, h3, p, ul,
// ol, li, strong, em, br and a (with an address that passed safeHref). The caller passes h, so this file needs no
// Vue import (web/shared has no node_modules of its own).
import { externalLinkRel, type MarkdownBlock, type MarkdownInline } from './markdown'

/** The subset of Vue's h() used here. */
export type Hyperscript<Node> = (
  tag: string,
  props: Record<string, string | number> | null,
  children?: (Node | string)[],
) => Node

export function renderMarkdownInline<Node>(
  h: Hyperscript<Node>,
  nodes: MarkdownInline[],
): (Node | string)[] {
  return nodes.map((node) => {
    switch (node.type) {
      case 'text':
        return node.text
      case 'break':
        return h('br', null)
      case 'strong':
        return h('strong', null, renderMarkdownInline(h, node.children))
      case 'em':
        return h('em', null, renderMarkdownInline(h, node.children))
      case 'link':
        return h(
          'a',
          node.external ? { href: node.href, rel: externalLinkRel } : { href: node.href },
          renderMarkdownInline(h, node.children),
        )
    }
  })
}

export function renderMarkdown<Node>(h: Hyperscript<Node>, blocks: MarkdownBlock[]): Node[] {
  return blocks.map((block) => {
    switch (block.type) {
      case 'heading':
        return h(block.level === 2 ? 'h2' : 'h3', null, renderMarkdownInline(h, block.children))
      case 'paragraph':
        return h('p', null, renderMarkdownInline(h, block.children))
      case 'list':
        return h(
          block.ordered ? 'ol' : 'ul',
          block.ordered && block.start !== 1 ? { start: block.start } : null,
          block.items.map((item) => h('li', null, renderMarkdownInline(h, item))),
        )
    }
  })
}
