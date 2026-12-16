import type { PagedResult } from './paging'
import type { AccessTokenResponse, SessionManager } from './session'
import type {
  ContentCategory,
  HealthDto,
  MediaAsset,
  Recipe,
  RecipeListItem,
  RecipeListQuery,
  RecipeUpdate,
  Me,
  Member,
  MyWorkspacePermissions,
  NewUser,
  NewWorkspace,
  OperatorUser,
  OperatorWorkspace,
  PasswordChange,
  WorkspaceRole,
  WorkspaceSite,
  WorkspaceSiteUpdate,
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

/** Query string of the recipe list: only the filters that are set. */
function recipeQuery(filter: RecipeListQuery): string {
  const params = new URLSearchParams()
  const search = filter.search?.trim()
  if (search) params.set('search', search)
  if (filter.status) params.set('status', filter.status)
  if (filter.categoryId) params.set('categoryId', filter.categoryId)
  if (filter.tag) params.set('tag', filter.tag)
  if (filter.sort) params.set('sort', filter.sort)
  params.set('page', String(filter.page ?? 1))
  params.set('pageSize', String(filter.pageSize ?? 20))
  return params.toString()
}

/** Every API call of the panel, on top of one session (access token, refresh, sign-out in all tabs). */
export function createApiClient(session: SessionManager) {
  const get = <T>(path: string) => session.request<T>(path)
  const post = <T>(path: string, body?: unknown) => session.request<T>(path, withBody('POST', body))
  const put = <T>(path: string, body?: unknown) => session.request<T>(path, withBody('PUT', body))
  const del = <T>(path: string) => session.request<T>(path, { method: 'DELETE' })

  const members = (workspaceId: string) => `/api/workspaces/${workspaceId}/members`
  const recipes = (workspaceId: string) => `/api/workspaces/${workspaceId}/recipes`
  const categories = (workspaceId: string) => `/api/workspaces/${workspaceId}/content-categories`
  const media = (workspaceId: string) => `/api/workspaces/${workspaceId}/media`
  const site = (workspaceId: string) => `/api/workspaces/${workspaceId}/site`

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

    recipes: {
      list: (workspaceId: string, filter: RecipeListQuery = {}) =>
        get<PagedResult<RecipeListItem>>(`${recipes(workspaceId)}?${recipeQuery(filter)}`),
      get: (workspaceId: string, id: string) => get<Recipe>(`${recipes(workspaceId)}/${id}`),
      /** By the slug in the panel address; an old slug of a published recipe returns it with the current slug. */
      getBySlug: (workspaceId: string, slug: string) =>
        get<Recipe>(`${recipes(workspaceId)}/by-slug/${encodeURIComponent(slug)}`),
      /** A new draft; returns its id. */
      create: (workspaceId: string, title: string) => post<string>(recipes(workspaceId), { title }),
      update: (workspaceId: string, id: string, recipe: RecipeUpdate) =>
        put<undefined>(`${recipes(workspaceId)}/${id}`, recipe),
      /** Now (publishAt null) or scheduled (a future UTC instant). */
      publish: (workspaceId: string, id: string, publishAt: string | null) =>
        post<undefined>(`${recipes(workspaceId)}/${id}/publish`, { publishAt }),
      unpublish: (workspaceId: string, id: string) =>
        post<undefined>(`${recipes(workspaceId)}/${id}/unpublish`),
      remove: (workspaceId: string, id: string) => del<undefined>(`${recipes(workspaceId)}/${id}`),
    },

    contentCategories: {
      /** Recipe categories in their order (a workspace has few; one page of 100). */
      list: (workspaceId: string) =>
        get<PagedResult<ContentCategory>>(
          `${categories(workspaceId)}?type=Recipe&page=1&pageSize=100`,
        ),
      create: (workspaceId: string, name: string) =>
        post<string>(categories(workspaceId), { type: 'Recipe', name }),
      rename: (workspaceId: string, id: string, name: string) =>
        put<undefined>(`${categories(workspaceId)}/${id}`, { name }),
      /** Every recipe category exactly once, in the new order. */
      reorder: (workspaceId: string, ids: string[]) =>
        put<undefined>(`${categories(workspaceId)}/order`, { type: 'Recipe', ids }),
      remove: (workspaceId: string, id: string) =>
        del<undefined>(`${categories(workspaceId)}/${id}`),
    },

    media: {
      /** multipart/form-data; the session sends FormData without the JSON content type. */
      upload: (workspaceId: string, file: File, altText?: string) => {
        const form = new FormData()
        form.append('file', file)
        if (altText?.trim()) {
          form.append('altText', altText.trim())
        }
        return session.request<MediaAsset>(media(workspaceId), { method: 'POST', body: form })
      },
      updateAltText: (workspaceId: string, id: string, altText: string) =>
        put<MediaAsset>(`${media(workspaceId)}/${id}`, { altText }),
      /** Only an image nothing uses; otherwise 409 content.media_in_use. */
      remove: (workspaceId: string, id: string) => del<undefined>(`${media(workspaceId)}/${id}`),
    },

    site: {
      /** The saved blog settings, or the defaults when none were saved. */
      get: (workspaceId: string) => get<WorkspaceSite>(site(workspaceId)),
      /** Asks for a blog rebuild; the domain is not part of it. */
      update: (workspaceId: string, settings: WorkspaceSiteUpdate) =>
        put<undefined>(site(workspaceId), settings),
    },

    operator: {
      workspaces: (search: string, page: number, pageSize = 20) =>
        get<PagedResult<OperatorWorkspace>>(
          `/api/operator/workspaces?${query(search, page, pageSize)}`,
        ),
      /** Any workspace by its slug (a workspace the operator is not a member of). */
      workspaceBySlug: (slug: string) =>
        get<OperatorWorkspace>(`/api/operator/workspaces/by-slug/${encodeURIComponent(slug)}`),
      createWorkspace: (workspace: NewWorkspace) =>
        post<string>('/api/operator/workspaces', workspace),
      suspendWorkspace: (id: string) => post<undefined>(`/api/operator/workspaces/${id}/suspend`),
      resumeWorkspace: (id: string) => post<undefined>(`/api/operator/workspaces/${id}/resume`),
      /** The blog domain of a workspace; null removes it. Taken by another workspace: 409 workspaces.site_domain_taken. */
      changeSiteDomain: (id: string, domain: string | null) =>
        put<undefined>(`/api/operator/workspaces/${id}/site/domain`, { domain }),
      searchUsers: (search: string, pageSize = 10) =>
        get<PagedResult<OperatorUser>>(`/api/operator/users?${query(search, 1, pageSize)}`),
      createUser: (user: NewUser) => post<string>('/api/operator/users', user),
    },
  }
}

export type ApiClient = ReturnType<typeof createApiClient>
