/** "You · Operator" for the operator, otherwise the role in the current workspace (null outside a workspace). */
export function useCurrentRole() {
  const { t } = useI18n()
  const roleLabel = useRoleLabel()
  const session = useSessionStore()
  const workspace = useWorkspaceStore()

  return computed(() => {
    if (session.isOperator) {
      return t('shell.operatorRole')
    }
    return workspace.current ? roleLabel(workspace.current.role) : null
  })
}
