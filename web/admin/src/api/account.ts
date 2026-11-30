import { api } from './http'

export type WorkspaceRole = 'Owner' | 'Editor' | 'Viewer'

export interface MeWorkspace {
  id: string
  name: string
  slug: string
  role: WorkspaceRole
  isSuspended: boolean
}

export interface Me {
  id: string
  email: string
  displayName: string
  isOperator: boolean
  preferredLanguage: string | null
  workspaces: MeWorkspace[]
}

export interface GrantedPermission {
  area: string
  action: string
}

export interface MyWorkspacePermissions {
  workspaceId: string
  workspaceName: string
  role: WorkspaceRole
  permissions: GrantedPermission[]
}

export const getMe = () => api.get<Me>('/api/account/me')

export const getMyPermissions = (workspaceId: string) =>
  api.get<MyWorkspacePermissions>(`/api/account/workspaces/${workspaceId}/permissions`)

export const savePreferredLanguage = (preferredLanguage: string) =>
  api.put<void>('/api/account/preferences', { preferredLanguage })
