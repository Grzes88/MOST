// most/no-route-strings: panel addresses come only from the route map (useMostLink('content.recipe', { … }),
// web/shared/routes/map.ts), never from strings such as '/w/' + id or `/${slug}/przepisy`.
// Reports string and template literals that start like a path, in scripts and in Vue templates (expressions and
// static to/href attributes). Allowed: '/' alone, API paths ('/api…'), built assets ('/_nuxt…') and files from
// public/ (a last segment with an extension, e.g. '/favicon.svg'). docs/frontend.md, "Strony i routing".

const ROUTE_LIKE = /^\/[\p{L}\d:[$_-]/u
const PUBLIC_FILE = /^\/[\w./-]*\.[a-z\d]+$/i

/** True for a string that would be a hand-made panel address. */
export function isRouteString(value) {
  if (typeof value !== 'string' || value === '/' || !ROUTE_LIKE.test(value)) return false
  if (/^\/(api|_nuxt)(\/|$|\?)/.test(value)) return false
  return !PUBLIC_FILE.test(value)
}

const MESSAGE =
  'Build panel addresses with useMostLink(<route name>, params) from the route map (web/shared/routes/map.ts), not from strings.'

/** @type {import('eslint').Rule.RuleModule} */
export const noRouteStrings = {
  meta: {
    type: 'problem',
    docs: { description: 'Disallow panel paths written as strings; use the route map.' },
    schema: [],
    messages: { routeString: MESSAGE },
  },
  create(context) {
    const report = (node) => context.report({ node, messageId: 'routeString' })
    const script = {
      Literal(node) {
        if (isRouteString(node.value)) report(node)
      },
      TemplateLiteral(node) {
        if (isRouteString(node.quasis[0]?.value.cooked ?? '')) report(node)
      },
    }

    const services = context.sourceCode.parserServices
    if (services?.defineTemplateBodyVisitor) {
      return services.defineTemplateBodyVisitor(
        {
          ...script,
          'VAttribute[directive=false]'(node) {
            const name = node.key.name
            if ((name === 'to' || name === 'href') && isRouteString(node.value?.value)) report(node)
          },
        },
        script,
      )
    }
    return script
  },
}

export default {
  meta: { name: 'most' },
  rules: { 'no-route-strings': noRouteStrings },
}
