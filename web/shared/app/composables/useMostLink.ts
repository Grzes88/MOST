import { mostPath, type MostRouteArgs, type MostRouteName } from '../../routes/map'

/**
 * The address of a named route of the route map (web/shared/routes/map.ts), e.g.
 * `useMostLink('content.recipe', { workspace: 'rondelek', recipe: 'zurek' })` → `/rondelek/przepisy/zurek`.
 * Typed: a wrong name or a missing parameter is a TypeScript error. Never build a path from strings instead.
 * Pure (no Nuxt context), so it also works in middleware, stores and event handlers.
 */
export function useMostLink<Name extends MostRouteName>(
  name: Name,
  ...args: MostRouteArgs<Name>
): string {
  return mostPath(name, ...args)
}
