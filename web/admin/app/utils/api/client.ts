import type { PagedResult } from './paging'
import type { AccessTokenResponse, SessionManager } from './session'
import type {
  HealthDto,
  Me,
  Member,
  MyWorkspacePermissions,
  NewUser,
  NewWorkspace,
  OperatorUser,
  OperatorWorkspace,
  PasswordChange,
  WorkspaceRole,
} from './types'

function withBody(method: string, body: unknown): RequestInit {
  return body === undefined ? { method } : { method, body: JSON.stringify(body) }
}

function query(search: string, page: number, pageSize: number): string {
  const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
  if (search.trim()) {
    params.set('search', search.trim())
  }
  return params.toString()
}

/** Every API call of the panel, on top of one session (access token, refresh, sign-out in all tabs). */
export function createApiClient(session: SessionManager) {
  const get = <T>(path: string) => session.request<T>(path)
  const post = <T>(path: string, body?: unknown) => session.request<T>(path, withBody('POST', body))
  const put = <T>(path: string, body?: unknown) => session.request<T>(path, withBody('PUT', body))
  const del = <T>(path: string) => session.request<T>(path, { method: 'DELETE' })

  const members = (workspaceId: string) => `/api/workspaces/${workspaceId}/members`

  return {
    session,

    health: {
      get: () => get<HealthDto>('/api/health'),
    },

    account: {
      me: () => get<Me>('/api/account/me'),
      permissions: (workspaceId: string) =>
        get<MyWorkspacePermissions>(`/api/account/workspaces/${workspaceId}/permissions`),
      savePreferredLanguage: (preferredLanguage: string) =>
        put<undefined>('/api/account/preferences', { preferredLanguage }),
      /** Ends the other sessions; this one continues with the returned token and a rotated cookie. */
      async changePassword(change: PasswordChange): Promise<void> {
        const token = await post<AccessTokenResponse>('/api/account/password', change)
        session.adopt(token)
      },
    },

    members: {
      list: (workspaceId: string, page = 1, pageSize = 50) =>
        get<PagedResult<Member>>(`${members(workspaceId)}?page=${page}&pageSize=${pageSize}`),
      add: (workspaceId: string, email: string, role: WorkspaceRole) =>
        post<string>(members(workspaceId), { email, role }),
      change: (
        workspaceId: string,
        membershipId: string,
        role: WorkspaceRole,
        requiresPublishApproval: boolean,
      ) =>
        put<undefined>(`${members(workspaceId)}/${membershipId}`, {
          role,
          requiresPublishApproval,
        }),
      remove: (workspaceId: string, membershipId: string) =>
        del<undefined>(`${members(workspaceId)}/${membershipId}`),
    },

    operator: {
      workspaces: (search: string, page: number, pageSize = 20) =>
        get<PagedResult<OperatorWorkspace>>(
          `/api/operator/workspaces?${query(search, page, pageSize)}`,
        ),
      createWorkspace: (workspace: NewWorkspace) =>
        post<string>('/api/operator/workspaces', workspace),
      suspendWorkspace: (id: string) => post<undefined>(`/api/operator/workspaces/${id}/suspend`),
      resumeWorkspace: (id: string) => post<undefined>(`/api/operator/workspaces/${id}/resume`),
      searchUsers: (search: string, pageSize = 10) =>
        get<PagedResult<OperatorUser>>(`/api/operator/users?${query(search, 1, pageSize)}`),
      createUser: (user: NewUser) => post<string>('/api/operator/users', user),
    },
  }
}

export type ApiClient = ReturnType<typeof createApiClient>
