import type { PanelRouteName } from '../../shared/routes/map'
import type { Area, PermissionAction } from '~/utils/api/types'

/** A menu entry added by a layer (layers/<module>/app/app.config.ts). */
export interface MostNavigationItem {
  /** i18n key of the label (in the layer's locale files). */
  label: string
  /** Icon name, e.g. i-lucide-users (bundled from @iconify-json/lucide). */
  icon: string
  /** i18n key of a one-line description (shortcut cards on the workspace overview). */
  description?: string
  /** Route name from the route map (web/shared/routes/map.ts); :workspace is the workspace from the route. */
  route: PanelRouteName
  /** Workspace panel sidebar or Operator Center sidebar. */
  menu: 'workspace' | 'operator'
  /** Operator Center: i18n key of the section heading; no section = the top group. */
  section?: string
  /** Position within the menu (ascending). */
  order: number
  /** Shown only when the API grants this permission in the current workspace. */
  permission?: { area: Area; action: PermissionAction }
  /** Active only on the exact path (overview pages). */
  exact?: boolean
}

/**
 * A card a layer adds to the workspace overview (layers/<module>/app/app.config.ts). The component lives in the
 * layer's components/global/, so the overview can render it by name without importing another layer.
 */
export interface MostOverviewWidget {
  /** Name of a global component (components/global/<Name>.vue in the layer). */
  component: string
  /** Position on the overview (ascending). */
  order: number
  /** Shown only when the API grants this permission in the current workspace. */
  permission?: { area: Area; action: PermissionAction }
}

declare module 'nuxt/schema' {
  interface AppConfigInput {
    most?: {
      /** Keyed by id, so the configs of all layers merge into one menu. */
      navigation?: Record<string, MostNavigationItem>
      /** Overview cards, keyed by id (`<module>.<card>`) like the menu. */
      overview?: Record<string, MostOverviewWidget>
    }
  }
}

export default defineAppConfig({
  ui: {
    colors: {
      primary: 'most',
      secondary: 'most',
      success: 'ok',
      info: 'most',
      warning: 'caution',
      error: 'danger',
      neutral: 'warm',
    },
    // Controls 44 px high (mock-ups); the larger size is the default everywhere.
    button: {
      variants: { size: { lg: { base: 'min-h-11 px-4 text-[15px] font-semibold' } } },
      // Mock-up: the primary button darkens on hover (#14402E), instead of Nuxt UI's lighter primary/75.
      compoundVariants: [
        {
          color: 'primary',
          variant: 'solid',
          class:
            'hover:bg-(--ui-color-primary-600) active:bg-(--ui-color-primary-600) disabled:bg-primary aria-disabled:bg-primary',
        },
      ],
      defaultVariants: { size: 'lg' },
    },
    // Phone: fields at 16 px, so iOS does not zoom the page in on focus (the page stays zoomable).
    input: {
      slots: { base: 'max-sm:text-base' },
      variants: { size: { lg: { base: 'min-h-11 text-[15px]' } } },
      defaultVariants: { size: 'lg' },
    },
    select: {
      slots: { base: 'max-sm:text-base' },
      variants: { size: { lg: { base: 'min-h-11 text-[15px]' } } },
      defaultVariants: { size: 'lg' },
    },
    selectMenu: {
      slots: { base: 'max-sm:text-base' },
      variants: { size: { lg: { base: 'min-h-11 text-[15px]' } } },
      defaultVariants: { size: 'lg' },
    },
    inputNumber: {
      slots: { base: 'max-sm:text-base' },
    },
    textarea: {
      slots: { base: 'max-sm:text-base' },
    },
    // Below sm a dialog is a sheet from the bottom edge (full width, above the iPhone home indicator).
    modal: {
      compoundVariants: [
        {
          scrollable: false,
          fullscreen: false,
          class: {
            content:
              'max-sm:inset-x-0 max-sm:top-auto max-sm:bottom-0 max-sm:w-full max-sm:max-w-none max-sm:translate-none max-sm:rounded-b-none max-sm:max-h-[90dvh] max-sm:pb-[env(safe-area-inset-bottom)]',
          },
        },
      ],
    },
    formField: {
      slots: { label: 'text-sm font-medium text-highlighted' },
    },
    card: {
      slots: { root: 'rounded-lg bg-default ring-default', header: 'font-semibold' },
    },
  },
  most: {
    navigation: {},
    overview: {},
  },
})
