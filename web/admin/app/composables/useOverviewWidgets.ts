import type { MostOverviewWidget } from '~/app.config'

/** Overview cards of all layers (most.overview), filtered by permission and sorted. */
export function useOverviewWidgets() {
  const appConfig = useAppConfig()
  const workspace = useWorkspaceStore()

  return computed(() =>
    Object.entries((appConfig.most?.overview ?? {}) as Record<string, MostOverviewWidget>)
      .filter(
        ([, widget]) =>
          !widget.permission || workspace.can(widget.permission.area, widget.permission.action),
      )
      .sort(([, a], [, b]) => a.order - b.order)
      .map(([id, widget]) => ({ id, component: widget.component })),
  )
}
