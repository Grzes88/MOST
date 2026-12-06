/** Shapes of the MOST API used by the panel (see the controllers in src/Most.Api/Controllers). */

export type WorkspaceRole = 'Owner' | 'Editor' | 'Viewer'

export const workspaceRoles: readonly WorkspaceRole[] = ['Owner', 'Editor', 'Viewer']

export type Area =
  | 'Content'
  | 'Publications'
  | 'Channels'
  | 'Videos'
  | 'Analytics'
  | 'Reports'
  | 'Partners'
  | 'Members'
  | 'Settings'
  | 'Site'

export type PermissionAction = 'View' | 'Create' | 'Edit' | 'Publish' | 'Delete'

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

export interface HealthDto {
  name: string
  version: string
  database: string
}

export interface Member {
  /** The membership id, used in member routes. */
  id: string
  userId: string
  email: string
  displayName: string
  role: WorkspaceRole
  requiresPublishApproval: boolean
  createdAt: string
}

export interface OperatorWorkspace {
  id: string
  name: string
  slug: string
  industry: string | null
  defaultLanguage: string
  isDemo: boolean
  isSuspended: boolean
  createdAt: string
}

export interface OperatorUser {
  id: string
  email: string
  displayName: string
  isOperator: boolean
  createdAt: string
}

export interface NewWorkspace {
  name: string
  slug: string
  industry: string | null
  defaultLanguage: string
  isDemo: boolean
  ownerUserId: string
}

export interface NewUser {
  email: string
  displayName: string
  password: string
}

export interface PasswordChange {
  currentPassword: string
  newPassword: string
}
