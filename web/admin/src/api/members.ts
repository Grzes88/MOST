import type { WorkspaceRole } from './account'
import { api } from './http'
import type { PagedResult } from './paging'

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

const base = (workspaceId: string) => `/api/workspaces/${workspaceId}/members`

export const getMembers = (workspaceId: string, page = 1, pageSize = 50) =>
  api.get<PagedResult<Member>>(`${base(workspaceId)}?page=${page}&pageSize=${pageSize}`)

export const addMember = (workspaceId: string, email: string, role: WorkspaceRole) =>
  api.post<string>(base(workspaceId), { email, role })

export const changeMember = (
  workspaceId: string,
  membershipId: string,
  role: WorkspaceRole,
  requiresPublishApproval: boolean,
) => api.put<void>(`${base(workspaceId)}/${membershipId}`, { role, requiresPublishApproval })

export const removeMember = (workspaceId: string, membershipId: string) =>
  api.delete<void>(`${base(workspaceId)}/${membershipId}`)
