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
  workspaceSlug: string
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
  /** The blog domain (spec 006b); set only by the operator. */
  siteDomain: string | null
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

// Content (spec 005, docs/api/admin-content.md)

/** Computed by the API: a published recipe with a future date is scheduled. */
export type ContentPublicationState = 'Draft' | 'Scheduled' | 'Published'

export type Difficulty = 'Easy' | 'Medium' | 'Hard'

export const difficulties: readonly Difficulty[] = ['Easy', 'Medium', 'Hard']

export interface MediaVariant {
  url: string
  width: number
  height: number
}

export interface MediaAsset {
  id: string
  contentType: string
  width: number
  height: number
  sizeBytes: number
  altText: string | null
  /** WebP variants, smallest first (400, 800, 1600 px, never upscaled). */
  variants: MediaVariant[]
  createdAt: string
}

export interface ContentCategory {
  id: string
  type: 'Recipe'
  name: string
  slug: string
  sortOrder: number
}

export interface RecipeListItem {
  id: string
  title: string
  slug: string
  status: ContentPublicationState
  categoryId: string | null
  categoryName: string | null
  tags: string[]
  publishedAt: string | null
  updatedAt: string
  /** The smallest variant of the cover (at most 400 px wide); null without a cover. */
  thumbnail: MediaVariant | null
}

export interface RecipeListQuery {
  search?: string
  status?: ContentPublicationState
  categoryId?: string
  tag?: string
  page?: number
  pageSize?: number
  sort?: string
}

export interface RecipeIngredient {
  /** Stable id within the recipe; kept on edits and reorders. Null only for a new one the server should key. */
  key: string | null
  quantity: number | null
  unit: string | null
  name: string
  note: string | null
  group: string | null
}

export interface RecipeStep {
  text: string
  timerSeconds: number | null
  timerLabel: string | null
  /** "Needed in this step": keys of the recipe's ingredients. */
  ingredientKeys: string[]
}

export interface RecipeDetails {
  servings: number | null
  prepMinutes: number | null
  cookMinutes: number | null
  difficulty: Difficulty | null
  tip: string | null
  ingredients: RecipeIngredient[]
  steps: RecipeStep[]
}

export interface Recipe {
  id: string
  title: string
  slug: string
  summary: string | null
  categoryId: string | null
  tags: string[]
  status: ContentPublicationState
  publishedAt: string | null
  seoTitle: string | null
  seoDescription: string | null
  coverImage: MediaAsset | null
  recipe: RecipeDetails
  createdAt: string
  createdBy: string
  updatedAt: string
  updatedBy: string
  /** Send back with the update; a stale one is a 409 content.concurrency_conflict. */
  version: number
}

/** Body of PUT recipes/{id}: the whole recipe with the version it was read at. */
export interface RecipeUpdate {
  version: number
  title: string
  slug: string
  summary: string | null
  categoryId: string | null
  tags: string[]
  seoTitle: string | null
  seoDescription: string | null
  coverImageId: string | null
  recipe: RecipeDetails
}

// Blog settings (spec 006b, docs/api/admin-workspaces.md)

/** Social profiles of the blog: https only, each on its own platform. Keys as the API sends them. */
export interface SiteSocialLinks {
  youTube: string | null
  instagram: string | null
  facebook: string | null
  tikTok: string | null
  pinterest: string | null
}

export const socialPlatforms = ['youTube', 'instagram', 'facebook', 'tikTok', 'pinterest'] as const
export type SocialPlatform = (typeof socialPlatforms)[number]

/** GET site: the saved settings or the defaults (name of the workspace, default accent). */
export interface WorkspaceSite {
  displayName: string
  tagline: string | null
  accentColor: string
  contactEmail: string | null
  socialLinks: SiteSocialLinks
  /** Markdown (web/shared/markdown). */
  about: string | null
  privacyPolicy: string | null
  /** Read-only here: the operator sets it (PUT api/operator/workspaces/{id}/site/domain). */
  domain: string | null
}

/** Body of PUT site: everything but the domain. */
export type WorkspaceSiteUpdate = Omit<WorkspaceSite, 'domain'>
