import type { Area, PermissionAction } from '~/utils/api/types'

/** A menu entry added by a layer (layers/<module>/app/app.config.ts). */
export interface MostNavigationItem {
  /** i18n key of the label (in the layer's locale files). */
  label: string
  /** Icon name, e.g. i-lucide-users (bundled from @iconify-json/lucide). */
  icon: string
  /** i18n key of a one-line description (shortcut cards on the workspace overview). */
  description?: string
  /** Path; ":workspaceId" is replaced with the workspace from the route. */
  to: string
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

declare module 'nuxt/schema' {
  interface AppConfigInput {
    most?: {
      /** Keyed by id, so the configs of all layers merge into one menu. */
      navigation?: Record<string, MostNavigationItem>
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
    input: {
      variants: { size: { lg: { base: 'min-h-11 text-[15px]' } } },
      defaultVariants: { size: 'lg' },
    },
    select: {
      variants: { size: { lg: { base: 'min-h-11 text-[15px]' } } },
      defaultVariants: { size: 'lg' },
    },
    selectMenu: {
      variants: { size: { lg: { base: 'min-h-11 text-[15px]' } } },
      defaultVariants: { size: 'lg' },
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
  },
})
