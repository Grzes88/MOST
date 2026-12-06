import type { WorkspaceRole } from '~/utils/api/types'

/** Translated role names; explicit keys so the i18n lint can check them. */
export function useRoleLabel() {
  const { t } = useI18n()

  return (role: WorkspaceRole): string => {
    switch (role) {
      case 'Owner':
        return t('roles.owner')
      case 'Editor':
        return t('roles.editor')
      case 'Viewer':
        return t('roles.viewer')
    }
  }
}
