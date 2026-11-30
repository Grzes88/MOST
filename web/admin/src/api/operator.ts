import { api } from './http'
import type { PagedResult } from './paging'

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

function query(search: string, page: number, pageSize: number): string {
  const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
  if (search.trim()) {
    params.set('search', search.trim())
  }
  return params.toString()
}

export const getWorkspaces = (search: string, page: number, pageSize = 20) =>
  api.get<PagedResult<OperatorWorkspace>>(
    `/api/operator/workspaces?${query(search, page, pageSize)}`,
  )

export const createWorkspace = (workspace: NewWorkspace) =>
  api.post<string>('/api/operator/workspaces', workspace)

export const suspendWorkspace = (id: string) =>
  api.post<void>(`/api/operator/workspaces/${id}/suspend`)

export const resumeWorkspace = (id: string) =>
  api.post<void>(`/api/operator/workspaces/${id}/resume`)

export const searchUsers = (search: string, pageSize = 10) =>
  api.get<PagedResult<OperatorUser>>(`/api/operator/users?${query(search, 1, pageSize)}`)

export const createUser = (user: NewUser) => api.post<string>('/api/operator/users', user)
