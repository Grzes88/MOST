import * as z from 'zod'
import {
  socialPlatforms,
  type SocialPlatform,
  type WorkspaceSite,
  type WorkspaceSiteUpdate,
} from '~/utils/api/types'

/** Limits of the API (WorkspaceSite); spec 006b. */
export const siteLimits = {
  displayNameMax: 80,
  taglineMax: 160,
  contactEmailMax: 254,
  socialLinkMax: 300,
  aboutMax: 20_000,
  privacyPolicyMax: 40_000,
  /** WCAG AA for normal text: the accent is used for links and buttons on white. */
  minAccentContrast: 4.5,
} as const

export const ACCENT_PATTERN = /^#[0-9A-Fa-f]{6}$/

/** Domains of each platform, as the API checks them (SocialPlatform.cs): the domain itself or a subdomain. */
export const socialDomains: Record<SocialPlatform, readonly string[]> = {
  youTube: ['youtube.com', 'youtu.be'],
  instagram: ['instagram.com'],
  facebook: ['facebook.com', 'fb.com'],
  tikTok: ['tiktok.com'],
  pinterest: ['pinterest.com', 'pin.it'],
}

/** The form as typed: every text a string ('' = not set). */
export interface SiteFormState {
  displayName: string
  tagline: string
  accentColor: string
  contactEmail: string
  socialLinks: Record<SocialPlatform, string>
  about: string
  privacyPolicy: string
}

export function toSiteFormState(site: WorkspaceSite): SiteFormState {
  return {
    displayName: site.displayName,
    tagline: site.tagline ?? '',
    accentColor: site.accentColor,
    contactEmail: site.contactEmail ?? '',
    socialLinks: Object.fromEntries(
      socialPlatforms.map((platform) => [platform, site.socialLinks[platform] ?? '']),
    ) as Record<SocialPlatform, string>,
    about: site.about ?? '',
    privacyPolicy: site.privacyPolicy ?? '',
  }
}

const optional = (value: string): string | null => value.trim() || null

export function toSiteUpdate(state: SiteFormState): WorkspaceSiteUpdate {
  return {
    displayName: state.displayName.trim(),
    tagline: optional(state.tagline),
    accentColor: state.accentColor.trim().toUpperCase(),
    contactEmail: optional(state.contactEmail),
    socialLinks: {
      youTube: optional(state.socialLinks.youTube),
      instagram: optional(state.socialLinks.instagram),
      facebook: optional(state.socialLinks.facebook),
      tikTok: optional(state.socialLinks.tikTok),
      pinterest: optional(state.socialLinks.pinterest),
    },
    // Markdown keeps its spaces and line breaks; only an empty text is "not set".
    about: state.about.trim() ? state.about : null,
    privacyPolicy: state.privacyPolicy.trim() ? state.privacyPolicy : null,
  }
}

/** Contrast of a #RRGGBB color with white (WCAG 2), as the API computes it. */
export function contrastWithWhite(color: string): number {
  const channel = (offset: number): number => {
    const value = parseInt(color.slice(offset, offset + 2), 16) / 255
    return value <= 0.03928 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4
  }
  const luminance = 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5)
  return 1.05 / (luminance + 0.05)
}

export function hasEnoughContrast(color: string): boolean {
  return ACCENT_PATTERN.test(color) && contrastWithWhite(color) >= siteLimits.minAccentContrast
}

/** A social link the API accepts: https, the platform's own domain, no user name or port. */
export function isValidSocialLink(platform: SocialPlatform, value: string): boolean {
  let url: URL
  try {
    url = new URL(value)
  } catch {
    return false
  }
  if (
    url.protocol !== 'https:' ||
    url.username ||
    url.password ||
    url.port ||
    !/^https:\/\//i.test(value)
  ) {
    return false
  }
  const host = url.hostname.toLowerCase()
  return socialDomains[platform].some((domain) => host === domain || host.endsWith(`.${domain}`))
}

/** Translates a message key with parameters (useI18n's `t`; in unit tests any function). */
export type Translate = (key: string, params?: Record<string, unknown>) => string

export function siteSchema(t: Translate) {
  const L = siteLimits
  const tooLong = (max: number) => t('site.validation.tooLong', { max })
  const optionalText = (max: number) => z.string().max(max, tooLong(max))
  const socialLink = (platform: SocialPlatform) =>
    z
      .string()
      .trim()
      .max(L.socialLinkMax, tooLong(L.socialLinkMax))
      .refine((value) => value === '' || isValidSocialLink(platform, value), {
        message: t('site.validation.socialLink', { domain: socialDomains[platform][0] }),
      })

  return z.object({
    displayName: z
      .string()
      .trim()
      .min(1, t('validation.required'))
      .max(L.displayNameMax, tooLong(L.displayNameMax)),
    tagline: z.string().trim().max(L.taglineMax, tooLong(L.taglineMax)),
    accentColor: z
      .string()
      .trim()
      .regex(ACCENT_PATTERN, t('site.validation.accentFormat'))
      .refine(hasEnoughContrast, { message: t('site.validation.accentContrast') }),
    contactEmail: z
      .string()
      .trim()
      .max(L.contactEmailMax, tooLong(L.contactEmailMax))
      .refine((value) => value === '' || z.email().safeParse(value).success, {
        message: t('validation.email'),
      }),
    socialLinks: z.object({
      youTube: socialLink('youTube'),
      instagram: socialLink('instagram'),
      facebook: socialLink('facebook'),
      tikTok: socialLink('tikTok'),
      pinterest: socialLink('pinterest'),
    }),
    about: optionalText(L.aboutMax),
    privacyPolicy: optionalText(L.privacyPolicyMax),
  })
}

/** API field errors (`socialLinks.YouTube`, `about`) → names of the form's fields (`socialLinks.youTube`). */
export function siteFieldName(apiName: string): string {
  const match = /^socialLinks\.(\w+)$/.exec(apiName)
  if (!match) return apiName
  const platform = socialPlatforms.find((p) => p.toLowerCase() === match[1]!.toLowerCase())
  return platform ? `socialLinks.${platform}` : apiName
}
