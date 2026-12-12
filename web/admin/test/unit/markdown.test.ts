import { createSSRApp, h } from 'vue'
import { renderToString } from 'vue/server-renderer'
import { describe, expect, it } from 'vitest'
import {
  externalLinkRel,
  inlineText,
  parseInline,
  parseMarkdown,
  safeHref,
} from '../../../shared/markdown/markdown'
import { renderMarkdown } from '../../../shared/markdown/render'

/** The HTML that Vue renders from the tree (the same nodes as in the browser), without SSR comment markers. */
async function html(source: string): Promise<string> {
  const app = createSSRApp({ render: () => h('div', renderMarkdown(h, parseMarkdown(source))) })
  return (await renderToString(app)).replace(/<!--\[-->|<!--]-->/g, '')
}

describe('Markdown: supported syntax (the cheat sheet)', () => {
  it('headings, paragraphs and line breaks', async () => {
    expect(await html('# O mnie\n\nGotuję od lat.\nCodziennie.\n\n## Kuchnia\n### Zupy ###')).toBe(
      '<div><h2>O mnie</h2><p>Gotuję od lat.<br>Codziennie.</p><h2>Kuchnia</h2><h3>Zupy</h3></div>',
    )
  })

  it('bold and italic, also nested', async () => {
    expect(await html('**Żurek** to *zupa* i _tradycja_, **bardzo *dobra***')).toBe(
      '<div><p><strong>Żurek</strong> to <em>zupa</em> i <em>tradycja</em>, <strong>bardzo <em>dobra</em></strong></p></div>',
    )
  })

  it('https links get rel nofollow noopener noreferrer, mailto links none', async () => {
    expect(
      await html(
        '[Mój kanał](https://www.youtube.com/@rondelek) i [napisz](mailto:kontakt@rondelek.pl)',
      ),
    ).toBe(
      `<div><p><a href="https://www.youtube.com/@rondelek" rel="${externalLinkRel}">Mój kanał</a> i <a href="mailto:kontakt@rondelek.pl">napisz</a></p></div>`,
    )
  })

  it('bulleted and numbered lists, with continuation lines and a start number', async () => {
    expect(await html('- mąka\n* woda\n  ciepła\n\n3. wymieszaj\n4. upiecz')).toBe(
      '<div><ul><li>mąka</li><li>woda<br>ciepła</li></ul><ol start="3"><li>wymieszaj</li><li>upiecz</li></ol></div>',
    )
  })

  it('escapes and markers without a pair stay as typed', async () => {
    expect(await html('\\*nie kursywa\\* 2 * 3 = 6, snake_case_name, [bez adresu]')).toBe(
      '<div><p>*nie kursywa* 2 * 3 = 6, snake_case_name, [bez adresu]</p></div>',
    )
  })

  it('# without a space is text', async () => {
    expect(await html('#hashtag')).toBe('<div><p>#hashtag</p></div>')
  })
})

describe('Markdown: XSS (only text and the elements of the cheat sheet)', () => {
  it.each([
    ['javascript:alert(1)'],
    ['JAVASCRIPT:alert(1)'],
    ['JaVaScRiPt:alert(1)'],
    [' javascript:alert(1)'],
    ['vbscript:msgbox(1)'],
    ['data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg=='],
    ['&#106;avascript:alert(1)'],
    ['&#x6A;avascript:alert(1)'],
    ['java&#09;script:alert(1)'],
    ['http://example.com'],
    ['//evil.example.com'],
    ['/o-blogu'],
    ['example.com'],
    ['https:evil.example.com'],
    ['https://user:pass@evil.example.com'],
    ['mailto:'],
    ['file:///etc/passwd'],
  ])('a link to %s keeps only its text', async (target) => {
    const rendered = await html(`[kliknij](${target})`)

    expect(rendered).not.toContain('<a')
    expect(rendered).not.toContain('href')
    expect(rendered).toContain('kliknij')
  })

  it.each([
    '<script>alert(1)</script>',
    '<img src=x onerror=alert(1)>',
    '<a href="javascript:alert(1)">x</a>',
    '<svg onload=alert(1)>',
    '<iframe src="https://evil.example.com"></iframe>',
    '"><script>alert(1)</script>',
  ])('raw HTML %s is text', async (source) => {
    const rendered = await html(source)

    expect(rendered).not.toMatch(/<(script|img|svg|iframe)\b/i)
    expect(rendered).not.toMatch(/<a\b/)
    expect(rendered).toContain('&lt;')
  })

  it('HTML inside link text and inside emphasis is text too', async () => {
    const rendered = await html(
      '[<img src=x onerror=alert(1)>](https://example.com) **<script>x</script>**',
    )

    expect(rendered).not.toMatch(/<(script|img)\b/i)
    expect(rendered).toContain('&lt;img src=x onerror=alert(1)&gt;')
  })

  it('an address cannot break out of the href attribute', async () => {
    const rendered = await html('[x](https://example.com/"onmouseover="alert(1))')

    expect(rendered).not.toContain('onmouseover="')
  })

  it('safeHref normalizes allowed addresses and refuses the rest', () => {
    expect(safeHref('HTTPS://Example.com/a b')).toBeNull()
    expect(safeHref('HTTPS://Example.com/przepis')).toEqual({
      href: 'https://example.com/przepis',
      external: true,
    })
    expect(safeHref('MAILTO:kontakt@rondelek.pl')?.href).toBe('mailto:kontakt@rondelek.pl')
    expect(safeHref('mailto:nie-email')).toBeNull()
  })
})

describe('Markdown: any input', () => {
  it('long pathological input is parsed quickly', () => {
    const inputs = [
      '*'.repeat(40_000),
      '_a'.repeat(20_000),
      '[a]('.repeat(10_000),
      '# ' + '#'.repeat(39_000) + 'x',
      '**a *b _c'.repeat(4_000),
      '['.repeat(40_000),
    ]
    for (const input of inputs) {
      const started = performance.now()
      const blocks = parseMarkdown(input)
      expect(performance.now() - started).toBeLessThan(500)
      expect(blocks.length).toBeGreaterThan(0)
    }
  })

  it('deep nesting stops at a bounded depth', () => {
    const nested = '*_'.repeat(50) + 'x' + '_*'.repeat(50)

    expect(inlineText(parseInline(nested))).toContain('x')
  })

  it('empty input gives nothing', () => {
    expect(parseMarkdown('')).toEqual([])
    expect(parseMarkdown('\n\n  \n')).toEqual([])
  })
})
